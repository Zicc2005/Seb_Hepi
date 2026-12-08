using System;
using System.Drawing;
using System.Windows.Forms;
using SebFull.Core;

namespace SebFull.Capture
{
    public sealed class OverlayForm : Form
    {
        public event Action<Rectangle> OnSnipComplete;

        private Point _startPoint;
        private Point _currentPoint;
        private bool _isDrawing;
        private bool _interactiveMode;
        private bool _excludeFromCapture = true;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            TransparencyKey = Color.Black;
            Opacity = 1.0;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
        }

        protected override bool ShowWithoutActivation => !_interactiveMode;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= StealthWin32.WS_EX_TOOLWINDOW | StealthWin32.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            StealthWin32.ApplyDisplayAffinity(Handle, _excludeFromCapture);
        }

        public void SetExcludeFromCapture(bool enabled)
        {
            _excludeFromCapture = enabled;
            if (IsHandleCreated) StealthWin32.ApplyDisplayAffinity(Handle, enabled);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == StealthWin32.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)StealthWin32.MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        public void BeginSnip(Point screenPt)
        {
            if (InvokeRequired) { Invoke(new Action<Point>(BeginSnip), screenPt); return; }
            _interactiveMode = false;
            TransparencyKey = Color.Black;
            BackColor = Color.Black;
            Opacity = 1.0;
            Bounds = SystemInformation.VirtualScreen;
            _startPoint = screenPt;
            _currentPoint = screenPt;
            _isDrawing = true;
            Show();
            StealthWin32.SetWindowPos(
                Handle, StealthWin32.HWND_TOPMOST, 0, 0, 0, 0,
                StealthWin32.SWP_NOMOVE | StealthWin32.SWP_NOSIZE | StealthWin32.SWP_NOACTIVATE);
            Invalidate();
        }

        public void StartInteractiveSnip()
        {
            if (InvokeRequired) { Invoke(new Action(StartInteractiveSnip)); return; }
            _interactiveMode = true;
            _isDrawing = false;
            TransparencyKey = Color.Empty;
            BackColor = Color.FromArgb(10, 12, 18);
            Opacity = 0.25;
            Bounds = SystemInformation.VirtualScreen;
            Show();
            StealthWin32.SetWindowPos(
                Handle, StealthWin32.HWND_TOPMOST, 0, 0, 0, 0,
                StealthWin32.SWP_NOMOVE | StealthWin32.SWP_NOSIZE);
            Activate();
            Focus();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_interactiveMode && e.Button == MouseButtons.Left)
            {
                _startPoint = PointToScreen(e.Location);
                _currentPoint = _startPoint;
                _isDrawing = true;
                Invalidate();
            }
            else if (_interactiveMode && e.Button == MouseButtons.Right)
            {
                HideOverlay();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_interactiveMode && _isDrawing)
            {
                _currentPoint = PointToScreen(e.Location);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_interactiveMode && _isDrawing && e.Button == MouseButtons.Left)
            {
                EndSnip(PointToScreen(e.Location));
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_interactiveMode && keyData == Keys.Escape)
            {
                HideOverlay();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void UpdateSnip(Point screenPt)
        {
            if (InvokeRequired) { Invoke(new Action<Point>(UpdateSnip), screenPt); return; }
            if (!_isDrawing) return;
            _currentPoint = screenPt;
            Invalidate();
        }

        public void EndSnip(Point screenPt)
        {
            if (InvokeRequired) { Invoke(new Action<Point>(EndSnip), screenPt); return; }
            if (!_isDrawing) return;
            _isDrawing = false;
            _interactiveMode = false;
            _currentPoint = screenPt;
            Hide();
            TransparencyKey = Color.Black;
            BackColor = Color.Black;
            Opacity = 1.0;
            OnSnipComplete?.Invoke(GetNormalizedRect(_startPoint, _currentPoint));
        }

        public void HideOverlay()
        {
            if (InvokeRequired) { Invoke(new Action(HideOverlay)); return; }
            _isDrawing = false;
            _interactiveMode = false;
            Hide();
            TransparencyKey = Color.Black;
            BackColor = Color.Black;
            Opacity = 1.0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!_isDrawing) return;

            Rectangle screenRect = GetNormalizedRect(_startPoint, _currentPoint);
            Rectangle localRect = RectangleToClient(screenRect);
            if (localRect.Width > 2 && localRect.Height > 2)
            {
                using (var pen = new Pen(Color.FromArgb(99, 102, 241), 3f))
                {
                    e.Graphics.DrawRectangle(pen, localRect);
                }
            }
        }

        private static Rectangle GetNormalizedRect(Point p1, Point p2)
        {
            int x = Math.Min(p1.X, p2.X);
            int y = Math.Min(p1.Y, p2.Y);
            int w = Math.Abs(p1.X - p2.X);
            int h = Math.Abs(p1.Y - p2.Y);
            return new Rectangle(x, y, w, h);
        }
    }
}
