using System;
using System.Threading;

namespace SebFull.Core
{
    /// <summary>
    /// Đảm bảo chỉ có 1 tiến trình SebFull chạy cùng lúc và đánh thức cửa sổ Settings
    /// nếu người dùng mở trùng lần thứ hai.
    /// </summary>
    public sealed class SingleInstanceGuard : IDisposable
    {
        private const string MutexName = @"Local\SebFull_SingleInstance_Mutex_v1";
        private const string WakeEventName = @"Local\SebFull_WakeSettings_Event_v1";

        private readonly Mutex _mutex;
        private readonly EventWaitHandle _wakeEvent;
        private readonly bool _isOwner;
        private RegisteredWaitHandle _waitHandle;

        public bool IsPrimaryInstance => _isOwner;

        public SingleInstanceGuard()
        {
            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            _isOwner = createdNew;
            _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
        }

        public void SignalPrimaryAndExit()
        {
            try { _wakeEvent.Set(); }
            catch { }
        }

        public void StartListeningForWake(Action onWakeRequested)
        {
            if (!_isOwner || onWakeRequested == null) return;
            _waitHandle = ThreadPool.RegisterWaitForSingleObject(
                _wakeEvent,
                (state, timedOut) =>
                {
                    if (!timedOut) onWakeRequested();
                },
                null,
                Timeout.Infinite,
                false);
        }

        public void Dispose()
        {
            if (_waitHandle != null)
            {
                _waitHandle.Unregister(null);
                _waitHandle = null;
            }
            _wakeEvent.Dispose();
            if (_isOwner)
            {
                try { _mutex.ReleaseMutex(); }
                catch { }
            }
            _mutex.Dispose();
        }
    }
}
