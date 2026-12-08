using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows.Forms;

namespace SebFull.Core
{
    /// <summary>
    /// Tự động phát hiện tiến trình Safe Exam Browser và chạy chuỗi bypass (tương tự Hepi).
    /// </summary>
    public sealed class SebAutoWatcher : IDisposable
    {
        private readonly Timer _timer;
        private readonly HashSet<int> _handledPids = new HashSet<int>();
        private bool _enabled;
        private bool _switchToDefault;
        private bool _warnedNotAdmin;

        public event Action<string> OnStatusLog;

        public SebAutoWatcher(int intervalMs = 2000)
        {
            _timer = new Timer { Interval = Math.Max(800, intervalMs) };
            _timer.Tick += (s, e) => Poll();
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static List<Process> FindSebProcesses()
        {
            var list = new List<Process>();
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.ProcessName.IndexOf("SafeExamBrowser", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.ProcessName.Equals("seb", StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(p);
                    }
                }
                catch { }
            }
            return list;
        }

        public void Configure(bool enabled, bool switchToDefault)
        {
            _enabled = enabled;
            _switchToDefault = switchToDefault;
            if (_enabled)
            {
                _warnedNotAdmin = false;
                _timer.Start();
                Poll();
            }
            else
            {
                _timer.Stop();
            }
        }

        public int RunAutoBypassNow(bool switchToDefault)
        {
            if (!IsAdministrator())
            {
                OnStatusLog?.Invoke("[AutoBypass] Cần quyền Administrator để hook/strip SEB.");
                return 0;
            }

            List<Process> procs = FindSebProcesses();
            if (procs.Count == 0)
            {
                OnStatusLog?.Invoke("[AutoBypass] Không thấy tiến trình SafeExamBrowser đang chạy.");
                return 0;
            }

            int count = 0;
            foreach (Process p in procs)
            {
                ExecuteBypassOnProcess(p, switchToDefault);
                _handledPids.Add(p.Id);
                count++;
            }
            return count;
        }

        private void Poll()
        {
            if (!_enabled) return;

            if (!IsAdministrator())
            {
                if (!_warnedNotAdmin)
                {
                    _warnedNotAdmin = true;
                    OnStatusLog?.Invoke("[AutoBypass] Đang bật theo dõi tự động nhưng app chưa có quyền Admin.");
                }
                return;
            }

            List<Process> procs = FindSebProcesses();
            var activeIds = new HashSet<int>();
            foreach (Process p in procs)
            {
                activeIds.Add(p.Id);
                if (!_handledPids.Contains(p.Id))
                {
                    _handledPids.Add(p.Id);
                    ExecuteBypassOnProcess(p, _switchToDefault);
                }
            }
            _handledPids.RemoveWhere(id => !activeIds.Contains(id));
        }

        private void ExecuteBypassOnProcess(Process p, bool switchToDefault)
        {
            var sw = new StringWriter();
            TextWriter oldOut = Console.Out;
            try
            {
                Console.SetOut(sw);
                KioskBypass.AttachToInputDesktopOnCleanThread();
                bool hooked = KioskBypass.InstallSwitchDesktopHook(p.Id);
                int stripped = WdaBypass.InjectWdaStripper(p.Id);
                bool wdaHook = WdaBypass.InstallWdaHook(p.Id);
                if (switchToDefault)
                    KioskBypass.ForceSwitchToDefaultDesktop();

                Console.WriteLine($"[AutoBypass] {p.ProcessName} (PID={p.Id}): SwitchHook={hooked}, WdaStripped={stripped}, WdaHook={wdaHook}");
            }
            catch (Exception ex)
            {
                sw.WriteLine($"[AutoBypass] Lỗi PID={p.Id}: {ex.Message}");
            }
            finally
            {
                Console.SetOut(oldOut);
            }

            string log = sw.ToString().Trim();
            if (!string.IsNullOrEmpty(log))
                OnStatusLog?.Invoke(log);
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }
    }
}
