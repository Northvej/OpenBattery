# OpenBattery

Lightweight Windows 10/11 system tray utility that shows battery levels for wireless PC peripherals (2.4 GHz HID dongles, DualSense gamepads, and Bluetooth devices) in one place.

- Single native ~40 KB executable (no Electron, no background vendor hubs, zero external dependencies).
- Open `devices.json` profile database: add new 2.4 GHz mice, keyboards, and headsets without recompiling.
- Automatic Windows Bluetooth battery detection (`DEVPKEY_Bluetooth_Battery`).
- Low-battery notifications (<= 15%), dynamic tray icon color, optional autostart with Windows.

## Supported Devices (out of the box)

| Device | Connection | Protocol in `devices.json` |
|---|---|---|
| MCHOSE A7 V2 Ultra+ | 2.4 GHz dongle (`3837:100B`) | `feature_xor` |
| MCHOSE V9 Pro (and S9 Pro / G9 Pro / V9 on `291D:385D`) | 2.4 GHz dongle (`291D:385D`) | `output_input` |
| Aula F99 | 2.4 GHz dongle (`3554:FA09`) / USB (`258A:010C`) | `output_input` / `usb_presence` |
| Sony DualSense / DualSense Edge | Bluetooth / USB (`054C:0CE6`, `054C:0DF2`) | `dualsense` |
| Any Windows Bluetooth device with battery reporting | Bluetooth | Auto-detected via PnP |

## Quick Start

1. Download `OpenBattery-win-x64.zip` from Releases (or build from source) and extract `OpenBattery.exe` and `devices.json` into the same folder.
2. Run `OpenBattery.exe`.
3. On Windows 11, drag the OpenBattery icon out of the hidden tray overflow (`^`) onto the taskbar.
4. Left-click opens the popup; right-click opens the menu (Refresh, Edit `devices.json`, Copy HID Diagnostics, Autostart, Exit).

> **Note on Windows SmartScreen:** OpenBattery is an unsigned open-source binary built directly by GitHub Actions from this repository. On first run Windows may show "Windows protected your PC" — click **More info -> Run anyway**, or build it yourself with `build.ps1`.

## Build from Source

Requires only standard Windows 10/11 (.NET Framework 4.x `csc.exe` is built into Windows):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

## Adding a New 2.4 GHz Device

You do not need to edit C# code for standard HID devices.

1. Right-click the tray icon -> **Copy HID (VID/PID)** to see your device's `VID`, `PID`, `UsagePage`, and report lengths.
2. Open `devices.json` (right-click -> **Open devices.json**) and add an entry under `"devices"`:
   - `protocol: "output_input"` — sends an Output Report (`requestHex`, optional `wakeHex`, optional `checksum: "sum_last_byte"`), waits for an Input Report matching `matchPrefixHex`, reads `batteryOffset` and optional `statusOffset`.
   - `protocol: "feature_xor"` — sends a Feature Report (`reportId`, `requestHex`, `xorMask`), reads back the Feature Report, XOR-decodes it, and reads `batteryOffset` and `chargeOffset`.
3. Click **Refresh** in the popup — `devices.json` reloads automatically without restarting.
4. Open a Pull Request to share your profile with other users.

---

## По-русски

**OpenBattery** — лёгкая утилита для системного трея Windows 10/11, которая собирает заряд 2.4 ГГц девайсов (мыши, наушники, клавиатуры), геймпадов DualSense и любых Bluetooth-устройств в одном окне без тяжёлых фирменных хабов.

- Сборка из исходников: `powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1`
- Добавление новых 2.4 ГГц девайсов: через `devices.json` без перекомпиляции (правый клик по трею -> «Открыть devices.json» и «Скопировать HID (VID/PID)»).
- Bluetooth-устройства подхватываются автоматически.
