using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SebFull.Core;
using SebFull.Models;

namespace SebFull.UI
{
    public sealed class GhostHudForm : Form
    {
        private readonly Label _lblAnswer;
        private readonly Timer _fadeTimer;
        private int _stayTicks;
        private double _targetOpacity = 0.92;
        private int _durationMs = 3200;
        private int _maxWidth = 500;
        private bool _clickThrough = true;
        private bool _excludeFromCapture = true;
        private bool _repositionMode;

        public event Action<Point> OnPositionCommitted;

        public GhostHudForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(18, 20, 28);
            Opacity = 0.0;
            DoubleBuffered = true;

            _lblAnswer = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _lblAnswer.MouseDown += Drag_MouseDown;
            _lblAnswer.MouseMove += (s, e) => UpdateDragMove();
            _lblAnswer.MouseUp += (s, e) => _dragging = false;
            _lblAnswer.DoubleClick += (s, e) => ExitRepositionMode();
            Controls.Add(_lblAnswer);

            MouseDown += Drag_MouseDown;
            DoubleClick += (s, e) => ExitRepositionMode();

            _fadeTimer = new Timer { Interval = 50 };
            _fadeTimer.Tick += FadeTimer_Tick;
        }

        protected override bool ShowWithoutActivation => !_repositionMode;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= StealthWin32.WS_EX_TOOLWINDOW | StealthWin32.WS_EX_NOACTIVATE;
                if (_clickThrough && !_repositionMode)
                    cp.ExStyle |= StealthWin32.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            StealthWin32.ApplyDisplayAffinity(Handle, _excludeFromCapture);
        }

        protected override void WndProc(ref Message m)
        {
            if (!_repositionMode && m.Msg == StealthWin32.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)StealthWin32.MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        public void ApplySettings(AppSettings s)
        {
            _targetOpacity = Math.Max(0.25, Math.Min(1.0, s.HudOpacity));
            _durationMs = Math.Max(800, s.HudDurationMs);
            _maxWidth = Math.Max(220, s.HudMaxWidth);
            _lblAnswer.Font = new Font("Segoe UI", Math.Max(9f, s.HudFontSize), FontStyle.Bold);
            SetClickThrough(s.ClickThroughHud);
            _excludeFromCapture = s.EnableExcludeFromCapture;
            if (IsHandleCreated) StealthWin32.ApplyDisplayAffinity(Handle, _excludeFromCapture);
        }

        public void SetClickThrough(bool enabled)
        {
            _clickThrough = enabled;
            if (!IsHandleCreated) return;
            int ex = StealthWin32.GetWindowLong(Handle, StealthWin32.GWL_EXSTYLE);
            bool activeTransparent = enabled && !_repositionMode;
            ex = activeTransparent ? (ex | StealthWin32.WS_EX_TRANSPARENT) : (ex & ~StealthWin32.WS_EX_TRANSPARENT);
            StealthWin32.SetWindowLong(Handle, StealthWin32.GWL_EXSTYLE, ex);
        }

        public void ShowAnswer(string answer, AppSettings settings)
        {
            if (InvokeRequired) { Invoke(new Action<string, AppSettings>(ShowAnswer), answer, settings); return; }

            _repositionMode = false;
            ApplySettings(settings);
            _fadeTimer.Stop();

            _lblAnswer.MaximumSize = new Size(_maxWidth - 28, 0);
            _lblAnswer.Text = "ĐÁP ÁN: " + (answer ?? string.Empty).Trim();

            Size textSize = _lblAnswer.PreferredSize;
            Size = new Size(Math.Max(180, textSize.Width + 28), Math.Max(40, textSize.Height + 18));
            _lblAnswer.Location = new Point(14, 9);

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = settings.UseCustomHudPosition
                ? new Point(settings.HudX, settings.HudY)
                : new Point(area.Right - Width - 18, area.Bottom - Height - 18);

            Opacity = _targetOpacity;
            _stayTicks = _durationMs / _fadeTimer.Interval;
            Show();
            StealthWin32.SetWindowPos(
                Handle, StealthWin32.HWND_TOPMOST, 0, 0, 0, 0,
                StealthWin32.SWP_NOMOVE | StealthWin32.SWP_NOSIZE | StealthWin32.SWP_NOACTIVATE);
            _fadeTimer.Start();
            Invalidate();
        }

        public void EnterRepositionMode(AppSettings settings)
        {
            if (InvokeRequired) { Invoke(new Action<AppSettings>(EnterRepositionMode), settings); return; }
            _fadeTimer.Stop();
            _repositionMode = true;
            SetClickThrough(false);

            _lblAnswer.MaximumSize = new Size(340, 0);
            _lblAnswer.Text = "Kéo để đặt vị trí HUD  •  Nhấp đúp hoặc Enter để lưu";
            Size textSize = _lblAnswer.PreferredSize;
            Size = new Size(textSize.Width + 28, textSize.Height + 18);
            _lblAnswer.Location = new Point(14, 9);

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = settings.UseCustomHudPosition
                ? new Point(settings.HudX, settings.HudY)
                : new Point(area.Right - Width - 18, area.Bottom - Height - 18);

            Opacity = 0.95;
            Show();
            BringToFront();
            Invalidate();
        }

        private void ExitRepositionMode()
        {
            if (!_repositionMode) return;
            _repositionMode = false;
            OnPositionCommitted?.Invoke(Location);
            SetClickThrough(_clickThrough);
            Hide();
        }

        private bool _dragging;
        private Point _dragStartMouse;
        private Point _dragStartForm;

        private void Drag_MouseDown(object sender, MouseEventArgs e)
        {
            if (_repositionMode && e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStartMouse = Control.MousePosition;
                _dragStartForm = Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateDragMove();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        private void UpdateDragMove()
        {
            if (!_dragging || !_repositionMode) return;
            Point cur = Control.MousePosition;
            Location = new Point(
                _dragStartForm.X + (cur.X - _dragStartMouse.X),
                _dragStartForm.Y + (cur.Y - _dragStartMouse.Y));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_repositionMode)
            {
                if (keyData == Keys.Enter || keyData == Keys.Return)
                {
                    ExitRepositionMode();
                    return true;
                }
                if (keyData == Keys.Escape)
                {
                    _repositionMode = false;
                    SetClickThrough(_clickThrough);
                    Hide();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void HideHud()
        {
            if (InvokeRequired) { Invoke(new Action(HideHud)); return; }
            _fadeTimer.Stop();
            _repositionMode = false;
            Opacity = 0.0;
            Hide();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color borderColor = _repositionMode ? Theme.Accent : Color.FromArgb(56, 65, 90);
            using (GraphicsPath path = Theme.RoundedRect(rect, 10))
            using (var bg = new SolidBrush(BackColor))
            using (var pen = new Pen(borderColor, _repositionMode ? 2f : 1f))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        private void FadeTimer_Tick(object sender, EventArgs e)
        {
            if (_stayTicks > 0) { _stayTicks--; return; }
            double next = Opacity - 0.08;
            if (next <= 0.05)
            {
                _fadeTimer.Stop();
                Opacity = 0.0;
                Hide();
                return;
            }
            Opacity = next;
        }
    }
}
