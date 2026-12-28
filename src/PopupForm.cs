using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OpenBattery
{
    class PopupForm : Form
    {
        private List<DeviceStatus> _devices = new List<DeviceStatus>();
        private DateTime _lastRefresh = DateTime.MinValue;
        private readonly Action _onRefreshClick;
        private readonly Action<string> _onDismissDevice;
        private readonly Action _onTaskbarCreated;
        private readonly int _taskbarCreatedMsg;
        private Rectangle _refreshBtnRect;
        private readonly Dictionary<int, Rectangle> _dismissRects = new Dictionary<int, Rectangle>();
        private bool _refreshHovered;
        private int _hoveredCardIndex = -1;
        private int _hoveredDismissIndex = -1;

        public PopupForm(Action onRefreshClick, Action<string> onDismissDevice, Action onTaskbarCreated)
        {
            _onRefreshClick = onRefreshClick;
            _onDismissDevice = onDismissDevice;
            _onTaskbarCreated = onTaskbarCreated;
            _taskbarCreatedMsg = HidNative.RegisterWindowMessage("TaskbarCreated");
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(27, 27, 31);
            Size = new Size(344, 136);
            StartPosition = FormStartPosition.Manual;

            Deactivate += (s, e) => Hide();
            MouseMove += OnMouseMoveHandler;
            MouseLeave += (s, e) =>
            {
                if (_refreshHovered || _hoveredCardIndex != -1 || _hoveredDismissIndex != -1)
                {
                    _refreshHovered = false;
                    _hoveredCardIndex = -1;
                    _hoveredDismissIndex = -1;
                    Cursor = Cursors.Default;
                    Invalidate();
                }
            };
            MouseClick += OnMouseClickHandler;
        }

        protected override void WndProc(ref Message m)
        {
            if (_taskbarCreatedMsg != 0 && m.Msg == _taskbarCreatedMsg)
            {
                if (_onTaskbarCreated != null) _onTaskbarCreated();
            }
            base.WndProc(ref m);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int pref = 2; // DWMWCP_ROUND (Windows 11)
                HidNative.DwmSetWindowAttribute(Handle, 33, ref pref, sizeof(int));
            }
            catch { }
        }

        public void UpdateDevices(List<DeviceStatus> devices)
        {
            _devices = devices ?? new List<DeviceStatus>();
            _lastRefresh = DateTime.Now;
            int rows = Math.Max(1, _devices.Count);
            int height = 60 + rows * 70 + 10;
            if (Height != height)
            {
                Height = height;
                if (Visible) RepositionNearTray();
            }
            Invalidate();
        }

        public void ShowNearTray()
        {
            RepositionNearTray();
            Show();
            Activate();
        }

        private void RepositionNearTray()
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);
        }

        private void OnMouseMoveHandler(object sender, MouseEventArgs e)
        {
            bool hovBtn = _refreshBtnRect.Contains(e.Location);
            int hovCard = -1;
            int hovDismiss = -1;
            int y = 60;
            for (int i = 0; i < _devices.Count; i++)
            {
                if (new Rectangle(12, y, Width - 24, 62).Contains(e.Location))
                {
                    hovCard = i;
                    Rectangle dr;
                    if (_dismissRects.TryGetValue(i, out dr) && dr.Contains(e.Location))
                        hovDismiss = i;
                    break;
                }
                y += 70;
            }

            if (hovBtn != _refreshHovered || hovCard != _hoveredCardIndex || hovDismiss != _hoveredDismissIndex)
            {
                _refreshHovered = hovBtn;
                _hoveredCardIndex = hovCard;
                _hoveredDismissIndex = hovDismiss;
                Cursor = (hovBtn || hovDismiss != -1) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        private void OnMouseClickHandler(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_refreshBtnRect.Contains(e.Location))
            {
                if (_onRefreshClick != null) _onRefreshClick();
                return;
            }
            foreach (var kv in _dismissRects)
            {
                if (kv.Value.Contains(e.Location) && kv.Key >= 0 && kv.Key < _devices.Count)
                {
                    var dev = _devices[kv.Key];
                    if (_onDismissDevice != null) _onDismissDevice(dev.Group);
                    return;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Subtle outer border
            using (var borderPen = new Pen(Color.FromArgb(52, 52, 62), 1))
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);

            // Header logo icon (mini battery)
            DrawHeaderLogo(g, 16, 17);

            // Header title & timestamp
            using (var titleFont = new Font("Segoe UI Semibold", 10.5f))
            using (var subFont = new Font("Segoe UI", 8f))
            using (var whiteBrush = new SolidBrush(Color.FromArgb(242, 242, 247)))
            using (var mutedBrush = new SolidBrush(Color.FromArgb(142, 142, 158)))
            {
                g.DrawString("OpenBattery", titleFont, whiteBrush, 38, 13);
                string timeStr = _lastRefresh == DateTime.MinValue ? "Опрос устройств..." : "Обновлено в " + _lastRefresh.ToString("HH:mm:ss");
                g.DrawString(timeStr, subFont, mutedBrush, 38, 33);
            }

            // Circular refresh icon button
            _refreshBtnRect = new Rectangle(Width - 44, 15, 30, 30);
            using (var btnBrush = new SolidBrush(_refreshHovered ? Color.FromArgb(62, 62, 74) : Color.FromArgb(40, 40, 48)))
            using (var btnBorder = new Pen(Color.FromArgb(58, 58, 70), 1))
            {
                FillRoundedRect(g, btnBrush, _refreshBtnRect, 8);
                DrawRoundedRect(g, btnBorder, _refreshBtnRect, 8);
            }
            DrawRefreshIcon(g, _refreshBtnRect, _refreshHovered ? Color.FromArgb(245, 245, 250) : Color.FromArgb(190, 190, 205));

            // Header divider
            using (var divPen = new Pen(Color.FromArgb(40, 40, 48), 1))
                g.DrawLine(divPen, 14, 52, Width - 14, 52);

            if (_devices.Count == 0)
            {
                using (var emptyFont = new Font("Segoe UI", 9f))
                using (var mutedBrush = new SolidBrush(Color.FromArgb(150, 150, 165)))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString("Подключённых устройств не найдено", emptyFont, mutedBrush, new Rectangle(12, 60, Width - 24, 62), sf);
                }
                return;
            }

            _dismissRects.Clear();
            int y = 60;
            for (int i = 0; i < _devices.Count; i++)
            {
                DrawDeviceCard(g, i, _devices[i], new Rectangle(12, y, Width - 24, 62), i == _hoveredCardIndex);
                y += 70;
            }
        }

        private void DrawDeviceCard(Graphics g, int index, DeviceStatus d, Rectangle rect, bool hovered)
        {
            Color cardBg = hovered ? Color.FromArgb(44, 44, 52) : Color.FromArgb(37, 37, 43);
            Color cardBorder = hovered ? Color.FromArgb(66, 66, 78) : Color.FromArgb(48, 48, 56);

            using (var cardBrush = new SolidBrush(cardBg))
            using (var borderPen = new Pen(cardBorder, 1))
            {
                FillRoundedRect(g, cardBrush, rect, 10);
                DrawRoundedRect(g, borderPen, rect, 10);
            }

            Color accent = GetStatusColor(d);

            // Icon container
            var badgeRect = new Rectangle(rect.X + 11, rect.Y + 13, 36, 36);
            using (var badgeBrush = new SolidBrush(Color.FromArgb(32, accent)))
                FillRoundedRect(g, badgeBrush, badgeRect, 9);

            DrawDeviceVectorIcon(g, d.Kind, badgeRect, accent);

            // Name & status detail
            int textX = rect.X + 56;
            using (var nameFont = new Font("Segoe UI Semibold", 9.5f))
            using (var detailFont = new Font("Segoe UI", 8f))
            using (var nameBrush = new SolidBrush(Color.FromArgb(242, 242, 247)))
            using (var detailBrush = new SolidBrush(Color.FromArgb(148, 148, 164)))
            {
                var nameRect = new RectangleF(textX, rect.Y + 9, rect.Width - 132, 18);
                var sfTrim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(d.Name, nameFont, nameBrush, nameRect, sfTrim);
                g.DrawString(d.Detail ?? "", detailFont, detailBrush, textX, rect.Y + 27);
            }

            // Right side: dismiss button (x) for disconnected devices, otherwise percentage + bolt
            if (!d.Connected)
            {
                var dismissRect = new Rectangle(rect.Right - 36, rect.Y + 19, 24, 24);
                _dismissRects[index] = dismissRect;
                bool dismissHov = (_hoveredDismissIndex == index);
                using (var bg = new SolidBrush(dismissHov ? Color.FromArgb(72, 46, 52) : Color.FromArgb(46, 46, 54)))
                using (var pen = new Pen(dismissHov ? Color.FromArgb(248, 113, 113) : Color.FromArgb(150, 150, 166), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    FillRoundedRect(g, bg, dismissRect, 6);
                    int cx = dismissRect.X + dismissRect.Width / 2;
                    int cy = dismissRect.Y + dismissRect.Height / 2;
                    g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                    g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4);
                }
            }
            else
            {
                string rightText = d.WiredOnly ? "USB" :
                                   d.BatteryPercent.HasValue ? (d.BatteryPercent.Value + "%") : "—";

                using (var pctFont = new Font("Segoe UI Semibold", 11.5f))
                using (var pctBrush = new SolidBrush(accent))
                {
                    var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                    var pctSize = g.MeasureString(rightText, pctFont);
                    g.DrawString(rightText, pctFont, pctBrush, new RectangleF(rect.X, rect.Y + 10, rect.Width - 13, 22), sfRight);

                    if (d.Charging && d.BatteryPercent.HasValue)
                    {
                        float boltX = rect.Right - 13 - pctSize.Width - 11;
                        float boltY = rect.Y + 13;
                        DrawBoltIcon(g, boltX, boltY, accent);
                    }
                }
            }

            // Full-width subtle progress bar under text
            int barX = textX;
            int barW = rect.Right - 13 - barX;
            int barH = 4;
            int barY = rect.Y + 47;

            if (!d.WiredOnly && d.BatteryPercent.HasValue)
            {
                using (var bg = new SolidBrush(Color.FromArgb(56, 56, 66)))
                using (var fg = new SolidBrush(accent))
                {
                    FillRoundedRect(g, bg, new Rectangle(barX, barY, barW, barH), 2);
                    int fillW = Math.Max(4, (int)(barW * (d.BatteryPercent.Value / 100.0)));
                    FillRoundedRect(g, fg, new Rectangle(barX, barY, fillW, barH), 2);
                }
            }
            else if (d.WiredOnly && d.Connected)
            {
                using (var fg = new SolidBrush(Color.FromArgb(70, accent)))
                    FillRoundedRect(g, fg, new Rectangle(barX, barY, barW, barH), 2);
            }
        }

        private static void DrawHeaderLogo(Graphics g, int x, int y)
        {
            Color c = Color.FromArgb(52, 211, 153);
            using (var pen = new Pen(c, 1.7f))
            using (var fill = new SolidBrush(c))
            {
                DrawRoundedRect(g, pen, new Rectangle(x, y + 3, 13, 19), 3);
                g.FillRectangle(fill, x + 4, y, 5, 3);
                g.FillRectangle(fill, x + 3, y + 10, 7, 9);
            }
        }

        private static void DrawRefreshIcon(Graphics g, Rectangle r, Color color)
        {
            using (var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                int cx = r.X + r.Width / 2;
                int cy = r.Y + r.Height / 2;
                var arcRect = new Rectangle(cx - 6, cy - 6, 12, 12);
                g.DrawArc(pen, arcRect, -45, 290);
                // Arrowhead at top-right
                g.DrawLine(pen, cx + 4, cy - 5, cx + 7, cy - 5);
                g.DrawLine(pen, cx + 5, cy - 8, cx + 5, cy - 4);
            }
        }

        private static void DrawBoltIcon(Graphics g, float x, float y, Color color)
        {
            var pts = new PointF[]
            {
                new PointF(x + 5.5f, y),
                new PointF(x + 1.0f, y + 7.5f),
                new PointF(x + 4.8f, y + 7.5f),
                new PointF(x + 3.5f, y + 14.0f),
                new PointF(x + 8.5f, y + 6.0f),
                new PointF(x + 4.8f, y + 6.0f)
            };
            using (var brush = new SolidBrush(color))
                g.FillPolygon(brush, pts);
        }

        private static void DrawDeviceVectorIcon(Graphics g, DeviceKind kind, Rectangle r, Color color)
        {
            int cx = r.X + r.Width / 2;
            int cy = r.Y + r.Height / 2;
            using (var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var fill = new SolidBrush(color))
            {
                switch (kind)
                {
                    case DeviceKind.Mouse:
                        DrawRoundedRect(g, pen, new Rectangle(cx - 6, cy - 9, 12, 18), 6);
                        g.DrawLine(pen, cx, cy - 5, cx, cy - 2);
                        break;

                    case DeviceKind.Headset:
                        g.DrawArc(pen, cx - 8, cy - 8, 16, 15, 180, 180);
                        FillRoundedRect(g, fill, new Rectangle(cx - 9, cy, 4, 8), 2);
                        FillRoundedRect(g, fill, new Rectangle(cx + 5, cy, 4, 8), 2);
                        break;

                    case DeviceKind.Keyboard:
                        DrawRoundedRect(g, pen, new Rectangle(cx - 10, cy - 6, 20, 12), 2);
                        for (int kx = -7; kx <= 5; kx += 4)
                            g.FillRectangle(fill, cx + kx, cy - 3, 2, 2);
                        g.FillRectangle(fill, cx - 5, cy + 2, 10, 2);
                        break;

                    case DeviceKind.Gamepad:
                        DrawRoundedRect(g, pen, new Rectangle(cx - 10, cy - 6, 20, 11), 5);
                        g.DrawLine(pen, cx - 6, cy - 1, cx - 2, cy - 1);
                        g.DrawLine(pen, cx - 4, cy - 3, cx - 4, cy + 1);
                        g.FillEllipse(fill, cx + 3, cy - 3, 2.5f, 2.5f);
                        g.FillEllipse(fill, cx + 6, cy - 1, 2.5f, 2.5f);
                        break;

                    default: // Bluetooth rune
                        g.DrawLine(pen, cx, cy - 8, cx, cy + 8);
                        g.DrawLine(pen, cx, cy - 8, cx + 5, cy - 3);
                        g.DrawLine(pen, cx + 5, cy - 3, cx - 4, cy + 4);
                        g.DrawLine(pen, cx, cy + 8, cx + 5, cy + 3);
                        g.DrawLine(pen, cx + 5, cy + 3, cx - 4, cy - 4);
                        break;
                }
            }
        }

        private static Color GetStatusColor(DeviceStatus d)
        {
            if (!d.Connected) return Color.FromArgb(120, 120, 136);
            if (d.WiredOnly) return Color.FromArgb(96, 165, 250);
            if (d.Sleeping) return Color.FromArgb(148, 163, 184);
            if (d.Charging) return Color.FromArgb(96, 165, 250);
            if (!d.BatteryPercent.HasValue) return Color.FromArgb(148, 163, 184);
            int p = d.BatteryPercent.Value;
            if (p <= 15) return Color.FromArgb(248, 113, 113);
            if (p <= 35) return Color.FromArgb(251, 191, 36);
            return Color.FromArgb(52, 211, 153);
        }

        private static void FillRoundedRect(Graphics g, Brush brush, Rectangle bounds, int radius)
        {
            using (var path = CreateRoundedPath(bounds, radius))
                g.FillPath(brush, path);
        }

        private static void DrawRoundedRect(Graphics g, Pen pen, Rectangle bounds, int radius)
        {
            using (var path = CreateRoundedPath(bounds, radius))
                g.DrawPath(pen, path);
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            if (d <= 0) { path.AddRectangle(bounds); return path; }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
