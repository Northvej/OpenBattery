using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace OpenBattery
{
    class TrayAppContext : ApplicationContext
    {
        private const string AutoStartRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegKey = @"Software\OpenBattery";
        private const string AppName = "OpenBattery";
        private const string RemoteDbUrl = "https://raw.githubusercontent.com/Northvej/OpenBattery/main/devices.json";
        private const string NewIssueUrl = "https://github.com/Northvej/OpenBattery/issues/new";

        private readonly NotifyIcon _trayIcon;
        private readonly PopupForm _popup;
        private readonly DevicePoller _poller = new DevicePoller();
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly ToolStripMenuItem _autoStartItem;
        private readonly ToolStripMenuItem _autoUpdateDbItem;
        private readonly HashSet<string> _notifiedLow = new HashSet<string>();
        private readonly EventWaitHandle _showEvent;
        private bool _isPolling;
        private bool _exiting;
        private Icon _currentIcon;

        public TrayAppContext(EventWaitHandle showEvent)
        {
            _showEvent = showEvent;
            _popup = new PopupForm(
                () => TriggerPollAsync(),
                group =>
                {
                    _poller.DismissGroup(group);
                    TriggerPollAsync();
                });
            var handle = _popup.Handle;

            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                ShowImageMargin = true,
                BackColor = Color.FromArgb(32, 32, 36),
                ForeColor = Color.FromArgb(240, 240, 245),
                Font = new Font("Segoe UI", 9f)
            };
            menu.Items.Add("Обновить сейчас", null, (s, e) => TriggerPollAsync());
            menu.Items.Add("Обновить базу устройств", null, (s, e) => UpdateDatabaseAsync(true));
            menu.Items.Add("Открыть devices.json", null, (s, e) => OpenConfigFile());
            menu.Items.Add("Сообщить о новом устройстве...", null, (s, e) => OpenNewDeviceIssue());
            menu.Items.Add("Скопировать HID (VID/PID)", null, (s, e) => CopyDiagnostics());
            menu.Items.Add(new ToolStripSeparator());

            _autoUpdateDbItem = new ToolStripMenuItem("Автообновление базы (GitHub)")
            {
                CheckOnClick = true,
                Checked = IsAutoUpdateDbEnabled()
            };
            _autoUpdateDbItem.Click += (s, e) => SetAutoUpdateDb(_autoUpdateDbItem.Checked);
            menu.Items.Add(_autoUpdateDbItem);

            _autoStartItem = new ToolStripMenuItem("Автозапуск с Windows")
            {
                CheckOnClick = true,
                Checked = IsAutoStartEnabled()
            };
            _autoStartItem.Click += (s, e) => SetAutoStart(_autoStartItem.Checked);
            menu.Items.Add(_autoStartItem);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выход", null, (s, e) => ExitApp());

            _currentIcon = CreateBatteryIcon(null);
            _trayIcon = new NotifyIcon
            {
                Icon = _currentIcon,
                Text = "OpenBattery",
                ContextMenuStrip = menu,
                Visible = true
            };

            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (_popup.Visible) _popup.Hide();
                    else
                    {
                        _popup.ShowNearTray();
                        TriggerPollAsync();
                    }
                }
            };

            // Listen for second-instance launch signal -> open popup immediately
            if (_showEvent != null)
            {
                Task.Run(() =>
                {
                    while (!_exiting)
                    {
                        if (_showEvent.WaitOne(500) && !_exiting && !_popup.IsDisposed && _popup.IsHandleCreated)
                        {
                            _popup.BeginInvoke((Action)(() =>
                            {
                                _popup.ShowNearTray();
                                TriggerPollAsync();
                            }));
                        }
                    }
                });
            }

            _pollTimer = new System.Windows.Forms.Timer { Interval = 400 };
            _pollTimer.Tick += (s, e) =>
            {
                if (_pollTimer.Interval != 180000) _pollTimer.Interval = 180000;
                TriggerPollAsync();
            };
            _pollTimer.Start();

            if (IsAutoUpdateDbEnabled())
            {
                Task.Delay(3500).ContinueWith(t =>
                {
                    if (!_exiting) UpdateDatabaseAsync(false);
                });
            }
        }

        private void TriggerPollAsync()
        {
            if (_isPolling || _exiting) return;
            _isPolling = true;

            Task.Run(() =>
            {
                try
                {
                    var results = _poller.PollAll();
                    if (!_exiting && !_popup.IsDisposed && _popup.IsHandleCreated)
                    {
                        _popup.BeginInvoke((Action)(() =>
                        {
                            _isPolling = false;
                            if (!_exiting) ApplyResults(results);
                        }));
                    }
                    else _isPolling = false;
                }
                catch
                {
                    _isPolling = false;
                }
            });
        }

        private void ApplyResults(List<DeviceStatus> devices)
        {
            _popup.UpdateDevices(devices);

            int? minPct = null;
            var parts = new List<string>();

            foreach (var d in devices)
            {
                if (!d.WiredOnly && d.Connected && !d.Sleeping && d.BatteryPercent.HasValue)
                {
                    int pct = d.BatteryPercent.Value;
                    if (!minPct.HasValue || pct < minPct.Value) minPct = pct;
                    parts.Add((string.IsNullOrEmpty(d.ShortName) ? d.Name : d.ShortName) + ": " + pct + "%");

                    if (pct <= 15 && !d.Charging)
                    {
                        if (!_notifiedLow.Contains(d.Id))
                        {
                            _notifiedLow.Add(d.Id);
                            _trayIcon.ShowBalloonTip(4000, "Низкий заряд: " + d.Name,
                                "Осталось " + pct + "% заряда.", ToolTipIcon.Warning);
                        }
                    }
                    else if (pct >= 20 || d.Charging)
                    {
                        _notifiedLow.Remove(d.Id);
                    }
                }
            }

            string tooltip = parts.Count > 0 ? string.Join(" | ", parts) : "OpenBattery: нет активных устройств";
            if (tooltip.Length > 63) tooltip = tooltip.Substring(0, 63);
            _trayIcon.Text = tooltip;

            var newIcon = CreateBatteryIcon(minPct);
            var oldIcon = _currentIcon;
            _currentIcon = newIcon;
            _trayIcon.Icon = newIcon;
            if (oldIcon != null) oldIcon.Dispose();
        }

        private void OpenConfigFile()
        {
            string path = ProfileLoader.GetConfigPath();
            if (File.Exists(path))
            {
                try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
            }
        }

        private void CopyDiagnostics()
        {
            try
            {
                string diag = DevicePoller.BuildHidDiagnostics();
                Clipboard.SetText(diag);
                _trayIcon.ShowBalloonTip(3000, "OpenBattery",
                    "HID-диагностика скопирована в буфер обмена.", ToolTipIcon.Info);
            }
            catch { }
        }

        private void OpenNewDeviceIssue()
        {
            try
            {
                string diag = DevicePoller.BuildHidDiagnostics();
                string title = Uri.EscapeDataString("Device request: <model name>");
                string body = Uri.EscapeDataString(
                    "### Device model\n<Write your device brand & model here>\n\n### HID Diagnostics\n```\n" + diag + "```\n");
                string url = NewIssueUrl + "?title=" + title + "&body=" + body;
                if (url.Length > 1900)
                {
                    Clipboard.SetText(diag);
                    url = NewIssueUrl + "?title=" + title;
                    _trayIcon.ShowBalloonTip(3500, "OpenBattery",
                        "HID-диагностика скопирована — вставьте её в открывшийся GitHub Issue.", ToolTipIcon.Info);
                }
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }

        private void UpdateDatabaseAsync(bool notifyUser)
        {
            Task.Run(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                    using (var wc = new WebClient { Encoding = Encoding.UTF8 })
                    {
                        wc.Headers.Add("User-Agent", "OpenBattery/0.2");
                        string json = wc.DownloadString(RemoteDbUrl);
                        var ser = new JavaScriptSerializer();
                        var parsed = ser.Deserialize<DeviceConfigFile>(json);
                        if (parsed == null || parsed.devices == null || parsed.devices.Count == 0)
                            throw new Exception("Invalid devices.json");

                        string path = ProfileLoader.GetConfigPath();
                        string current = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : "";
                        bool changed = !string.Equals(current.Trim(), json.Trim(), StringComparison.Ordinal);
                        if (changed)
                            File.WriteAllText(path, json, Encoding.UTF8);

                        if (!_exiting && !_popup.IsDisposed && _popup.IsHandleCreated)
                        {
                            _popup.BeginInvoke((Action)(() =>
                            {
                                if (changed) TriggerPollAsync();
                                if (notifyUser)
                                {
                                    _trayIcon.ShowBalloonTip(3000, "OpenBattery",
                                        changed ? ("База устройств обновлена (" + parsed.devices.Count + " профилей).")
                                                : "У вас уже актуальная база устройств.",
                                        ToolTipIcon.Info);
                                }
                            }));
                        }
                    }
                }
                catch
                {
                    if (notifyUser && !_exiting && !_popup.IsDisposed && _popup.IsHandleCreated)
                    {
                        _popup.BeginInvoke((Action)(() =>
                            _trayIcon.ShowBalloonTip(3000, "OpenBattery",
                                "Не удалось обновить devices.json с GitHub.", ToolTipIcon.Warning)));
                    }
                }
            });
        }

        private static bool IsAutoUpdateDbEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsRegKey, false))
                {
                    if (key == null) return true;
                    object val = key.GetValue("AutoUpdateDb");
                    return val == null || Convert.ToInt32(val) != 0;
                }
            }
            catch { return true; }
        }

        private static void SetAutoUpdateDb(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsRegKey))
                {
                    if (key != null) key.SetValue("AutoUpdateDb", enable ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static Icon CreateBatteryIcon(int? minPercent)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color fill;
                if (!minPercent.HasValue) fill = Color.FromArgb(148, 163, 184);
                else if (minPercent.Value <= 15) fill = Color.FromArgb(248, 113, 113);
                else if (minPercent.Value <= 35) fill = Color.FromArgb(251, 191, 36);
                else fill = Color.FromArgb(52, 211, 153);

                using (var pen = new Pen(Color.FromArgb(235, 235, 240), 2.2f))
                using (var capBrush = new SolidBrush(Color.FromArgb(235, 235, 240)))
                {
                    g.DrawRectangle(pen, 7, 6, 18, 23);
                    g.FillRectangle(capBrush, 12, 2, 8, 4);
                }

                int pct = minPercent.HasValue ? Math.Max(8, Math.Min(100, minPercent.Value)) : 0;
                if (pct > 0)
                {
                    int maxH = 18;
                    int h = Math.Max(2, (int)(maxH * (pct / 100.0)));
                    using (var fillBrush = new SolidBrush(fill))
                        g.FillRectangle(fillBrush, 10, 9 + (maxH - h), 12, h);
                }

                IntPtr hIcon = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
                finally { HidNative.DestroyIcon(hIcon); }
            }
        }

        private static bool RunHidden(string fileName, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo(fileName, arguments)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(4000);
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        private static bool IsAutoStartEnabled()
        {
            if (RunHidden("schtasks.exe", "/Query /TN \"" + AppName + "\""))
                return true;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegKey, false))
                    return key != null && key.GetValue(AppName) != null;
            }
            catch { return false; }
        }

        private static void SetAutoStart(bool enable)
        {
            // Always clean legacy HKCU\...\Run entry to avoid Windows Attachment Manager security prompt on logon
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegKey, true))
                {
                    if (key != null) key.DeleteValue(AppName, false);
                }
            }
            catch { }

            if (enable)
            {
                string tr = "\\\"" + Application.ExecutablePath + "\\\"";
                bool ok = RunHidden("schtasks.exe", "/Create /F /SC ONLOGON /TN \"" + AppName + "\" /TR \"" + tr + "\"");
                if (!ok)
                {
                    // Fallback to registry Run if Task Scheduler is restricted
                    try
                    {
                        using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegKey, true))
                            if (key != null) key.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                    }
                    catch { }
                }
            }
            else
            {
                RunHidden("schtasks.exe", "/Delete /F /TN \"" + AppName + "\"");
            }
        }

        private void ExitApp()
        {
            _exiting = true;
            _pollTimer.Stop();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _popup.Close();
            if (_currentIcon != null) _currentIcon.Dispose();
            ExitThread();
        }
    }

    class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(32, 32, 36); } }
        public override Color MenuBorder { get { return Color.FromArgb(58, 58, 68); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(58, 58, 68); } }
        public override Color MenuItemSelected { get { return Color.FromArgb(52, 52, 62); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(32, 32, 36); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(32, 32, 36); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(32, 32, 36); } }
        public override Color SeparatorDark { get { return Color.FromArgb(52, 52, 62); } }
        public override Color SeparatorLight { get { return Color.FromArgb(52, 52, 62); } }
        public override Color CheckBackground { get { return Color.FromArgb(52, 211, 153); } }
        public override Color CheckSelectedBackground { get { return Color.FromArgb(52, 211, 153); } }
    }

    class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Color.FromArgb(240, 240, 245);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Color.FromArgb(52, 52, 62)))
                e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }
    }
}
