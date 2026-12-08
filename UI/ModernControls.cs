using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SebFull.UI
{
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(15, 17, 23);
        public static readonly Color Sidebar = Color.FromArgb(19, 22, 30);
        public static readonly Color Card = Color.FromArgb(24, 28, 38);
        public static readonly Color InputBg = Color.FromArgb(17, 20, 28);
        public static readonly Color Border = Color.FromArgb(42, 48, 66);
        public static readonly Color Accent = Color.FromArgb(99, 102, 241);
        public static readonly Color AccentHover = Color.FromArgb(118, 121, 250);
        public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color Success = Color.FromArgb(34, 197, 94);

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            if (radius <= 0) { path.AddRectangle(bounds); return path; }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public sealed class ModernCard : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 12;

        public ModernCard()
        {
            DoubleBuffered = true;
            BackColor = Theme.Card;
            Padding = new Padding(16);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, CornerRadius))
            using (var bg = new SolidBrush(Theme.Card))
            using (var border = new Pen(Theme.Border, 1f))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
            }
        }
    }

    public sealed class ModernToggle : Control
    {
        private bool _checked;
        private bool _hover;
        public event EventHandler CheckedChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public ModernToggle()
        {
            DoubleBuffered = true;
            Size = new Size(46, 24);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? Theme.Card);

            Rectangle track = new Rectangle(1, 1, Width - 3, Height - 3);
            Color trackColor = _checked
                ? (_hover ? Theme.AccentHover : Theme.Accent)
                : (_hover ? Color.FromArgb(60, 68, 90) : Color.FromArgb(48, 55, 74));

            using (GraphicsPath path = Theme.RoundedRect(track, (Height - 3) / 2))
            using (var br = new SolidBrush(trackColor))
            {
                e.Graphics.FillPath(br, path);
            }

            int knobSize = Height - 8;
            int knobX = _checked ? Width - knobSize - 5 : 4;
            using (var knob = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(knob, knobX, 4, knobSize, knobSize);
            }
        }
    }

    public sealed class ModernButton : Button
    {
        private bool _hover;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsPrimary { get; set; } = true;

        public ModernButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Size = new Size(130, 36);
            DoubleBuffered = true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? Theme.Card);

            Color fill = IsPrimary
                ? (_hover ? Theme.AccentHover : Theme.Accent)
                : (_hover ? Color.FromArgb(45, 52, 70) : Color.FromArgb(34, 39, 54));

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, 8))
            using (var br = new SolidBrush(fill))
            {
                e.Graphics.FillPath(br, path);
                if (!IsPrimary)
                {
                    using (var pen = new Pen(Theme.Border, 1f))
                        e.Graphics.DrawPath(pen, path);
                }
            }

            TextRenderer.DrawText(
                e.Graphics, Text, Font, rect, Theme.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    public sealed class ModernSlider : Control
    {
        private int _min = 0;
        private int _max = 100;
        private int _value = 50;
        private bool _dragging;

        public event EventHandler ValueChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Minimum { get => _min; set { _min = value; if (_value < _min) Value = _min; Invalidate(); } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Maximum { get => _max; set { _max = value; if (_value > _max) Value = _max; Invalidate(); } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Max(_min, Math.Min(_max, value));
                if (_value == clamped) return;
                _value = clamped;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public ModernSlider()
        {
            DoubleBuffered = true;
            Size = new Size(220, 26);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) UpdateFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; }

        private void UpdateFromX(int x)
        {
            int pad = 8;
            int w = Math.Max(1, Width - pad * 2);
            double ratio = Math.Max(0.0, Math.Min(1.0, (x - pad) / (double)w));
            Value = _min + (int)Math.Round(ratio * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? Theme.Card);

            int pad = 8;
            int trackY = Height / 2 - 2;
            int trackW = Math.Max(1, Width - pad * 2);
            double ratio = _max == _min ? 0.0 : (_value - _min) / (double)(_max - _min);
            int fillW = (int)Math.Round(ratio * trackW);

            using (var bg = new SolidBrush(Color.FromArgb(48, 55, 74)))
            using (var fg = new SolidBrush(Theme.Accent))
            using (var thumb = new SolidBrush(Color.White))
            {
                e.Graphics.FillRectangle(bg, pad, trackY, trackW, 4);
                e.Graphics.FillRectangle(fg, pad, trackY, fillW, 4);
                e.Graphics.FillEllipse(thumb, pad + fillW - 7, Height / 2 - 7, 14, 14);
            }
        }
    }
}
