# BenQ XL2430 notes and tools

Everything learned about a **BenQ/Zowie XL2430** (firmware V014-20190306): the
VCP map, the EDID timing, a desktop profile picker, an EDID restore script, and
a long list of things that do **not** work.

The interesting part of this repository is the negative result: **you cannot fix
the S-Switch preset buttons over DDC/CI on this panel.** The reasoning, the
measurements and the dead ends are documented so nobody has to repeat them.

---

## What actually works

| Tool | What it does |
|---|---|
| **`XL2430.exe`** | Desktop app. Pick Game / Médio / Daily / Leitura and it applies through DDC. Never touches the picture mode. |
| **`tools/restore-edid.ps1`** | Recreates the 115 Hz / VT 1500 mode after a Windows reinstall, without CRU. |
| `tools/Caps.cs`, `tools/PerfProbe.cs` | Read the capabilities string; measure DDC latency and frame timing. |
| `docs/` | VCP map, CRU recipe, performance measurements, troubleshooting. |

```
XL2430.exe
  Game      48/24  0.32 ms  blur on   brightness 100
  Médio     48/22  0.65 ms  blur on   brightness 100
  Daily     46/20  0.97 ms  blur on   brightness 100
  Leitura   --     blur off          brightness 50
```

Build it with `build-app.ps1`. It refuses to apply while the monitor is in a
preset, because that would need a write to the picture mode — see below.
Teto a 115 Hz: `52`, por isso `Daily` é `46/20` (a 110 Hz era `48/20`).

---

## Deprecated: the keeper

`src/XLKeeper.cs` is a watchdog that restores Standard whenever an S-Switch
button is pressed. **Do not install it.** It was built, shipped, and then
proven to cause the very bug it was meant to fix.

What happens, measured on hardware:

1. Pressing a puck button is harmless — the firmware applies the preset
   internally and nothing breaks.
2. The keeper then writes `0xDC = 0` over DDC to undo it.
3. **That write latches the scaler.** The whole screen becomes a permanent
   double image.
4. No register shows the problem: `0xDC` reads `0`, `0x4D` reads `1`, `0x55`
   reads `1`, everything looks correct while the image is doubled.
5. Toggling Instant Mode over DDC does **not** clear it. Only bouncing the
   video device (or power cycling the monitor) does — neither is acceptable
   during a game.

The keeper's profiles also made it worse: transitioning `Area` between 44 and 48
latched the scaler on its own, so even the fast path was unreliable.

`install.ps1` now refuses to run without `-Force`, and prints this warning.

The practical answer is physical: **cover the 1/2/3 and Auto buttons**, keep the
wheel and Return. If you press one by accident, hold **Return for 8 s** — that
path is internal to the firmware and does not latch.

---

## The problem, for context

The S-Switch preset buttons are not normal profiles. Pressing one:

1. Loads the **low-level colour LUT of FPS1, FPS2 or RTS** — not the one you
   saved. Saving "Standard" into Gamer 1 only saves the OSD numbers; the colour
   pipeline stays hardwired to FPS1. BenQ called this *"by design"*, and it was
   never fixed, not even in the final firmware V014-20190306.
2. Resets the strobe to `Area 10 / Intensity 10`, destroying a tuned
   blur-reduction setup.
3. On some units, leaves the scaler latched — the double image above.

You cannot repair (1) from software. You can only avoid it.

---

## Verified VCP map

Everything below was measured on real hardware, not guessed.

| VCP | Meaning | Notes |
|---|---|---|
| `0xDC` | Picture Mode | `0` Standard, `24/25/26` Gamer 1/2/3 |
| `0xD8` | Auto Mode | `4` off, `5` on |
| `0xD5` | Instant Mode | `0` off, `1` on |
| `0x4D` | Blur Reduction | `0` off, `1` on |
| `0x4E` | Strobe Area | `0–100` |
| `0x4F` | Strobe Intensity | `0–25` |
| `0xF0` | AMA | `0` Off, `1` High, `2` Premium |
| `0x86` | Display Mode | `1` 1:1, `2` Full, `5` Aspect |
| `0x87` | Sharpness | `0–10` |
| `0x89` | Color Vibrance | `0–20` |
| `0x7A` | Black eQualizer (likely) | `0–20` |
| `0x16/18/1A` | RGB gain | e.g. `99/100/99` |
| `0x72` | Gamma | `0–160` |
| `0xAE` | Vertical frequency | `10960` = 109.60 Hz |
| `0xC0` | Panel usage hours | read-only |

The XL2430 has **87** readable VCPs in total. See [`docs/VCP-MAP.md`](docs/VCP-MAP.md)
and, for what the firmware itself declares, [`docs/CAPABILITIES.md`](docs/CAPABILITIES.md).

> These are proprietary. BenQ reuses standard VCP codes with its own meanings, and values differ between models and firmware revisions. **Do not write to codes you have not read first.**

---

## Using both machines

Brightness and the strobe settings live in the monitor, not per input. If the PC
is on DisplayPort and the Mac on HDMI, both apps write the same registers:

- Mac applies **Leitura** → brightness 70, blur off, gamma 3 for both machines
- PC applies **Game** → brightness 100, blur on, gamma 5 for both machines

Whichever app ran last wins, and the monitor keeps that state on every input.
That is expected, not a bug — just run the profile for the machine you are
sitting at. The PC app restores brightness 100, blur on and gamma 5, so coming
back from the Mac only needs one click.

**Gamma is the one setting that differs on purpose.** This panel loses gamma as
the refresh rises: at 115 Hz over DisplayPort the correct preset is 5, at 60 Hz
over HDMI (the Mac) it is 3. Running 5 at 60 Hz crushes the shadows. All four PC
profiles write gamma 5, including Leitura with blur off.

---

## The strobe math

With a large vertical total active, the backlight shuts off when:

```
Area + (26 − Intensity) > 6000 / refresh
```

At **115 Hz** that ceiling is **52**, so `48/24=50` and `48/22=52` pass, but
`48/20=54` would cut. That is why `Daily` is `46/20` at 115 Hz.
At 110 Hz it was 54, at 120 Hz it drops to 50.

---

## Build and install

Requires Windows + .NET Framework 4.x (built into Windows 10/11). No SDK.

```powershell
.\build-app.ps1     # compiles tools\XLProfiles.cs into %USERPROFILE%\Desktop\XL2430.exe
```

Put it wherever you like and pin it to the taskbar.

The deprecated keeper still builds (`build.ps1`) and still installs
(`install.ps1 -Force`) for anyone who wants to reproduce the measurements — but
read the section above first.

---

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| Double image that survives Blur Reduction OFF | scaler latched | power cycle the monitor, or bounce the video device. Toggling Instant Mode over DDC does **not** work |
| Backlight cuts out | Area + duty above the ceiling | lower Area |
| Monitor not found | DDC/CI disabled, or the app is not in the interactive session | `System → DDC/CI → ON` |
| App refuses to apply | monitor is in a preset | hold **Return 8 s** on the S-Switch |
| Values revert | another tool writing the same VCP | close Display Pilot / OorBuster |

More in [`docs/TROUBLESHOOTING.md`](docs/TROUBLESHOOTING.md).

---

## Verified on

```
Monitor   BenQ Zowie XL2430   FW V014-20190306   panel AUO M240HW01 V8
Scaler    MStar 8556T
Host      Windows 10 19045 · GTX 970 · DisplayPort
Mode      1920x1080 @ 115 Hz, HT 2001 / VT 1500 (345,17 MHz)  RGB 8 bpc
```

115 Hz VT 1500 is the maximum with HT 2001 that keeps RGB 8 bpc (345 MHz < 360)
and `Instant ON` without static double on this panel. 110 Hz VT 1500 gave double
with `ON` even after factory + 10 min off; 120 Hz VT 1499 hits YCbCr 422 on HBR.
Recipe in [`docs/CRU-CONFIG.md`](docs/CRU-CONFIG.md).

To recreate it after a Windows reinstall, `tools/restore-edid.ps1` writes the
same EDID block straight to the registry, validates the checksums, and forces the
driver to re-read it — no CRU needed.

On macOS the companion app lives in its own repository:
[xl2430-menubar](https://github.com/GanzellaLorenzo/xl2430-menubar) — a menubar
switcher, one Swift file, no dependencies.

---

## Credit

None of this would exist without the people who mapped this platform a decade before me:

- **Falkentyne** — the VT tweak, the `1280x1440` scaler discovery, the S-Switch bug analysis, and basically every fact about the Z-series that is not in a manual.
- **Chief Blur Buster / Blur Busters** — strobe crosstalk theory and the Large Vertical Total technique.
- **ToastyX** — CRU.
- **hleVqq / OorBuster** — proof that a VCP watchdog works on BenQ hardware (it restores `0xCC`, `0xDC` and `0xF0`).
- **rockowitz / ddcutil** and **markdwags / ddcswitch** — documentation and tooling.

---

## Disclaimer

Unsolicited, unofficial, no affiliation with BenQ or Zowie.

Every VCP used here was read before being written, and only documented codes are touched. Still: DDC/CI lets you write to a monitor, and a wrong write to an unknown code can leave a display in a state that only a power cycle fixes. Use at your own risk. No warranty.

---

## License

MIT — see [LICENSE](LICENSE).
