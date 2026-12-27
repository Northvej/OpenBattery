# OpenBattery

Lightweight Windows 10/11 system tray utility that shows battery levels for wireless PC peripherals (2.4 GHz HID dongles, DualSense gamepads, and Bluetooth devices) in one place.

- Single native ~55 KB executable (no Electron, no heavy vendor hubs, zero external dependencies).
- Open `devices.json` profile database: add new 2.4 GHz mice, keyboards, and headsets without recompiling.
- Automatic Windows Bluetooth battery detection (`DEVPKEY_Bluetooth_Battery`).
- Optional one-click `devices.json` updates from GitHub (can be disabled in the tray menu for 100% offline use).
- Zero telemetry: nothing is ever sent in the background.
- Low-battery notifications (<= 15%), dynamic tray icon color, dismiss button (`x`) for disconnected devices, and Windows autostart.

## Supported Devices (out of the box)

| Device | Connection | Protocol in `devices.json` |
|---|---|---|
| MCHOSE A7 V2 Ultra+ | 2.4 GHz dongle (`3837:100B`) | `feature_xor` |
| MCHOSE V9 Pro (and S9 Pro / G9 Pro / V9 on `291D:385D`) | 2.4 GHz dongle (`291D:385D`) | `output_input` |
| Aula F99 | 2.4 GHz dongle (`3554:FA09`) / USB (`258A:010C`) | `output_input` / `feature_plain` |
| Sony DualSense / DualSense Edge | Bluetooth / USB (`054C:0CE6`, `054C:0DF2`) | `dualsense` |
| Any Windows Bluetooth device with battery reporting | Bluetooth | Auto-detected via PnP |

## Installation

1. **Installer (recommended):** Download `OpenBattery-Setup.exe` from Releases (installs to `%LOCALAPPDATA%\OpenBattery`, no admin rights required, adds Start Menu shortcut and optional autostart).
2. **Portable:** Download `OpenBattery-portable-win-x64.zip`, extract `OpenBattery.exe` and `devices.json` into the same folder, and run `OpenBattery.exe`.

On Windows 11, drag the OpenBattery icon out of the hidden tray overflow (`^`) onto the taskbar.

> **Note on Windows SmartScreen:** OpenBattery is an unsigned open-source binary built directly by GitHub Actions from this repository. On first run Windows may show "Windows protected your PC" — click **More info -> Run anyway**, or build it yourself with `build.ps1`.

## Build from Source

Requires only standard Windows 10/11 (.NET Framework 4.x `csc.exe` is built into Windows):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

## Adding a New 2.4 GHz Device

You do not need to edit C# code for standard HID devices.

1. Right-click the tray icon -> **Report new device...** (or **Copy HID (VID/PID)**) to inspect your device's `VID`, `PID`, `UsagePage`, and report lengths.
2. Open `devices.json` (right-click -> **Open devices.json**) and add an entry under `"devices"`:
   - `protocol: "output_input"` — sends an Output Report (`requestHex`, optional `checksum: "sum_last_byte"`), waits for an Input Report matching `matchPrefixHex`, reads `batteryOffset` and optional `statusOffset`.
   - `protocol: "feature_xor"` — sends a Feature Report (`reportId`, `requestHex`, `xorMask`), reads back the Feature Report, XOR-decodes it, and reads `batteryOffset` and `chargeOffset`.
   - `protocol: "feature_plain"` — sends an unmasked Feature Report (`reportId`, `requestHex`), reads back `batteryOffset` and `chargeOffset`.
3. Click Refresh in the popup — `devices.json` reloads automatically without restarting.
4. Open a Pull Request to share your profile with other users.

---

## По-русски

**OpenBattery** — лёгкая утилита для системного трея Windows 10/11, которая собирает заряд 2.4 ГГц девайсов (мыши, наушники, клавиатуры), геймпадов DualSense и любых Bluetooth-устройств в одном окне без тяжёлых фирменных хабов.

- Установка: скачай `OpenBattery-Setup.exe` из раздела Releases (ставится без прав администратора, создаёт ярлык и опциональный автозапуск) или портативный `OpenBattery-portable-win-x64.zip`.
- Приватность: программа ничего не отправляет в фоне. Автообновление базы `devices.json` с GitHub можно отключить в меню трея.
- Сборка из исходников: `powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1`.
