using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenBattery
{
    /// <summary>
    /// Native Win32 Shell_NotifyIconW wrapper with a stable NIF_GUID and automatic recovery.
    /// Avoids .NET Framework WinForms NotifyIcon bugs on Windows 11 startup.
    /// </summary>
    class NativeTrayIcon : NativeWindow, IDisposable
    {
        private const int WM_USER = 0x0400;
        private const int WM_TRAY = WM_USER + 101;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_CONTEXTMENU = 0x007B;

        private const uint NIM_ADD = 0x00000000;
        private const uint NIM_MODIFY = 0x00000001;
        private const uint NIM_DELETE = 0x00000002;
        private const uint NIM_SETVERSION = 0x00000004;

        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;
        private const uint NIF_INFO = 0x00000010;
        private const uint NIF_GUID = 0x00000020;

        private const uint NIIF_INFO = 0x00000001;
        private const uint NIIF_WARNING = 0x00000002;

        // Stable GUID so Windows 11 remembers pinned tray position across reboots
        private static readonly Guid TrayIconGuid = new Guid("8F5E3A2D-6B4C-4E19-9D7A-1C2B3A4D5E6F");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATAW
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private readonly int _taskbarCreatedMsg;
        private readonly System.Windows.Forms.Timer _ensureTimer;
        private Icon _icon;
        private string _tooltip = "OpenBattery";
        private bool _added;
        private bool _disposed;

        public event Action LeftClick;
        public event Action RightClick;

        public NativeTrayIcon(Icon initialIcon, string initialTooltip)
        {
            _icon = initialIcon;
            _tooltip = Truncate(initialTooltip, 127);
            _taskbarCreatedMsg = HidNative.RegisterWindowMessage("TaskbarCreated");

            // Create a real top-level hidden message window so HWND_BROADCAST (TaskbarCreated) is always received
            CreateHandle(new CreateParams
            {
                Caption = "OpenBatteryTrayHost",
                Style = unchecked((int)0x80000000), // WS_POPUP (not visible, not message-only!)
                ExStyle = 0x00000080 // WS_EX_TOOLWINDOW
            });

            TryAddOrModify();

            // Retry every 2 seconds if Shell_NotifyIconW failed during Windows startup,
            // and periodically verify icon presence (every 15 seconds) via NIM_MODIFY
            _ensureTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            _ensureTimer.Tick += (s, e) =>
            {
                if (_disposed) return;
                if (!_added)
                {
                    if (TryAddOrModify())
                        _ensureTimer.Interval = 15000;
                }
                else
                {
                    // Health check: if explorer restarted and dropped our icon, NIM_MODIFY returns false -> re-add
                    if (!ModifyIcon())
                    {
                        _added = false;
                        _ensureTimer.Interval = 2000;
                        TryAddOrModify();
                    }
                }
            };
            _ensureTimer.Start();
        }

        public void Update(Icon newIcon, string tooltip)
        {
            if (_disposed) return;
            var old = _icon;
            _icon = newIcon;
            _tooltip = Truncate(tooltip, 127);
            TryAddOrModify();
            if (old != null && !ReferenceEquals(old, newIcon))
                old.Dispose();
        }

        public void ShowBalloon(string title, string text, bool warning)
        {
            if (_disposed || !_added || Handle == IntPtr.Zero) return;
            var nid = CreateBaseData();
            nid.uFlags = NIF_INFO | NIF_GUID;
            nid.szInfoTitle = Truncate(title, 63);
            nid.szInfo = Truncate(text, 255);
            nid.dwInfoFlags = warning ? NIIF_WARNING : NIIF_INFO;
            Shell_NotifyIconW(NIM_MODIFY, ref nid);
        }

        public void ShowContextMenu(ContextMenuStrip menu)
        {
            if (_disposed || menu == null || Handle == IntPtr.Zero) return;
            SetForegroundWindow(Handle);
            menu.Show(Cursor.Position);
        }

        private bool TryAddOrModify()
        {
            if (_disposed || Handle == IntPtr.Zero) return false;
            if (_added)
            {
                if (ModifyIcon()) return true;
                _added = false;
            }

            // Clear any stale entry with the same GUID first (e.g. after crash/force-kill)
            var del = CreateBaseData();
            del.uFlags = NIF_GUID;
            Shell_NotifyIconW(NIM_DELETE, ref del);

            var nid = CreateBaseData();
            nid.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_GUID;
            nid.uCallbackMessage = WM_TRAY;
            nid.hIcon = _icon != null ? _icon.Handle : IntPtr.Zero;
            nid.szTip = _tooltip;

            if (Shell_NotifyIconW(NIM_ADD, ref nid))
            {
                _added = true;
                return true;
            }
            return false;
        }

        private bool ModifyIcon()
        {
            if (_disposed || Handle == IntPtr.Zero) return false;
            var nid = CreateBaseData();
            nid.uFlags = NIF_ICON | NIF_TIP | NIF_GUID;
            nid.hIcon = _icon != null ? _icon.Handle : IntPtr.Zero;
            nid.szTip = _tooltip;
            return Shell_NotifyIconW(NIM_MODIFY, ref nid);
        }

        private NOTIFYICONDATAW CreateBaseData()
        {
            return new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATAW)),
                hWnd = Handle,
                uID = 1,
                guidItem = TrayIconGuid
            };
        }

        protected override void WndProc(ref Message m)
        {
            if (_taskbarCreatedMsg != 0 && m.Msg == _taskbarCreatedMsg)
            {
                _added = false;
                TryAddOrModify();
            }
            else if (m.Msg == WM_TRAY)
            {
                int lParam = (int)(m.LParam.ToInt64() & 0xFFFF);
                if (lParam == WM_LBUTTONUP)
                {
                    var h = LeftClick;
                    if (h != null) h();
                }
                else if (lParam == WM_RBUTTONUP || lParam == WM_CONTEXTMENU)
                {
                    var h = RightClick;
                    if (h != null) h();
                }
            }
            base.WndProc(ref m);
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length > max ? s.Substring(0, max) : s;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _ensureTimer.Stop(); _ensureTimer.Dispose(); } catch { }
            if (Handle != IntPtr.Zero)
            {
                try
                {
                    var nid = CreateBaseData();
                    nid.uFlags = NIF_GUID;
                    Shell_NotifyIconW(NIM_DELETE, ref nid);
                }
                catch { }
                try { DestroyHandle(); } catch { }
            }
            if (_icon != null)
            {
                try { _icon.Dispose(); } catch { }
                _icon = null;
            }
        }
    }
}
