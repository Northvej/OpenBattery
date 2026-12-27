using System;
using System.Collections.Generic;

namespace OpenBattery
{
    public enum DeviceKind
    {
        Mouse,
        Headset,
        Gamepad,
        Keyboard,
        Bluetooth
    }

    public class DeviceStatus
    {
        public string Id;
        public string Group;
        public string Name;
        public string ShortName;
        public DeviceKind Kind;
        public bool Connected;
        public bool Sleeping;
        public bool Charging;
        public bool WiredOnly;
        public int? BatteryPercent;
        public string Detail;
        public DateTime LastUpdated;
    }

    public class DeviceConfigFile
    {
        public int version { get; set; }
        public List<DeviceProfile> devices { get; set; }
    }

    public class DeviceProfile
    {
        public string id { get; set; }
        public string group { get; set; }
        public string name { get; set; }
        public string shortName { get; set; }
        public string kind { get; set; }
        public string protocol { get; set; }
        public string vid { get; set; }
        public string pid { get; set; }
        public string usagePage { get; set; }
        public string usage { get; set; }
        public int reportLength { get; set; }
        public string reportId { get; set; }
        public string wakeHex { get; set; }
        public string requestHex { get; set; }
        public string xorMask { get; set; }
        public string checksum { get; set; }
        public string responseCmdHex { get; set; }
        public string matchPrefixHex { get; set; }
        public int batteryOffset { get; set; }
        public int chargeOffset { get; set; }
        public int statusOffset { get; set; }
        public int chargingValue { get; set; }
        public int fullValue { get; set; }
        public int sleepValue { get; set; }
        public int delayMs { get; set; }
        public int timeoutMs { get; set; }
        public string connectionLabel { get; set; }

        public ushort VidU16 { get { return ParseHex16(vid); } }
        public ushort PidU16 { get { return ParseHex16(pid); } }
        public ushort? UsagePageU16 { get { return string.IsNullOrEmpty(usagePage) ? (ushort?)null : ParseHex16(usagePage); } }
        public ushort? UsageU16 { get { return string.IsNullOrEmpty(usage) ? (ushort?)null : ParseHex16(usage); } }

        public DeviceKind ParsedKind
        {
            get
            {
                string k = (kind ?? "").Trim().ToLowerInvariant();
                if (k == "mouse") return DeviceKind.Mouse;
                if (k == "headset") return DeviceKind.Headset;
                if (k == "gamepad") return DeviceKind.Gamepad;
                if (k == "keyboard") return DeviceKind.Keyboard;
                return DeviceKind.Bluetooth;
            }
        }

        private static ushort ParseHex16(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            s = s.Trim().Replace("0x", "").Replace("0X", "");
            ushort v;
            return ushort.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v) ? v : (ushort)0;
        }
    }
}
