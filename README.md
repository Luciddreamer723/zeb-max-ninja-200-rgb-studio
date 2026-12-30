# ZEB-MAX NINJA 200 — RGB Studio

A **single-file, zero-install Windows desktop app** for unlocking RGB lighting, smart automation, and hidden hardware settings on the **Zebronics ZEB-MAX NINJA 200** mechanical keyboard — even though Zebronics does not provide official software.

Under the hood, the ZEB-MAX NINJA 200 identifies as **`VID_3151&PID_4010`** (`MI_02`, `UsagePage 0xFFFF`, `Usage 0x0002`, internal ID `0x02B4`, firmware `05.05`), using the **Shenzhen RongYuan (`yc500`)** runtime HID Feature Report protocol.

## Download
Grab the latest prebuilt single-file **`ZebMaxNinjaRgbStudio.exe`** from [GitHub Releases](https://github.com/Luciddreamer723/zeb-max-ninja-200-rgb-studio/releases) — no installation, drivers, or extra folders required.

## Features
- **Single-file portable Windows app** — embeds all UI assets and the custom app icon right inside `ZebMaxNinjaRgbStudio.exe`. Built with Windows' built-in .NET Framework `csc.exe` (no admin rights, no cloud).
- **System Tray + Single-Instance** — right-click tray menu for **Open RGB Studio**, **Quick Themes**, **Start with Windows**, **Restore Original**, and **Quit Studio**.
- **Interactive 84-key 75% preview** — exact key matrix verified from live `GET_KEYMATRIX (0x89)` (`col × 6 + row`), mirroring active lighting and keystroke ripples.
- **All 26 Lighting Modes (`0–25`)** — access extended modes beyond the 18 onboard `Fn` shortcuts, 24-bit custom RGB colors, brightness (`0–4`), speed (`0–4`, wire-inverted), color source flag (`0x08` Custom / `0x07` Dazzle / palette indices), direction/variant nibble, side/chassis LEDs (`0x08`), 12 Signature Themes, and a flash-safe **Gentle Mood Rotator** (`>= 15 s`).
- **Per-Key RGB Painter (`SET_USERPIC 0x0C`, `yc500`)** — paint or load presets (*Cyberpunk Split*, *FPS Gold WASD*, *Coding Zones*, *Vaporwave Fade*, *Oceanic Gradient*, *Studio White*) using the verified `yc500` 7-page 384-byte format (`105 ms` spacing, `10 s` cooldown), activating Mode `13`.
- **Smart Automation Pack** *(flash-safe, writes only on transitions)*:
  - **Auto-Switch RGB by Active App / Game** (foreground process detection + one-click **Detect Open Apps** picker)
  - **Idle Auto-Dim** (dims when AFK via `GetLastInputInfo`, restores automatically on return)
  - **Global Hotkeys (`Ctrl+Alt+1..5`)** via Win32 `RegisterHotKey`
  - **Start with Windows** toggle (`HKCU\...\Run`, no admin needed)
- **Unlocked `yc500` Hardware Tweaks**:
  - **Key Debounce (`0x11 / 0x91`, `1–10 ms`)** — lower for faster gaming response or raise to reduce switch chatter
  - **Wireless Sleep Timers (`0x12 / 0x92`)** — BT sleep, 2.4 GHz sleep, BT deep sleep, 2.4 GHz deep sleep
  - **Keyboard Options (`0x06 / 0x86`)** — Win Lock, WASD ↔ Arrows swap, Main Backlight Off, Side LEDs Off, Mac Mode indicator *(excludes lock bit `128` for safety)*
  - **Auto-OS Detection (`0x17 / 0x97`)** & live **128-slot Key Matrix viewer (`0x89`)**
- **Auto 2.4 GHz Receiver Detection** — automatically checks for other `VID_3151` `0xFFFF:0x0002` interfaces if plugged in without USB-C cable.
- **Profiles & Diagnostics** — local JSON profiles (`profiles.json`), automation settings (`automation.json`), raw register inspector (`0x8F`, `0x80`, `0x87`, `0x88`, `0x8C`), and one-click **Restore Original** (`Mode 11 | Wire Speed 4 | Bri 1 | Opt 0x08 | #FFFFFF`).

## Verified `yc500` Registers (`FW 05.05`, ID `0x02B4`)
| Register | Opcode | Verified read on Ninja 200 |
| --- | --- | --- |
| Firmware revision | `0x80` | `05.05` |
| Internal USB ID | `0x8F` | `0x02B4` (`692`) |
| Active profile | `0x85 / 0x05` | `0` |
| Keyboard options | `0x86 / 0x06` | `0x00` (flags byte 2, WinLock/Mac/WASD/LED bits) |
| Main RGB LED | `0x87 / 0x07` | Live read/write confirmed |
| Side LED | `0x88 / 0x08` | Responds (`01 03 04 08 FF FF FF`) |
| Key matrix | `0x89` | 84 active keys mapped in `col × 6 + row` |
| User picture (per-key) | `0x8C / 0x0C` | 6 raw 64-byte read pages / 7 × 56-byte write pages (384 bytes) |
| Fn layer | `0x90` | Live read confirmed |
| Debounce | `0x91 / 0x11` | `1 ms` (range `1–10`) |
| Sleep timers | `0x92 / 0x12` | BT `120 s`, 2.4G `120 s`, deep BT `1800 s`, deep 2.4G `1800 s` |
| Auto-OS detect | `0x97 / 0x17` | `1` (enabled) |

## Build from source
Requires Windows 10/11 (built-in .NET Framework 4.x `csc.exe`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

### CLI flags
- `--no-browser` — run in tray only without auto-opening the window.
- `--no-tray` — run headless without a tray icon.
- `--port <number>` — bind loopback API (`127.0.0.1`) to a fixed port.
- `--dev` — serve `ui\` assets from disk instead of embedded resources.

## Safety & Security Notes
- **Zero firmware flashing:** Uses runtime HID Feature Reports only (`MI_02`). Does not touch bootloaders or firmware images.
- **Loopback-only API:** Binds strictly to `127.0.0.1` and enforces `X-Studio: 1` + origin validation on all `POST` requests.
- **Keyboard-lock protection:** Option bit `7` (`128`) is always masked off when writing `SET_KBOPTION`.
- **Flash/endpoint protection:** `SET_USERPIC (0x0C)` commits to onboard flash — `105 ms` page spacing and a `10 s` cooldown are enforced.
- **Recovery:** Click **Restore Original** in the app or tray menu, or unplug/replug USB.

## Protocol References
- [`dniminenn/sharkfin`](https://github.com/dniminenn/sharkfin) (`docs/PROTOCOL.md`, `cmd.rs`, `mod.rs`)
- [`roziscoding/akko-5075-rgb`](https://github.com/roziscoding/akko-5075-rgb)
- [`echtzeit-solutions/monsgeek-akko-linux`](https://github.com/echtzeit-solutions/monsgeek-akko-linux)

## License
[MIT](LICENSE)
