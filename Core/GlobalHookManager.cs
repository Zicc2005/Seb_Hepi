using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SebFull.Core
{
    public sealed class GlobalHookManager : IDisposable
    {
        public event Action<Point> OnSnipTriggerStart;
        public event Action<Point> OnSnipMouseMove;
        public event Action<Point> OnSnipMouseUp;
        public event Action OnCancelPressed;
        public event Action OnShiftOToggled;
        public event Action OnPanicTriggered;
        public event Action<Point> OnGrabTextRequested;

        public Keys ToggleGeminiKey { get; set; } = Keys.O;
        public bool ToggleGeminiShift { get; set; } = true;
        public bool ToggleGeminiCtrl { get; set; } = false;
        public bool ToggleGeminiAlt { get; set; } = false;

        public Keys PanicKey { get; set; } = Keys.H;
        public bool PanicShift { get; set; } = true;
        public bool PanicCtrl { get; set; } = true;
        public bool PanicAlt { get; set; } = false;

        public Keys GrabTextKey { get; set; } = Keys.Q;
        public bool GrabTextShift { get; set; } = false;
        public bool GrabTextCtrl { get; set; } = false;
        public bool GrabTextAlt { get; set; } = true;

        private StealthWin32.LowLevelProc _mouseProc;
        private StealthWin32.LowLevelProc _keyProc;
        private IntPtr _mouseHookId = IntPtr.Zero;
        private IntPtr _keyHookId = IntPtr.Zero;
        private bool _isSnipping;
        private bool _swallowNextRightUp;

        public void ApplyHotkeyStrings(string toggleStr, string panicStr, string grabStr)
        {
            ParseHotkey(toggleStr, Keys.O, true, false, false, out var tk, out var ts, out var tc, out var ta);
            ToggleGeminiKey = tk; ToggleGeminiShift = ts; ToggleGeminiCtrl = tc; ToggleGeminiAlt = ta;

            ParseHotkey(panicStr, Keys.H, true, true, false, out var pk, out var ps, out var pc, out var pa);
            PanicKey = pk; PanicShift = ps; PanicCtrl = pc; PanicAlt = pa;

            ParseHotkey(grabStr, Keys.Q, false, false, true, out var gk, out var gs, out var gc, out var ga);
            GrabTextKey = gk; GrabTextShift = gs; GrabTextCtrl = gc; GrabTextAlt = ga;
        }

        private static void ParseHotkey(
            string text, Keys defKey, bool defShift, bool defCtrl, bool defAlt,
            out Keys key, out bool shift, out bool ctrl, out bool alt)
        {
            key = defKey;
            shift = defShift;
            ctrl = defCtrl;
            alt = defAlt;
            if (string.IsNullOrWhiteSpace(text)) return;

            shift = false; ctrl = false; alt = false;
            string[] parts = text.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (p.Equals("Shift", StringComparison.OrdinalIgnoreCase)) shift = true;
                else if (p.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || p.Equals("Control", StringComparison.OrdinalIgnoreCase)) ctrl = true;
                else if (p.Equals("Alt", StringComparison.OrdinalIgnoreCase)) alt = true;
                else if (Enum.TryParse<Keys>(p, true, out Keys parsed)) key = parsed;
            }
        }

        public void Start()
        {
            _mouseProc = MouseHookCallback;
            _keyProc = KeyHookCallback;

            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr hModule = StealthWin32.GetModuleHandle(curModule.ModuleName);
                _mouseHookId = StealthWin32.SetWindowsHookEx(StealthWin32.WH_MOUSE_LL, _mouseProc, hModule, 0);
                _keyHookId = StealthWin32.SetWindowsHookEx(StealthWin32.WH_KEYBOARD_LL, _keyProc, hModule, 0);
            }
        }

        public void Stop()
        {
            _isSnipping = false;
            _swallowNextRightUp = false;

            if (_mouseHookId != IntPtr.Zero)
            {
                StealthWin32.UnhookWindowsHookEx(_mouseHookId);
                _mouseHookId = IntPtr.Zero;
            }
            if (_keyHookId != IntPtr.Zero)
            {
                StealthWin32.UnhookWindowsHookEx(_keyHookId);
                _keyHookId = IntPtr.Zero;
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var hookStruct = Marshal.PtrToStructure<StealthWin32.MSLLHOOKSTRUCT>(lParam);
                Point pt = new Point(hookStruct.pt.x, hookStruct.pt.y);
                int msg = wParam.ToInt32();

                bool rightDown = (StealthWin32.GetAsyncKeyState(StealthWin32.VK_RBUTTON) & 0x8000) != 0;

                if (msg == StealthWin32.WM_LBUTTONDOWN && rightDown)
                {
                    _isSnipping = true;
                    _swallowNextRightUp = true;
                    OnSnipTriggerStart?.Invoke(pt);
                    return (IntPtr)1;
                }

                if (msg == StealthWin32.WM_LBUTTONUP && _isSnipping)
                {
                    _isSnipping = false;
                    OnSnipMouseUp?.Invoke(pt);
                    return (IntPtr)1;
                }

                if (msg == StealthWin32.WM_RBUTTONUP)
                {
                    if (_isSnipping)
                    {
                        _isSnipping = false;
                        _swallowNextRightUp = false;
                        OnSnipMouseUp?.Invoke(pt);
                        return (IntPtr)1;
                    }
                    if (_swallowNextRightUp)
                    {
                        _swallowNextRightUp = false;
                        return (IntPtr)1;
                    }
                }

                if (msg == StealthWin32.WM_MOUSEMOVE && _isSnipping)
                {
                    bool leftDown = (StealthWin32.GetAsyncKeyState(StealthWin32.VK_LBUTTON) & 0x8000) != 0;
                    if (!leftDown)
                    {
                        _isSnipping = false;
                        OnCancelPressed?.Invoke();
                    }
                    else
                    {
                        OnSnipMouseMove?.Invoke(pt);
                    }
                }
            }

            return StealthWin32.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
        }

        private IntPtr KeyHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == StealthWin32.WM_KEYDOWN || msg == StealthWin32.WM_SYSKEYDOWN)
                {
                    int vkCode = Marshal.ReadInt32(lParam);
                    bool shift = (StealthWin32.GetAsyncKeyState(StealthWin32.VK_SHIFT) & 0x8000) != 0;
                    bool ctrl = (StealthWin32.GetAsyncKeyState(StealthWin32.VK_CONTROL) & 0x8000) != 0;
                    bool alt = (StealthWin32.GetAsyncKeyState(StealthWin32.VK_MENU) & 0x8000) != 0;

                    if (_isSnipping && vkCode == StealthWin32.VK_ESCAPE)
                    {
                        _isSnipping = false;
                        OnCancelPressed?.Invoke();
                        return (IntPtr)1;
                    }

                    if (vkCode == (int)PanicKey && shift == PanicShift && ctrl == PanicCtrl && alt == PanicAlt)
                    {
                        OnPanicTriggered?.Invoke();
                        return (IntPtr)1;
                    }

                    if (vkCode == (int)ToggleGeminiKey && shift == ToggleGeminiShift && ctrl == ToggleGeminiCtrl && alt == ToggleGeminiAlt)
                    {
                        OnShiftOToggled?.Invoke();
                        return (IntPtr)1;
                    }

                    if (vkCode == (int)GrabTextKey && shift == GrabTextShift && ctrl == GrabTextCtrl && alt == GrabTextAlt)
                    {
                        StealthWin32.GetCursorPos(out var pt);
                        OnGrabTextRequested?.Invoke(new Point(pt.x, pt.y));
                        return (IntPtr)1;
                    }
                }
            }

            return StealthWin32.CallNextHookEx(_keyHookId, nCode, wParam, lParam);
        }

        public void Dispose() => Stop();
    }
}
