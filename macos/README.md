# macOS

`xl2430` é um CLI que fala DDC/CI com o XL2430 em Macs Apple Silicon.

```bash
cd macos
make            # gera ./xl2430
make install    # copia para ~/bin
```

Depois:

```bash
xl2430 reading   # blur off + brilho 25  (código, texto)
xl2430 game      # blur on  + brilho 100 + Area 48 / Intensity 24
xl2430 daily     # blur on  + brilho 100 + Area 48 / Intensity 20
xl2430 list      # lê todos os VCPs conhecidos
xl2430 get 4f    # lê um VCP
xl2430 set 4f 24 # escreve um VCP
xl2430 probe 4f  # 12 bytes crus da resposta
```

## Por que não usa `m1ddc`/`ddcctl`

Esses utilitários expõem brilho, contraste e entrada — não **VCP arbitrário**.
Sem isso não dá para desligar o Blur Reduction (`0x4D`) nem mexer no Color
Vibrance (`0x89`), que é o que um perfil de leitura precisa.

## Por que IOAVService

Em Macs com chip Apple o display é gerenciado pelo coprocessador DCP e o I²C
fica atrás do `IOAVService`, uma SPI do IOKit sem header público. Os símbolos
são declarados com `@_silgen_name`:

```
IOAVServiceCreateWithService(allocator, service) -> IOAVServiceRef
IOAVServiceWriteI2C(service, 0x37, 0x51, buffer, size)
IOAVServiceReadI2C (service, 0x37, 0x51, buffer, size)
```

Pacote DDC/CI (VESA 1.1):

```
set: [0x51][0x84][0x03][VCP][hi][lo][chk]     chk = 0x6E ^ todos anteriores
get: [0x51][0x82][0x01][VCP][chk]
```

O endereço do monitor (0x6E) viaja no endereço I²C `0x37`; o *offset* da chamada
é `0x51`. Uma escrita isolada às vezes é descartada sem erro, por isso o envio é
repetido.

## Limitações

- Só foi compilado e testado quanto à detecção. **Ainda não foi exercitado com o
  monitor conectado** — o XL2430 não estava plugado no Mac durante o desenvolvimento.
- HDMI nesse monitor é 60 Hz por hardware. É por isso que o perfil `reading`
  desliga o Blur Reduction: a 60 Hz o strobing vira flicker puro.
