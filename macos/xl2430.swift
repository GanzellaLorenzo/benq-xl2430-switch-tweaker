// xl2430 — controla o BenQ XL2430 por DDC/CI num Mac Apple Silicon.
//
// O macOS nao expoe DDC/CI em cima do IOFramebuffer nos Macs com chip Apple:
// o display e gerenciado pelo coprocessador DCP e o barramento I2C fica atras
// do IOAVService, uma SPI do IOKit sem header publico. Por isso os simbolos
// sao declarados aqui com @_silgen_name.
//
// Pacote DDC/CI (VESA 1.1):
//   set: [0x51][0x84][0x03][VCP][hi][lo][chk]   chk = 0x6E ^ todos os anteriores
//   get: [0x51][0x82][0x01][VCP][chk]
// O endereco 0x6E (monitor) vai no endereco I2C 0x37; o "offset" da chamada e 0x51.

import Foundation
import IOKit

typealias IOAVServiceRef = CFTypeRef

@_silgen_name("IOAVServiceCreateWithService")
func IOAVServiceCreateWithService(_ allocator: CFAllocator?, _ service: io_service_t) -> Unmanaged<CFTypeRef>?

@_silgen_name("IOAVServiceReadI2C")
func IOAVServiceReadI2C(_ service: CFTypeRef, _ chipAddress: UInt32, _ offset: UInt32,
                        _ data: UnsafeMutableRawPointer, _ size: UInt32) -> IOReturn

@_silgen_name("IOAVServiceWriteI2C")
func IOAVServiceWriteI2C(_ service: CFTypeRef, _ chipAddress: UInt32, _ offset: UInt32,
                         _ data: UnsafeRawPointer, _ size: UInt32) -> IOReturn

let CHIP: UInt32 = 0x37
let OFFSET: UInt32 = 0x51
let DEST: UInt8 = 0x6E
let SRC: UInt8 = 0x51

func findExternalDisplay() -> IOAVServiceRef? {
    var iter: io_iterator_t = 0
    guard IOServiceGetMatchingServices(kIOMainPortDefault,
                                       IOServiceMatching("DCPAVServiceProxy"),
                                       &iter) == KERN_SUCCESS else { return nil }
    defer { IOObjectRelease(iter) }

    while true {
        let service = IOIteratorNext(iter)
        if service == 0 { break }
        defer { IOObjectRelease(service) }

        let loc = IORegistryEntryCreateCFProperty(service, "Location" as CFString,
                                                  kCFAllocatorDefault, 0)?
            .takeRetainedValue() as? String

        if loc == "External" {
            if let svc = IOAVServiceCreateWithService(kCFAllocatorDefault, service)?
                .takeRetainedValue() {
                return svc
            }
        }
    }
    return nil
}

func checksum(_ bytes: [UInt8]) -> UInt8 {
    var c: UInt8 = DEST
    for b in bytes { c ^= b }
    return c
}

@discardableResult
func ddcWrite(_ svc: IOAVServiceRef, _ vcp: UInt8, _ value: UInt16) -> Bool {
    var packet: [UInt8] = [SRC, 0x84, 0x03, vcp,
                           UInt8((value >> 8) & 0xFF), UInt8(value & 0xFF)]
    packet.append(checksum(packet))

    // Uma unica escrita as vezes e descartada sem erro: manda duas vezes.
    var ok = false
    for _ in 0..<2 {
        let r = packet.withUnsafeBytes {
            IOAVServiceWriteI2C(svc, CHIP, OFFSET, $0.baseAddress!, UInt32(packet.count))
        }
        if r == kIOReturnSuccess { ok = true }
        usleep(60_000)
    }
    return ok
}

func ddcReadRaw(_ svc: IOAVServiceRef, _ vcp: UInt8) -> [UInt8]? {
    var packet: [UInt8] = [SRC, 0x82, 0x01, vcp]
    packet.append(checksum(packet))

    let w = packet.withUnsafeBytes {
        IOAVServiceWriteI2C(svc, CHIP, OFFSET, $0.baseAddress!, UInt32(packet.count))
    }
    guard w == kIOReturnSuccess else { return nil }
    usleep(80_000)

    var reply = [UInt8](repeating: 0, count: 12)
    let r = reply.withUnsafeMutableBytes {
        IOAVServiceReadI2C(svc, CHIP, OFFSET, $0.baseAddress!, 12)
    }
    guard r == kIOReturnSuccess else { return nil }
    if reply[0] != DEST { return nil }
    return reply
}

func ddcRead(_ svc: IOAVServiceRef, _ vcp: UInt8) -> (cur: UInt16, max: UInt16)? {
    guard let r = ddcReadRaw(svc, vcp), r[2] == 0x82, r[3] >= 0x02 else { return nil }
    // resposta: 6E 51 82 02 VCP resultado SH SL MH ML ...
    let cur = (UInt16(r[6]) << 8) | UInt16(r[7])
    let maxv = (UInt16(r[8]) << 8) | UInt16(r[9])
    return (cur, maxv)
}

func apply(_ svc: IOAVServiceRef, _ pairs: [(String, UInt8, UInt16)]) {
    for (label, code, value) in pairs {
        let ok = ddcWrite(svc, code, value)
        var status = ok ? "ok" : "falhou"
        usleep(150_000)
        if let v = ddcRead(svc, code) {
            status += "  (agora \(v.cur)/\(v.max))"
        }
        print(String(format: "  0x%02X %-14s = %-4d %@", code, label, value, status))
    }
}

let readingProfile: [(String, UInt8, UInt16)] = [
    ("BlurReduction", 0x4D, 0),
    ("Brightness",    0x10, 25),
    ("Vibrance",      0x89, 9),
]

let gameProfile: [(String, UInt8, UInt16)] = [
    ("BlurReduction", 0x4D, 1),
    ("Brightness",    0x10, 100),
    ("Vibrance",      0x89, 10),
    ("Area",          0x4E, 48),
    ("Intensity",     0x4F, 24),
]

let dailyProfile: [(String, UInt8, UInt16)] = [
    ("BlurReduction", 0x4D, 1),
    ("Brightness",    0x10, 100),
    ("Vibrance",      0x89, 10),
    ("Area",          0x4E, 48),
    ("Intensity",     0x4F, 20),
]

// ---------------------------------------------------------------- CLI

let args = Array(CommandLine.arguments.dropFirst())
guard let mode = args.first else {
    print("""
    uso: xl2430 <comando>

      reading            blur reduction off, brilho 25 (leitura/codigo)
      game               blur on, brilho 100, Area 48 / Intensity 24
      daily              blur on, brilho 100, Area 48 / Intensity 20
      get <vcp>          le um VCP (hex, ex: 4f)
      set <vcp> <valor>  escreve um VCP (hex)
      probe <vcp>        imprime os 12 bytes crus da resposta
      list               lista os VCPs conhecidos deste monitor
    """)
    exit(1)
}

guard let svc = findExternalDisplay() else {
    print("nenhum display externo encontrado (monitor conectado?)")
    exit(2)
}

func parseHex(_ s: String) -> UInt8? {
    let t = s.lowercased().hasPrefix("0x") ? String(s.dropFirst(2)) : s
    return UInt8(t, radix: 16)
}

switch mode {
case "reading":
    print("perfil: leitura")
    apply(svc, readingProfile)

case "game":
    print("perfil: game")
    apply(svc, gameProfile)

case "daily":
    print("perfil: daily")
    apply(svc, dailyProfile)

case "get":
    guard args.count > 1, let vcp = parseHex(args[1]) else { print("vcp invalido"); exit(1) }
    if let v = ddcRead(svc, vcp) {
        print(String(format: "0x%02X = %d (max %d)", vcp, v.cur, v.max))
    } else {
        print(String(format: "0x%02X = sem resposta", vcp)); exit(3)
    }

case "set":
    guard args.count > 2, let vcp = parseHex(args[1]), let val = UInt16(args[2]) else {
        print("uso: set <vcp hex> <valor>"); exit(1)
    }
    let ok = ddcWrite(svc, vcp, val)
    usleep(200_000)
    if let v = ddcRead(svc, vcp) {
        print(String(format: "0x%02X -> %d (leitura: %d/%d) %@", vcp, val, v.cur, v.max, ok ? "" : "(escrita reportou erro)"))
    } else {
        print(String(format: "0x%02X -> %d (sem leitura de volta)", vcp, val))
    }

case "probe":
    guard args.count > 1, let vcp = parseHex(args[1]) else { print("vcp invalido"); exit(1) }
    if let r = ddcReadRaw(svc, vcp) {
        print(r.map { String(format: "%02X", $0) }.joined(separator: " "))
    } else {
        print("sem resposta"); exit(3)
    }

case "list":
    let known: [(String, UInt8)] = [
        ("PictureMode", 0xDC), ("InstantMode", 0xD5), ("AutoMode", 0xD8),
        ("BlurReduction", 0x4D), ("StrobeArea", 0x4E), ("StrobeIntensity", 0x4F),
        ("AMA", 0xF0), ("DisplayMode", 0x86), ("Brightness", 0x10), ("Contrast", 0x12),
        ("Sharpness", 0x87), ("Vibrance", 0x89), ("Gamma", 0x72),
        ("GainR", 0x16), ("GainG", 0x18), ("GainB", 0x1A),
        ("Hours", 0xC0), ("VFreq", 0xAE),
    ]
    for (name, code) in known {
        if let v = ddcRead(svc, code) {
            print(String(format: "0x%02X %-16s %d (max %d)", code, name, v.cur, v.max))
        } else {
            print(String(format: "0x%02X %-16s -", code, name))
        }
        usleep(80_000)
    }

default:
    print("comando desconhecido: \(mode)")
    exit(1)
}
