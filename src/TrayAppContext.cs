using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace OpenBattery
{
    class TrayAppContext : ApplicationContext
    {
        private const string AutoStartRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "OpenBattery";

        private readonly NotifyIcon _trayIcon;
        private readonly PopupForm _popup;
        private readonly DevicePoller _poller = new DevicePoller();
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly ToolStripMenuItem _autoStartItem;
        private readonly HashSet<string> _notifiedLow = new HashSet<string>();
        private readonly EventWaitHandle _showEvent;
        private bool _isPolling;
        private bool _exiting;
        private Icon _currentIcon;

        public TrayAppContext(EventWaitHandle showEvent)
        {
            _showEvent = showEvent;
            _popup = new PopupForm(() => TriggerPollAsync());
            var _ = _popup.Handle;

            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                ShowImageMargin = true,
                BackColor = Color.FromArgb(32, 32, 36),
                ForeColor = Color.FromArgb(240, 240, 245),
                Font = new Font("Segoe UI", 9f)
            };
            menu.Items.Add("Обновить сейчас", null, (s, e) => TriggerPollAsync());
            menu.Items.Add("Открыть devices.json", null, (s, e) => OpenConfigFile());
            menu.Items.Add("Скопировать HID (VID/PID)", null, (s, e) => CopyDiagnostics());
            menu.Items.Add(new ToolStripSeparator());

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

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegKey, false))
                    return key != null && key.GetValue(AppName) != null;
            }
            catch { return false; }
        }

        private static void SetAutoStart(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegKey, true))
                {
                    if (key == null) return;
                    if (enable) key.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(AppName, false);
                }
            }
            catch { }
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
