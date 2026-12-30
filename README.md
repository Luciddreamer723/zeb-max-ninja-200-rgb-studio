# ZEB-MAX NINJA 200 — RGB Studio

A **single-file, zero-install Windows desktop app** for controlling RGB lighting on the **Zebronics ZEB-MAX NINJA 200** mechanical keyboard over wired USB-C — even though Zebronics does not provide official software.

Under the hood, the ZEB-MAX NINJA 200 identifies as **`VID_3151&PID_4010`** (`MI_02`, `UsagePage 0xFFFF`, `Usage 0x0002`, internal ID `0x02B4`, firmware `05.05`), exposing the **Shenzhen RongYuan (ROYUAN)** runtime HID Feature Report protocol.

## Features
- **Single-file portable Windows app** — all UI assets (`index.html`, `styles.css`, `app.js`) and the custom app icon are embedded right inside `ZebMaxNinjaRgbStudio.exe`. Built with Windows' built-in .NET Framework `csc.exe` (no installs, no admin rights, no cloud).
- **Windows System Tray integration** — single-instance tray icon with quick access to **Open Studio**, **Quick Themes**, **Restore Original**, and **Quit**.
- **Interactive 84-key 75% preview** — mirrors the active mode, RGB color, brightness, and speed live, with keystroke ripple preview.
- **All 26 lighting modes (`0–25`)** — access extended modes beyond the 18 onboard `Fn` shortcuts, true 24-bit custom RGB colors, brightness (`0–4`), speed (`0–4`, automatically inverted to wire format), color source flag (`0x08` Custom / `0x07` Dazzle / palette indices), and direction/variant nibble.
- **12 Signature Themes + Gentle Mood Rotator** — one-click looks plus slow, flash-safe cycling (`>= 15 s` minimum interval).
- **Side / Chassis Zone (`SET_SLEDPARAM 0x08`)** — independent control for revisions with side/underglow LEDs (`0–5`).
- **Per-Key RGB Painter (`SET_USERPIC 0x0C`, Slot 0)** — paint or load presets (*Cyberpunk Split*, *FPS Gold WASD*, *Coding Zones*, *Vaporwave Fade*, *Oceanic Gradient*, *Studio White*). Uses the `gen2` 7-page format with `105 ms` page spacing and a `10 s` cooldown guard, then switches to **Mode 13**.
- **Local Profiles & Diagnostics** — save/apply/delete/import/export profiles in `profiles.json`, inspect raw registers (`0x8F`, `0x80`, `0x87`, `0x88`, `0x8C`), and one-click **Restore Original** (`Mode 11 | Wire Speed 4 | Brightness 1 | Option 0x08 | #FFFFFF`).

## Build from source
Requires Windows with .NET Framework 4.x (built into Windows 10/11):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs a standalone **`ZebMaxNinjaRgbStudio.exe`** you can copy anywhere and double-click (no extra folders needed).

## CLI flags
- `--no-browser` — run only the backend & tray icon without auto-opening the window.
- `--port <number>` — bind the `127.0.0.1` loopback API to a fixed port instead of a free ephemeral port.
- `--dev` — serve `ui\` files from disk beside the `.exe` instead of the embedded resources.

## Safety & Security Notes
- **No firmware flashing:** Uses runtime HID Feature Reports only (`MI_02`). Does not touch the bootloader or flash firmware images.
- **Wired USB-C required:** Bluetooth does not expose `MI_02`.
- **Loopback-only API:** Binds strictly to `127.0.0.1` and requires the `X-Studio: 1` header plus matching origin on all `POST` requests.
- **Flash/endpoint protection:** `SET_USERPIC (0x0C)` commits to onboard flash on `gen2` firmware. The app enforces `105 ms` spacing between pages and a `10 s` cooldown between uploads.
- **Recovery:** Click **Restore Original** in the app or tray menu, or unplug/replug USB.

## Protocol References
Built using public community documentation for RongYuan (`0x3151`) HID Feature Report protocols:
- [`dniminenn/sharkfin`](https://github.com/dniminenn/sharkfin) (`docs/PROTOCOL.md`)
- [`roziscoding/akko-5075-rgb`](https://github.com/roziscoding/akko-5075-rgb)
- [`echtzeit-solutions/monsgeek-akko-linux`](https://github.com/echtzeit-solutions/monsgeek-akko-linux)

## License
[MIT](LICENSE)
