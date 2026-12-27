using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace OpenBattery
{
    static class ProfileLoader
    {
        public static string GetConfigPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(exeDir, "devices.json");
        }

        public static List<DeviceProfile> Load()
        {
            string path = GetConfigPath();
            if (!File.Exists(path)) return new List<DeviceProfile>();

            try
            {
                string json = File.ReadAllText(path);
                var ser = new JavaScriptSerializer();
                var cfg = ser.Deserialize<DeviceConfigFile>(json);
                return (cfg != null && cfg.devices != null) ? cfg.devices : new List<DeviceProfile>();
            }
            catch
            {
                return new List<DeviceProfile>();
            }
        }

        public static byte[] ParseHexBytes(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return new byte[0];
            var parts = hex.Trim().Split(new[] { ' ', ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<byte>(parts.Length);
            foreach (var p in parts)
            {
                string clean = p.Replace("0x", "").Replace("0X", "");
                byte b;
                if (byte.TryParse(clean, System.Globalization.NumberStyles.HexNumber, null, out b))
                    list.Add(b);
            }
            return list.ToArray();
        }

        public static byte ParseHexByte(string hex, byte fallback = 0)
        {
            var arr = ParseHexBytes(hex);
            return arr.Length > 0 ? arr[0] : fallback;
        }
    }
}
