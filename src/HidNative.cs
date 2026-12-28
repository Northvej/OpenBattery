using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace OpenBattery
{
    public class HidEndpoint
    {
        public string Path;
        public ushort Vid;
        public ushort Pid;
        public ushort UsagePage;
        public ushort Usage;
        public ushort InLen;
        public ushort OutLen;
        public ushort FeatLen;
        public string ProductName;
    }

    public class BluetoothBatteryInfo
    {
        public string InstanceId;
        public string Name;
        public int BatteryPercent;
    }

    static class HidNative
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct SP_DEVICE_INTERFACE_DETAIL_DATA
        {
            public int cbSize;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 512)]
            public string DevicePath;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA
        {
            public int cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid hidGuid);
        [DllImport("hid.dll")] public static extern bool HidD_GetAttributes(SafeFileHandle handle, ref HIDD_ATTRIBUTES attr);
        [DllImport("hid.dll")] public static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsedData);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS caps);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetFeature(SafeFileHandle handle, byte[] buffer, int length);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] buffer, int length);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] public static extern bool HidD_GetProductString(SafeFileHandle handle, StringBuilder buffer, int bufferLength);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr devInfo, IntPtr devInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr devInfo, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, ref SP_DEVICE_INTERFACE_DETAIL_DATA detailData, int detailSize, out int requiredSize, IntPtr devInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInfo(IntPtr devInfo, uint memberIndex, ref SP_DEVINFO_DATA devInfoData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDevicePropertyW(IntPtr devInfo, ref SP_DEVINFO_DATA devInfoData, ref DEVPROPKEY propertyKey, out uint propertyType, byte[] propertyBuffer, uint propertyBufferSize, out uint requiredSize, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr devInfo);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern SafeFileHandle CreateFile(string fileName, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle handle, byte[] buffer, uint numBytesToRead, out uint numBytesRead, ref NativeOverlapped overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle handle, byte[] buffer, uint numBytesToWrite, out uint numBytesWritten, ref NativeOverlapped overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle handle, ref NativeOverlapped overlapped, out uint bytesTransferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle handle, IntPtr overlapped);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool DestroyIcon(IntPtr handle);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool DeleteFile(string lpFileName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        public const uint DIGCF_PRESENT = 0x02;
        public const uint DIGCF_ALLCLASSES = 0x04;
        public const uint DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 1;
        public const uint FILE_SHARE_WRITE = 2;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;

        // DEVPKEY_Bluetooth_Battery = {104EA319-6EE2-4701-BD47-8DDBF425BBE5}, 2
        private static DEVPROPKEY DEVPKEY_Bluetooth_Battery = new DEVPROPKEY
        {
            fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
            pid = 2
        };

        // DEVPKEY_Device_FriendlyName = {A45C254E-DF1C-4EFD-8020-67D146A850E0}, 14
        private static DEVPROPKEY DEVPKEY_Device_FriendlyName = new DEVPROPKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };

        // DEVPKEY_Device_InstanceId = {78C34FC8-104A-4ACA-9EA4-524D52996E57}, 256
        private static DEVPROPKEY DEVPKEY_Device_InstanceId = new DEVPROPKEY
        {
            fmtid = new Guid("78C34FC8-104A-4ACA-9EA4-524D52996E57"),
            pid = 256
        };

        public static List<HidEndpoint> EnumerateHid(HashSet<ushort> vendorFilter, bool includeProductNames = false)
        {
            var list = new List<HidEndpoint>();
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr devInfo = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (devInfo == IntPtr.Zero || devInfo == new IntPtr(-1)) return list;

            try
            {
                uint idx = 0;
                var ifData = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                while (SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref hidGuid, idx++, ref ifData))
                {
                    var detail = new SP_DEVICE_INTERFACE_DETAIL_DATA { cbSize = IntPtr.Size == 8 ? 8 : 6 };
                    int req;
                    if (!SetupDiGetDeviceInterfaceDetail(devInfo, ref ifData, ref detail, Marshal.SizeOf(detail), out req, IntPtr.Zero))
                        continue;

                    string path = detail.DevicePath;
                    using (var h = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
                    {
                        if (h.IsInvalid) continue;
                        var attr = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                        if (!HidD_GetAttributes(h, ref attr)) continue;
                        if (vendorFilter != null && !vendorFilter.Contains(attr.VendorID)) continue;

                        HIDP_CAPS caps = new HIDP_CAPS();
                        IntPtr pp;
                        if (HidD_GetPreparsedData(h, out pp))
                        {
                            HidP_GetCaps(pp, out caps);
                            HidD_FreePreparsedData(pp);
                        }

                        string prodName = null;
                        if (includeProductNames)
                        {
                            var sb = new StringBuilder(128);
                            if (HidD_GetProductString(h, sb, sb.Capacity * 2))
                                prodName = sb.ToString().Trim();
                        }

                        list.Add(new HidEndpoint
                        {
                            Path = path,
                            Vid = attr.VendorID,
                            Pid = attr.ProductID,
                            UsagePage = caps.UsagePage,
                            Usage = caps.Usage,
                            InLen = caps.InputReportByteLength,
                            OutLen = caps.OutputReportByteLength,
                            FeatLen = caps.FeatureReportByteLength,
                            ProductName = prodName
                        });
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }
            return list;
        }

        public static List<BluetoothBatteryInfo> EnumerateBluetoothBatteries()
        {
            var results = new List<BluetoothBatteryInfo>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            IntPtr devInfo = SetupDiGetClassDevsW(IntPtr.Zero, "BTHENUM", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (devInfo == IntPtr.Zero || devInfo == new IntPtr(-1)) return results;

            try
            {
                uint idx = 0;
                var devData = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                byte[] batBuf = new byte[4];
                byte[] strBuf = new byte[512];

                while (SetupDiEnumDeviceInfo(devInfo, idx++, ref devData))
                {
                    uint propType, reqSize;
                    if (!SetupDiGetDevicePropertyW(devInfo, ref devData, ref DEVPKEY_Bluetooth_Battery, out propType, batBuf, (uint)batBuf.Length, out reqSize, 0))
                        continue;

                    int pct = batBuf[0];
                    if (pct < 0 || pct > 100) continue;

                    string name = "Bluetooth Device";
                    if (SetupDiGetDevicePropertyW(devInfo, ref devData, ref DEVPKEY_Device_FriendlyName, out propType, strBuf, (uint)strBuf.Length, out reqSize, 0) && reqSize >= 2)
                    {
                        name = Encoding.Unicode.GetString(strBuf, 0, (int)reqSize).TrimEnd('\0').Trim();
                    }

                    string instId = "";
                    if (SetupDiGetDevicePropertyW(devInfo, ref devData, ref DEVPKEY_Device_InstanceId, out propType, strBuf, (uint)strBuf.Length, out reqSize, 0) && reqSize >= 2)
                    {
                        instId = Encoding.Unicode.GetString(strBuf, 0, (int)reqSize).TrimEnd('\0').Trim();
                    }

                    if (seenNames.Add(name))
                    {
                        results.Add(new BluetoothBatteryInfo
                        {
                            InstanceId = instId,
                            Name = name,
                            BatteryPercent = pct
                        });
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }
            return results;
        }

        public static byte[] ReadWithTimeout(SafeFileHandle h, int len, int timeoutMs)
        {
            byte[] buf = new byte[len];
            using (var ev = new ManualResetEvent(false))
            {
                var ov = new NativeOverlapped { EventHandle = ev.SafeWaitHandle.DangerousGetHandle() };
                uint read = 0;
                bool ok = ReadFile(h, buf, (uint)len, out read, ref ov);
                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 997) return null;
                    if (!ev.WaitOne(timeoutMs))
                    {
                        CancelIoEx(h, IntPtr.Zero);
                        return null;
                    }
                    if (!GetOverlappedResult(h, ref ov, out read, false)) return null;
                }
                if (read == 0) return null;
                byte[] res = new byte[read];
                Array.Copy(buf, res, read);
                return res;
            }
        }

        public static bool WriteWithTimeout(SafeFileHandle h, byte[] data, int timeoutMs)
        {
            using (var ev = new ManualResetEvent(false))
            {
                var ov = new NativeOverlapped { EventHandle = ev.SafeWaitHandle.DangerousGetHandle() };
                uint written = 0;
                bool ok = WriteFile(h, data, (uint)data.Length, out written, ref ov);
                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 997) return false;
                    if (!ev.WaitOne(timeoutMs))
                    {
                        CancelIoEx(h, IntPtr.Zero);
                        return false;
                    }
                    return GetOverlappedResult(h, ref ov, out written, false);
                }
                return true;
            }
        }
    }
}
