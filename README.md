# OpenBattery

Lightweight Windows 10/11 system tray utility that shows battery levels for wireless PC peripherals (2.4 GHz HID dongles, DualSense gamepads, and Bluetooth devices) in one place.

[Download Latest Release](https://github.com/Northvej/OpenBattery/releases/latest) | [По-русски](#по-русски)

![OpenBattery UI](assets/screenshot.png)

## Why OpenBattery

- **Single ~60 KB native app** — no Electron, no heavy vendor hubs running in the background, zero external dependencies.
- **Open `devices.json` database** — add new 2.4 GHz mice, keyboards, and headsets without recompiling.
- **Automatic Bluetooth detection** — any Windows Bluetooth device with battery reporting (`DEVPKEY_Bluetooth_Battery`) appears automatically.
- **Privacy first** — zero telemetry, nothing is ever sent in the background. Optional `devices.json` auto-update from GitHub can be disabled in the tray menu for 100% offline use.
- **Battery friendly** — background polling runs once every 3 minutes (instant refresh when you click the tray icon).
- **Tray UX** — dynamic icon color, low-battery notifications (<= 15%), dismiss button (`x`) for disconnected devices, and optional Windows autostart.

## Supported Devices (out of the box)

| Device | Connection | Protocol in `devices.json` |
|---|---|---|
| MCHOSE A7 V2 Ultra+ | 2.4 GHz dongle (`3837:100B`) | `feature_xor` |
| MCHOSE V9 Pro (also S9 Pro / G9 Pro / V9 on `291D:385D`) | 2.4 GHz dongle (`291D:385D`) | `output_input` |
| Aula F99 | 2.4 GHz dongle (`3554:FA09`) / USB (`258A:010C`) | `output_input` / `feature_plain` |
| Sony DualSense / DualSense Edge | Bluetooth / USB (`054C:0CE6`, `054C:0DF2`) | `dualsense` |
| Any Windows Bluetooth device with battery reporting | Bluetooth | Auto-detected via PnP |

## Installation

1. Open [Releases](https://github.com/Northvej/OpenBattery/releases/latest):
   - **Installer (recommended):** download and run `OpenBattery-Setup.exe` (installs to `%LOCALAPPDATA%\OpenBattery`, no admin rights needed, creates Start Menu shortcut and optional autostart).
   - **Portable:** download `OpenBattery-portable-win-x64.zip`, extract `OpenBattery.exe` and `devices.json` into the same folder, and run `OpenBattery.exe`.
2. On Windows 11, open the hidden tray overflow (`^` near the clock) and drag the OpenBattery icon onto the taskbar so it stays visible.
3. **Left-click** the tray icon to view battery levels; **right-click** for settings and tools.

> **Windows SmartScreen notice:** OpenBattery is an unsigned open-source binary built directly by GitHub Actions from this repository. On first run Windows may show "Windows protected your PC" — click **More info -> Run anyway**, or build it yourself using `build.ps1`.

## My Device Is Not Listed

If your Bluetooth device supports standard Windows battery reporting, it will show up automatically.

For a 2.4 GHz dongle that is not yet in `devices.json`:
1. Make sure the dongle is plugged in and OpenBattery is running.
2. Right-click the tray icon -> **Report new device...**
3. A pre-filled GitHub Issue with your HID `VID/PID` info will open in your browser. Fill in your device brand/model and submit it (you can review everything before posting).

## Adding a Profile Manually (`devices.json`)

You do not need to edit C# code for standard HID devices. Right-click the tray icon -> **Open devices.json**, add an entry under `"devices"`, and click the refresh button in the popup.

Example (`output_input` protocol):

```json
{
  "id": "my_headset",
  "group": "my_headset",
  "name": "My Wireless Headset",
  "shortName": "HS",
  "kind": "headset",
  "protocol": "output_input",
  "vid": "291D",
  "pid": "385D",
  "usagePage": "FF90",
  "reportLength": 64,
  "requestHex": "55 65 01",
  "matchPrefixHex": "55 65",
  "batteryOffset": 2,
  "statusOffset": 3,
  "chargingValue": 3,
  "fullValue": 4,
  "sleepValue": 26,
  "timeoutMs": 350,
  "connectionLabel": "2.4 GHz"
}
```

Supported protocols:
- `output_input` — sends an Output Report (`requestHex`, optional `checksum: "sum_last_byte"`), waits for an Input Report matching `matchPrefixHex`, reads `batteryOffset` and optional `statusOffset`.
- `feature_xor` — sends a Feature Report (`reportId`, `requestHex`, `xorMask`), reads it back, XOR-decodes it, and reads `batteryOffset` and `chargeOffset`.
- `feature_plain` — sends an unmasked Feature Report (`reportId`, `requestHex`), reads back `batteryOffset` and `chargeOffset`.

Pull Requests adding new devices to `devices.json` are welcome.

## Build from Source

Requires only standard Windows 10/11 (.NET Framework 4.x `csc.exe` is built into Windows):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

---

## По-русски

**OpenBattery** — лёгкая утилита для системного трея Windows 10/11, которая показывает заряд 2.4 ГГц девайсов (мыши, наушники, клавиатуры), геймпадов DualSense и любых Bluetooth-устройств в одном окне — без установки тяжёлых фирменных хабов.

### Особенности

- Весит ~60 КБ, без Electron и сторонних библиотек.
- Все 2.4 ГГц девайсы описаны в открытом файле `devices.json` — новые модели добавляются без перекомпиляции.
- Любые Bluetooth-устройства с поддержкой заряда в Windows подхватываются автоматически.
- Фоновый опрос раз в 3 минуты (не сажает батарею), при клике по трею обновляется мгновенно.
- Полная приватность: программа ничего не отправляет в фоне. Автообновление `devices.json` с GitHub можно отключить галочкой в меню трея.
- Цветная иконка в трее, уведомления при заряде <= 15%, кнопка `×` для скрытия отключённых устройств и опциональный автозапуск с Windows.

### Установка

1. Перейди в [Releases](https://github.com/Northvej/OpenBattery/releases/latest):
   - **Установщик (рекомендуется):** скачай и запусти `OpenBattery-Setup.exe` — ставится в `%LOCALAPPDATA%\OpenBattery` без прав администратора, создаёт ярлык в меню «Пуск» и при желании добавляется в автозапуск.
   - **Портативная версия:** скачай `OpenBattery-portable-win-x64.zip`, распакуй `OpenBattery.exe` и `devices.json` в одну папку и запусти `OpenBattery.exe`.
2. В Windows 11 новая иконка по умолчанию скрыта под стрелкой `^` рядом с часами — перетащи её мышкой на панель задач, чтобы всегда была на виду.
3. **Левый клик** по иконке открывает список заряда, **правый клик** — меню настроек.

> **Если появилось окно «Windows защитила ваш компьютер» (SmartScreen):** у OpenBattery нет платной коммерческой подписи, релиз собирается напрямую из открытого кода через GitHub Actions. Нажми **Подробнее -> Выполнить в любом случае** (или собери `.exe` сам через `build.ps1`).

### Моего устройства нет в списке

- **Bluetooth-устройства** должны появиться сами, если Windows видит их заряд.
- **2.4 ГГц донгл:** нажми правой кнопкой по иконке в трее -> **Сообщить о новом устройстве...** В браузере откроется готовый шаблон GitHub Issue с `VID/PID` твоих устройств — впиши название модели и отправь (перед отправкой ты сам видишь весь текст).

### Сборка из исходников

Нужна только обычная Windows 10/11 (компилятор `csc.exe` встроен в систему):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```
