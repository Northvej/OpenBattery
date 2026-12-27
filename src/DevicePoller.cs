using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace OpenBattery
{
    class DevicePoller
    {
        private List<DeviceProfile> _profiles = new List<DeviceProfile>();
        private DateTime _configMtime = DateTime.MinValue;
        private readonly Dictionary<string, int> _lastKnownBattery = new Dictionary<string, int>();
        private readonly HashSet<string> _seenGroups = new HashSet<string>();
        private readonly object _stateLock = new object();

        public void DismissGroup(string group)
        {
            if (string.IsNullOrEmpty(group)) return;
            lock (_stateLock)
            {
                _seenGroups.Remove(group);
            }
        }

        private void EnsureProfilesLoaded()
        {
            string path = ProfileLoader.GetConfigPath();
            if (!File.Exists(path)) return;
            DateTime mtime = File.GetLastWriteTimeUtc(path);
            if (mtime != _configMtime || _profiles.Count == 0)
            {
                _profiles = ProfileLoader.Load();
                _configMtime = mtime;
            }
        }

        public List<DeviceStatus> PollAll()
        {
            EnsureProfilesLoaded();

            var vendorFilter = new HashSet<ushort>();
            foreach (var p in _profiles)
            {
                if (p.VidU16 != 0) vendorFilter.Add(p.VidU16);
            }

            var endpoints = HidNative.EnumerateHid(vendorFilter.Count > 0 ? vendorFilter : null);
            var results = new List<DeviceStatus>();
            var activeGroups = new HashSet<string>();
            bool dualSenseFound = false;

            // 1. Poll matched HID profiles from devices.json
            foreach (var p in _profiles)
            {
                string grp = string.IsNullOrEmpty(p.group) ? p.id : p.group;
                if (activeGroups.Contains(grp)) continue;

                var ep = FindMatchingEndpoint(endpoints, p);
                if (ep == null) continue;

                var st = PollProfile(p, ep);
                if (st != null && st.Connected)
                {
                    results.Add(st);
                    activeGroups.Add(grp);
                    lock (_stateLock) { _seenGroups.Add(grp); }
                    if (string.Equals(p.protocol, "dualsense", StringComparison.OrdinalIgnoreCase))
                        dualSenseFound = true;
                }
            }

            // 2. Keep previously seen groups visible as disconnected/off during this session
            HashSet<string> seenSnapshot;
            lock (_stateLock) { seenSnapshot = new HashSet<string>(_seenGroups); }

            foreach (var p in _profiles)
            {
                string grp = string.IsNullOrEmpty(p.group) ? p.id : p.group;
                if (activeGroups.Contains(grp) || !seenSnapshot.Contains(grp)) continue;
                activeGroups.Add(grp);
                results.Add(new DeviceStatus
                {
                    Id = p.id,
                    Group = grp,
                    Name = p.name,
                    ShortName = string.IsNullOrEmpty(p.shortName) ? p.name : p.shortName,
                    Kind = p.ParsedKind,
                    Connected = false,
                    Detail = "Отключено",
                    LastUpdated = DateTime.Now
                });
            }

            // 3. Auto-detect Windows Bluetooth devices via DEVPKEY_Bluetooth_Battery
            var btDevices = HidNative.EnumerateBluetoothBatteries();
            foreach (var bt in btDevices)
            {
                // Avoid duplicating DualSense if already polled via HID
                if (dualSenseFound && bt.InstanceId != null &&
                    (bt.InstanceId.IndexOf("054c", StringComparison.OrdinalIgnoreCase) >= 0) &&
                    (bt.InstanceId.IndexOf("0ce6", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     bt.InstanceId.IndexOf("0df2", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                string shortName = bt.Name.Length > 8 ? bt.Name.Substring(0, 8).Trim() : bt.Name;
                results.Add(new DeviceStatus
                {
                    Id = "bt_" + bt.InstanceId,
                    Group = "bt_" + bt.Name,
                    Name = bt.Name,
                    ShortName = shortName,
                    Kind = DeviceKind.Bluetooth,
                    Connected = true,
                    BatteryPercent = bt.BatteryPercent,
                    Detail = "Bluetooth",
                    LastUpdated = DateTime.Now
                });
            }

            return results;
        }

        private static HidEndpoint FindMatchingEndpoint(List<HidEndpoint> endpoints, DeviceProfile p)
        {
            ushort vid = p.VidU16;
            ushort pid = p.PidU16;
            ushort? up = p.UsagePageU16;
            ushort? u = p.UsageU16;

            foreach (var ep in endpoints)
            {
                if (ep.Vid != vid || ep.Pid != pid) continue;
                if (up.HasValue && ep.UsagePage != up.Value) continue;
                if (u.HasValue && ep.Usage != u.Value) continue;
                if (p.reportLength > 0)
                {
                    string proto = (p.protocol ?? "").ToLowerInvariant();
                    if (proto == "output_input" && (ep.OutLen != p.reportLength || ep.InLen != p.reportLength))
                        continue;
                    if (proto == "feature_xor" && ep.FeatLen < p.reportLength)
                        continue;
                    if (proto == "feature_plain" && ep.FeatLen < p.reportLength)
                        continue;
                }
                if (string.Equals(p.protocol, "dualsense", StringComparison.OrdinalIgnoreCase) && ep.UsagePage != 0x0001)
                    continue;
                return ep;
            }
            return null;
        }

        private DeviceStatus PollProfile(DeviceProfile p, HidEndpoint ep)
        {
            string proto = (p.protocol ?? "").Trim().ToLowerInvariant();
            if (proto == "feature_xor") return PollFeatureXor(p, ep);
            if (proto == "feature_plain") return PollFeaturePlain(p, ep);
            if (proto == "output_input") return PollOutputInput(p, ep);
            if (proto == "dualsense") return PollDualSense(p, ep);
            if (proto == "usb_presence")
            {
                return new DeviceStatus
                {
                    Id = p.id,
                    Group = p.group,
                    Name = p.name,
                    ShortName = string.IsNullOrEmpty(p.shortName) ? p.name : p.shortName,
                    Kind = p.ParsedKind,
                    Connected = true,
                    WiredOnly = true,
                    Detail = string.IsNullOrEmpty(p.connectionLabel) ? "USB" : p.connectionLabel,
                    LastUpdated = DateTime.Now
                };
            }
            return null;
        }

        private DeviceStatus PollFeaturePlain(DeviceProfile p, HidEndpoint ep)
        {
            var st = NewBaseStatus(p, true);
            string connLabel = string.IsNullOrEmpty(p.connectionLabel) ? "USB" : p.connectionLabel;
            st.Detail = connLabel;

            try
            {
                using (var rw = HidNative.CreateFile(ep.Path, HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                    HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE, IntPtr.Zero, HidNative.OPEN_EXISTING,
                    HidNative.FILE_FLAG_OVERLAPPED, IntPtr.Zero))
                {
                    if (rw.IsInvalid)
                    {
                        st.WiredOnly = true;
                        st.Detail = "Подключена по " + connLabel;
                        return st;
                    }

                    byte reportId = ProfileLoader.ParseHexByte(p.reportId, 0);
                    byte[] reqBytes = ProfileLoader.ParseHexBytes(p.requestHex);
                    int len = ep.FeatLen;
                    byte[] feat = new byte[len];
                    feat[0] = reportId;
                    for (int i = 0; i < reqBytes.Length && (i + 1) < len; i++)
                        feat[i + 1] = reqBytes[i];

                    if (HidNative.HidD_SetFeature(rw, feat, feat.Length))
                    {
                        Thread.Sleep(p.delayMs > 0 ? p.delayMs : 30);
                        byte[] resp = new byte[len];
                        resp[0] = reportId;
                        if (HidNative.HidD_GetFeature(rw, resp, resp.Length))
                        {
                            int pct = (p.batteryOffset < resp.Length) ? resp[p.batteryOffset] : 0;
                            int chgRaw = (p.chargeOffset > 0 && p.chargeOffset < resp.Length) ? resp[p.chargeOffset] : 0;

                            if (pct > 0 && pct <= 100)
                            {
                                st.BatteryPercent = pct;
                                _lastKnownBattery[st.Id] = pct;
                                bool isFull = ((chgRaw >> 4) & 0x0F) == 1 || pct == 100;
                                bool isCharging = (chgRaw & 0x0F) == p.chargingValue || (!isFull && connLabel == "USB");
                                st.Charging = isCharging;
                                st.Detail = isFull ? ("Заряжена (" + connLabel + ")") : ("Заряжается (" + connLabel + ")");
                                return st;
                            }
                        }
                    }

                    st.WiredOnly = true;
                    st.Detail = "Подключена по " + connLabel;
                }
            }
            catch
            {
                st.WiredOnly = true;
                st.Detail = "Подключена по " + connLabel;
            }
            return st;
        }

        private DeviceStatus PollFeatureXor(DeviceProfile p, HidEndpoint ep)
        {
            var st = NewBaseStatus(p, true);
            string connLabel = string.IsNullOrEmpty(p.connectionLabel) ? "2.4 GHz" : p.connectionLabel;

            try
            {
                using (var rw = HidNative.CreateFile(ep.Path, HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                    HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE, IntPtr.Zero, HidNative.OPEN_EXISTING,
                    HidNative.FILE_FLAG_OVERLAPPED, IntPtr.Zero))
                {
                    if (rw.IsInvalid) { st.Detail = connLabel + " (нет доступа)"; return st; }

                    byte reportId = ProfileLoader.ParseHexByte(p.reportId, 0);
                    byte xorMask = ProfileLoader.ParseHexByte(p.xorMask, 0);
                    byte[] reqBytes = ProfileLoader.ParseHexBytes(p.requestHex);

                    int len = ep.FeatLen;
                    byte[] feat = new byte[len];
                    feat[0] = reportId;
                    for (int i = 1; i < len; i++) feat[i] = xorMask;
                    for (int i = 0; i < reqBytes.Length && (i + 1) < len; i++)
                        feat[i + 1] = (byte)(reqBytes[i] ^ xorMask);

                    if (!HidNative.HidD_SetFeature(rw, feat, feat.Length))
                    {
                        st.Detail = connLabel + " (ожидание)";
                        return st;
                    }

                    Thread.Sleep(p.delayMs > 0 ? p.delayMs : 45);

                    byte[] resp = new byte[len];
                    resp[0] = reportId;
                    if (!HidNative.HidD_GetFeature(rw, resp, resp.Length))
                    {
                        st.Detail = connLabel + " (нет ответа)";
                        return st;
                    }

                    byte[] dec = new byte[len];
                    dec[0] = resp[0];
                    for (int i = 1; i < len; i++) dec[i] = (byte)(resp[i] ^ xorMask);

                    if (!string.IsNullOrEmpty(p.responseCmdHex))
                    {
                        byte expectedCmd = ProfileLoader.ParseHexByte(p.responseCmdHex);
                        if (dec.Length < 2 || dec[1] != expectedCmd)
                        {
                            st.Detail = connLabel;
                            return st;
                        }
                    }

                    int pct = (p.batteryOffset < dec.Length) ? dec[p.batteryOffset] : 0;
                    int chg = (p.chargeOffset > 0 && p.chargeOffset < dec.Length) ? dec[p.chargeOffset] : 0;

                    if (pct > 0 && pct <= 100)
                    {
                        st.BatteryPercent = pct;
                        _lastKnownBattery[st.Id] = pct;
                        st.Charging = (p.chargeOffset > 0 && chg == p.chargingValue);
                        st.Detail = st.Charging ? "Заряжается" : connLabel;
                    }
                    else
                    {
                        st.Sleeping = true;
                        int last;
                        if (_lastKnownBattery.TryGetValue(st.Id, out last)) st.BatteryPercent = last;
                        st.Detail = "Спит (" + connLabel + ")";
                    }
                }
            }
            catch
            {
                st.Detail = "Ошибка опроса";
            }
            return st;
        }

        private DeviceStatus PollOutputInput(DeviceProfile p, HidEndpoint ep)
        {
            var st = NewBaseStatus(p, true);
            string connLabel = string.IsNullOrEmpty(p.connectionLabel) ? "2.4 GHz" : p.connectionLabel;
            int len = p.reportLength > 0 ? p.reportLength : ep.OutLen;
            int timeout = p.timeoutMs > 0 ? p.timeoutMs : 400;

            try
            {
                using (var rw = HidNative.CreateFile(ep.Path, HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                    HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE, IntPtr.Zero, HidNative.OPEN_EXISTING,
                    HidNative.FILE_FLAG_OVERLAPPED, IntPtr.Zero))
                {
                    if (rw.IsInvalid) { st.Detail = connLabel + " (нет доступа)"; return st; }

                    // Optional wake / handshake packet
                    if (!string.IsNullOrEmpty(p.wakeHex))
                    {
                        byte[] wake = BuildPacket(ProfileLoader.ParseHexBytes(p.wakeHex), len, p.checksum);
                        if (HidNative.WriteWithTimeout(rw, wake, 300))
                            HidNative.ReadWithTimeout(rw, ep.InLen, 250);
                    }

                    byte[] cmd = BuildPacket(ProfileLoader.ParseHexBytes(p.requestHex), len, p.checksum);
                    byte[] matchPrefix = ProfileLoader.ParseHexBytes(p.matchPrefixHex);

                    for (int sendTry = 0; sendTry < 2; sendTry++)
                    {
                        if (!HidNative.WriteWithTimeout(rw, cmd, 400))
                        {
                            st.Detail = connLabel;
                            return st;
                        }

                        for (int attempt = 0; attempt < 4; attempt++)
                        {
                            var r = HidNative.ReadWithTimeout(rw, ep.InLen, timeout);
                            if (r == null) break;
                            if (!MatchesPrefix(r, matchPrefix)) continue;

                            int pct = (p.batteryOffset < r.Length) ? r[p.batteryOffset] : 0;
                            int statusVal = (p.statusOffset > 0 && p.statusOffset < r.Length) ? r[p.statusOffset] : -1;

                            if ((p.sleepValue > 0 && statusVal == p.sleepValue) || pct == 0 || pct > 100)
                            {
                                st.Sleeping = true;
                                int last;
                                if (_lastKnownBattery.TryGetValue(st.Id, out last)) st.BatteryPercent = last;
                                st.Detail = "Спит / выключено";
                            }
                            else
                            {
                                st.BatteryPercent = pct;
                                _lastKnownBattery[st.Id] = pct;
                                st.Charging = (p.chargingValue > 0 && statusVal == p.chargingValue);
                                if (st.Charging) st.Detail = "Заряжается";
                                else if (p.fullValue > 0 && statusVal == p.fullValue) st.Detail = "Заряжено (" + connLabel + ")";
                                else st.Detail = connLabel;
                            }
                            return st;
                        }

                        Thread.Sleep(80);
                    }

                    st.Sleeping = true;
                    int prev;
                    if (_lastKnownBattery.TryGetValue(st.Id, out prev)) st.BatteryPercent = prev;
                    st.Detail = "Спит / нет ответа";
                }
            }
            catch
            {
                st.Detail = "Ошибка опроса";
            }
            return st;
        }

        private DeviceStatus PollDualSense(DeviceProfile p, HidEndpoint ep)
        {
            var st = NewBaseStatus(p, true);
            bool isBt = ep.InLen >= 78;

            try
            {
                using (var rw = HidNative.CreateFile(ep.Path, HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                    HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE, IntPtr.Zero, HidNative.OPEN_EXISTING,
                    HidNative.FILE_FLAG_OVERLAPPED, IntPtr.Zero))
                {
                    if (rw.IsInvalid)
                    {
                        st.Detail = isBt ? "Bluetooth (занят)" : "USB (занят)";
                        return st;
                    }

                    if (isBt && ep.FeatLen >= 41)
                    {
                        byte[] feat = new byte[ep.FeatLen];
                        feat[0] = 0x05;
                        HidNative.HidD_GetFeature(rw, feat, feat.Length);
                    }

                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        var r = HidNative.ReadWithTimeout(rw, ep.InLen, 350);
                        if (r == null) continue;

                        byte? batByte = null;
                        if (isBt)
                        {
                            // In BT mode, only extended report 0x31 contains valid battery data; 0x01 has zeroes
                            if (r[0] == 0x31 && r.Length > 54) batByte = r[54];
                        }
                        else
                        {
                            if (r[0] == 0x01 && r.Length > 53) batByte = r[53];
                        }

                        if (batByte.HasValue)
                        {
                            byte b = batByte.Value;
                            int rawLevel = b & 0x0F;
                            int chargeState = (b >> 4) & 0x0F;
                            int pct = (chargeState == 2 || rawLevel >= 9) ? 100 : Math.Min(100, (rawLevel + 1) * 10);

                            st.BatteryPercent = pct;
                            st.Charging = (chargeState == 1);
                            string conn = isBt ? "Bluetooth" : "USB";
                            if (chargeState == 1) st.Detail = "Заряжается (" + conn + ")";
                            else if (chargeState == 2) st.Detail = "Заряжен (" + conn + ")";
                            else st.Detail = conn;
                            return st;
                        }
                    }
                    st.Detail = isBt ? "Bluetooth" : "USB";
                }
            }
            catch
            {
                st.Detail = "Ошибка опроса";
            }
            return st;
        }

        public static string BuildHidDiagnostics()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== OpenBattery HID Diagnostics ===");
            var all = HidNative.EnumerateHid(null, true);
            foreach (var ep in all)
            {
                if (ep.UsagePage < 0xFF00 && ep.Vid != 0x054C) continue;
                sb.AppendFormat("VID={0:X4} PID={1:X4} UP={2:X4} U={3:X4} In={4} Out={5} Feat={6} Name=\"{7}\"\r\n",
                    ep.Vid, ep.Pid, ep.UsagePage, ep.Usage, ep.InLen, ep.OutLen, ep.FeatLen, ep.ProductName ?? "");
            }
            sb.AppendLine("=== Bluetooth Batteries ===");
            foreach (var bt in HidNative.EnumerateBluetoothBatteries())
            {
                sb.AppendFormat("{0}: {1}% ({2})\r\n", bt.Name, bt.BatteryPercent, bt.InstanceId);
            }
            return sb.ToString();
        }

        private static DeviceStatus NewBaseStatus(DeviceProfile p, bool connected)
        {
            return new DeviceStatus
            {
                Id = p.id,
                Group = string.IsNullOrEmpty(p.group) ? p.id : p.group,
                Name = p.name,
                ShortName = string.IsNullOrEmpty(p.shortName) ? p.name : p.shortName,
                Kind = p.ParsedKind,
                Connected = connected,
                LastUpdated = DateTime.Now
            };
        }

        private static byte[] BuildPacket(byte[] payload, int length, string checksumMode)
        {
            byte[] buf = new byte[length];
            Array.Copy(payload, buf, Math.Min(payload.Length, length));
            if (string.Equals(checksumMode, "sum_last_byte", StringComparison.OrdinalIgnoreCase) && length > 1)
            {
                int sum = 0;
                for (int i = 0; i < length - 1; i++) sum += buf[i];
                buf[length - 1] = (byte)(sum & 0xFF);
            }
            return buf;
        }

        private static bool MatchesPrefix(byte[] data, byte[] prefix)
        {
            if (prefix == null || prefix.Length == 0) return true;
            if (data == null || data.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
                if (data[i] != prefix[i]) return false;
            return true;
        }
    }
}
