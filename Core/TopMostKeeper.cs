using System;
using System.Windows.Forms;

namespace SebFull.Core
{
    public sealed class TopMostKeeper : IDisposable
    {
        private readonly Form _target;
        private readonly Timer _timer;

        public TopMostKeeper(Form target, int intervalMs = 500)
        {
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _timer = new Timer { Interval = Math.Max(150, intervalMs) };
            _timer.Tick += (s, e) => Enforce();
        }

        public void Start() => _timer.Start();
        public void Stop() => _timer.Stop();

        public void Enforce()
        {
            if (_target.IsDisposed || !_target.IsHandleCreated || !_target.Visible)
                return;

            StealthWin32.SetWindowPos(
                _target.Handle,
                StealthWin32.HWND_TOPMOST,
                0, 0, 0, 0,
                StealthWin32.SWP_NOMOVE | StealthWin32.SWP_NOSIZE |
                StealthWin32.SWP_NOACTIVATE | StealthWin32.SWP_SHOWWINDOW);
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }
    }
}
