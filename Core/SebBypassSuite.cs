// ============================================================================
// TÊN FILE: SebBypassSuite.cs
// NAMESPACE: SebModules
// MÔ TẢ: Thư viện tích hợp can thiệp SEB - build dạng library
// BIÊN DỊCH: csc /target:library /unsafe /platform:x64
//            /r:Microsoft.CSharp.dll /r:System.Management.dll
//            /out:d:\seb\seb_modules\SebBypassSuite.dll SebBypassSuite.cs
// YÊU CẦU: .NET Framework 4.8+, quyền Administrator
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace SebFull.Core
{
    // ========================================================================
    // MODULE 1: KIOSK BYPASS & SWITCH_DESKTOP_HOOK
    // ========================================================================
    public static class KioskBypass
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool EnumDesktopsW(IntPtr hwinsta, EnumDesktopProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetThreadDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SwitchDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr OpenDesktopW(string lpszDesktop, uint dwFlags, bool fInherit, uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetThreadDesktop(uint dwThreadId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        private delegate bool EnumDesktopProc(string lpszDesktop, IntPtr lParam);

        private const uint DESKTOP_READOBJECTS = 0x0001;
        private const uint DESKTOP_WRITEOBJECTS = 0x0080;
        private const uint DESKTOP_SWITCHDESKTOP = 0x0100;
        private const uint DESKTOP_ALL_ACCESS = 0x000F01FF;

        private static readonly List<string> KnownDesktops = new List<string>();
        private static IntPtr _originalDesktop = IntPtr.Zero;
        private static Thread _workerThread = null;
        private static volatile bool _workerRunning = false;

        // Liệt kê toàn bộ Desktop trong window station hiện tại
        public static List<string> EnumerateDesktops()
        {
            KnownDesktops.Clear();
            EnumDesktopsW(IntPtr.Zero, (name, lparam) =>
            {
                if (!string.IsNullOrEmpty(name))
                    KnownDesktops.Add(name);
                return true;
            }, IntPtr.Zero);
            return new List<string>(KnownDesktops);
        }

        // Gắn luồng worker SẠCH vào Desktop đang hiển thị
        // Thread phải chưa từng tạo cửa sổ/hook trước khi gọi SetThreadDesktop
        public static bool AttachToInputDesktopOnCleanThread()
        {
            if (_workerRunning) return true;
            _workerThread = new Thread(() =>
            {
                try
                {
                    IntPtr hInput = OpenInputDesktop(0, false, DESKTOP_ALL_ACCESS);
                    if (hInput == IntPtr.Zero)
                    {
                        Console.WriteLine("[KioskBypass] OpenInputDesktop that bai. Err=" + Marshal.GetLastWin32Error());
                        return;
                    }
                    _originalDesktop = GetThreadDesktop(GetCurrentThreadId());
                    if (!SetThreadDesktop(hInput))
                    {
                        Console.WriteLine("[KioskBypass] SetThreadDesktop that bai. Err=" + Marshal.GetLastWin32Error());
                        CloseDesktop(hInput);
                        return;
                    }
                    Console.WriteLine("[KioskBypass] Da gan worker thread vao Input Desktop.");
                    _workerRunning = true;
                    while (_workerRunning)
                        Thread.Sleep(500);
                    // Khôi phục khi dừng
                    if (_originalDesktop != IntPtr.Zero)
                        SetThreadDesktop(_originalDesktop);
                    CloseDesktop(hInput);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[KioskBypass] Worker exception: " + ex.Message);
                }
            });
            _workerThread.SetApartmentState(ApartmentState.STA);
            _workerThread.IsBackground = true;
            _workerThread.Start();
            Thread.Sleep(200);
            return _workerRunning;
        }

        public static void StopWorker()
        {
            _workerRunning = false;
            if (_workerThread != null && _workerThread.IsAlive)
                _workerThread.Join(2000);
        }

        // Chuyển màn hình về Desktop Default (thoát khỏi Desktop thi)
        public static bool ForceSwitchToDefaultDesktop()
        {
            IntPtr hDefault = OpenDesktopW("Default", 0, false, DESKTOP_SWITCHDESKTOP | DESKTOP_READOBJECTS);
            if (hDefault == IntPtr.Zero)
            {
                Console.WriteLine("[KioskBypass] Khong mo duoc Default desktop. Err=" + Marshal.GetLastWin32Error());
                return false;
            }
            bool ok = SwitchDesktop(hDefault);
            Console.WriteLine("[KioskBypass] SwitchDesktop(Default) = " + ok);
            CloseDesktop(hDefault);
            return ok;
        }

        // Hook SwitchDesktop: patch IAT của module .exe đích
        public static bool InstallSwitchDesktopHook(int targetPid)
        {
            try
            {
                IntPtr hProcess = NativeMethods.OpenProcess(
                    NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_VM_READ |
                    NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_QUERY_INFORMATION,
                    false, targetPid);
                if (hProcess == IntPtr.Zero)
                {
                    Console.WriteLine("[KioskBypass] OpenProcess PID=" + targetPid + " that bai.");
                    return false;
                }
                string exeName = NativeMethods.GetProcessImageName(hProcess);
                IntPtr localUser32 = NativeMethods.GetModuleHandleW("user32.dll");
                IntPtr localFn = NativeMethods.GetProcAddress(localUser32, "SwitchDesktop");
                if (localFn == IntPtr.Zero)
                {
                    NativeMethods.CloseHandle(hProcess);
                    return false;
                }
                bool patched = NativeMethods.PatchIATInExe(hProcess, exeName, "SwitchDesktop", localFn);
                Console.WriteLine("[KioskBypass] Patch IAT SwitchDesktop = " + patched + " PID=" + targetPid);
                NativeMethods.CloseHandle(hProcess);
                return patched;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[KioskBypass] Hook exception: " + ex.Message);
                return false;
            }
        }

        public static bool RestoreSwitchDesktopHook(int targetPid)
        {
            try
            {
                IntPtr hProcess = NativeMethods.OpenProcess(
                    NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_VM_READ |
                    NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_QUERY_INFORMATION,
                    false, targetPid);
                if (hProcess == IntPtr.Zero)
                {
                    Console.WriteLine("[KioskBypass] Failed to restore SwitchDesktop in PID=" + targetPid);
                    return false;
                }
                string exeName = NativeMethods.GetProcessImageName(hProcess);
                IntPtr localUser32 = NativeMethods.GetModuleHandleW("user32.dll");
                IntPtr localFn = NativeMethods.GetProcAddress(localUser32, "SwitchDesktop");
                bool restored = NativeMethods.PatchIATInExe(hProcess, exeName, "SwitchDesktop", localFn);
                Console.WriteLine("[KioskBypass] Restore SwitchDesktop = " + restored + " PID=" + targetPid);
                NativeMethods.CloseHandle(hProcess);
                return restored;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[KioskBypass] Restore exception: " + ex.Message);
                return false;
            }
        }
    }

    // ========================================================================
    // MODULE 2: WDA BYPASS (SetWindowDisplayAffinity)
    // ========================================================================
    public static class WdaBypass
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint pdwAffinity);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        private const uint WDA_NONE = 0x00000000;
        private const uint WDA_MONITOR = 0x00000001;
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        // Liệt kê cửa sổ đang được bảo vệ của PID
        public static List<IntPtr> FindProtectedWindows(int pid)
        {
            var list = new List<IntPtr>();
            EnumWindows((hWnd, lParam) =>
            {
                uint winPid;
                GetWindowThreadProcessId(hWnd, out winPid);
                if (winPid == (uint)pid)
                {
                    uint aff;
                    if (GetWindowDisplayAffinity(hWnd, out aff) && aff != WDA_NONE)
                        list.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);
            return list;
        }

        // Inject shellcode vào tiến trình đích để gọi SetWindowDisplayAffinity(hWnd, WDA_NONE)
        // Vì Windows yêu cầu caller phải là chủ sở hữu hWnd
        public static int InjectWdaStripper(int targetPid)
        {
            List<IntPtr> protectedWins = FindProtectedWindows(targetPid);
            if (protectedWins.Count == 0)
            {
                Console.WriteLine("[WdaBypass] Khong co cua so nao bi bao ve trong PID=" + targetPid);
                return 0;
            }

            IntPtr hProcess = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_VM_READ |
                NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_CREATE_THREAD |
                NativeMethods.PROCESS_QUERY_INFORMATION, false, targetPid);
            if (hProcess == IntPtr.Zero)
            {
                Console.WriteLine("[WdaBypass] OpenProcess that bai. Err=" + Marshal.GetLastWin32Error());
                return 0;
            }

            IntPtr fnAddr = NativeMethods.GetRemoteProcAddress(hProcess, "user32.dll", "SetWindowDisplayAffinity");
            if (fnAddr == IntPtr.Zero)
            {
                Console.WriteLine("[WdaBypass] Khong tim thay SetWindowDisplayAffinity trong PID=" + targetPid);
                NativeMethods.CloseHandle(hProcess);
                return 0;
            }

            int success = 0;
            foreach (IntPtr hWnd in protectedWins)
            {
                // x64 shellcode (Win64 ABI: 32B shadow space + 8B alignment):
                // 48 83 EC 28           sub rsp, 0x28
                // 48 B9 <hWnd>          mov rcx, hWnd
                // 31 D2                 xor edx, edx        ; WDA_NONE
                // 48 B8 <fnAddr>        mov rax, fnAddr
                // FF D0                 call rax
                // 48 83 C4 28           add rsp, 0x28
                // C3                    ret
                byte[] sc = new byte[4 + 10 + 2 + 10 + 2 + 4 + 1];
                int o = 0;
                sc[o++] = 0x48; sc[o++] = 0x83; sc[o++] = 0xEC; sc[o++] = 0x28;
                sc[o++] = 0x48; sc[o++] = 0xB9;
                Buffer.BlockCopy(BitConverter.GetBytes(hWnd.ToInt64()), 0, sc, o, 8); o += 8;
                sc[o++] = 0x31; sc[o++] = 0xD2;
                sc[o++] = 0x48; sc[o++] = 0xB8;
                Buffer.BlockCopy(BitConverter.GetBytes(fnAddr.ToInt64()), 0, sc, o, 8); o += 8;
                sc[o++] = 0xFF; sc[o++] = 0xD0;
                sc[o++] = 0x48; sc[o++] = 0x83; sc[o++] = 0xC4; sc[o++] = 0x28;
                sc[o++] = 0xC3;
                Array.Resize(ref sc, o);

                bool ok = NativeMethods.RunRemoteThread(hProcess, sc, out int exitCode);
                if (ok && exitCode == 1)
                {
                    success++;
                    Console.WriteLine("[WdaBypass] Strip hWnd=0x" + hWnd.ToString("X") + " PID=" + targetPid + " OK");
                }
                else
                {
                    Console.WriteLine("[WdaBypass] Strip hWnd=0x" + hWnd.ToString("X") + " that bai (exit=" + exitCode + ")");
                }
            }
            NativeMethods.CloseHandle(hProcess);
            Console.WriteLine("[WdaBypass] Tong cua so da go: " + success);
            return success;
        }

        // Hook SetWindowDisplayAffinity trong tiến trình đích (patch IAT)
        public static bool InstallWdaHook(int targetPid)
        {
            try
            {
                IntPtr hProcess = NativeMethods.OpenProcess(
                    NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_VM_READ |
                    NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_QUERY_INFORMATION,
                    false, targetPid);
                if (hProcess == IntPtr.Zero) return false;

                string exeName = NativeMethods.GetProcessImageName(hProcess);
                IntPtr localUser32 = NativeMethods.GetModuleHandleW("user32.dll");
                IntPtr localFn = NativeMethods.GetProcAddress(localUser32, "SetWindowDisplayAffinity");
                if (localFn == IntPtr.Zero) { NativeMethods.CloseHandle(hProcess); return false; }

                bool patched = NativeMethods.PatchIATInExe(hProcess, exeName, "SetWindowDisplayAffinity", localFn);
                Console.WriteLine("[WdaBypass] Hook SetWindowDisplayAffinity PID=" + targetPid + " = " + patched);
                NativeMethods.CloseHandle(hProcess);
                return patched;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[WdaBypass] Hook exception: " + ex.Message);
                return false;
            }
        }

        // Đọc text trực tiếp qua UI Automation (đường vòng ngoài DWM)
        public static string ReadWindowTextViaUIA(IntPtr hWnd)
        {
            try
            {
                Type uiaType = Type.GetTypeFromProgID("UIAutomationClient.CUIAutomation");
                if (uiaType == null)
                {
                    Console.WriteLine("[WdaBypass] UIAutomationClient khong kha dung.");
                    return string.Empty;
                }
                dynamic uia = Activator.CreateInstance(uiaType);
                dynamic element = uia.ElementFromHandle(hWnd);
                if (element == null) return string.Empty;
                dynamic nameProp = element.CurrentName;
                string result = nameProp != null ? nameProp.ToString() : string.Empty;
                Console.WriteLine("[WdaBypass] UIA text: " + result);
                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[WdaBypass] UIA exception: " + ex.Message);
                return string.Empty;
            }
        }
    }

    // ========================================================================
    // MODULE 3: PE_PATCHER & REGISTRY_DISGUISE
    // ========================================================================
    public static class PePatcher
    {
        private static readonly Dictionary<string, string> ReplacementFields =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "FileDescription", "Windows System Component" },
                { "ProductName",     "Microsoft Windows" },
                { "CompanyName",     "Microsoft Corporation" },
                { "InternalName",    "svchost" },
                { "OriginalFilename","svchost.exe" },
                { "LegalCopyright",  "Microsoft Corporation" },
                { "Comments",        "" }
            };

        // Sửa metadata tĩnh trong file PE, ghi đè đúng phần VALUE trong VS_VERSION_INFO
        public static bool PatchPeFile(string filePath, string outputPath = null)
        {
            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                string output = outputPath ?? filePath;

                foreach (var kv in ReplacementFields)
                {
                    byte[] keyBytes = Encoding.Unicode.GetBytes(kv.Key + "\0");
                    int keyIdx = FindBytes(data, keyBytes);
                    if (keyIdx < 0) continue;

                    // Value đứng sau key, căn chỉnh 4-byte
                    int valueStart = keyIdx + keyBytes.Length;
                    valueStart = (valueStart + 3) & ~3;
                    if (valueStart + 6 > data.Length) continue;

                    int wLength = BitConverter.ToUInt16(data, valueStart);
                    int wValueLength = BitConverter.ToUInt16(data, valueStart + 2);
                    int wType = BitConverter.ToUInt16(data, valueStart + 4);

                    int actualValueStart = valueStart + 6;
                    actualValueStart = (actualValueStart + 3) & ~3;

                    string newVal = kv.Value;
                    byte[] newBytes = Encoding.Unicode.GetBytes(newVal + "\0");
                    int maxLen = Math.Min(newBytes.Length, data.Length - actualValueStart);
                    for (int i = 0; i < maxLen; i++)
                        data[actualValueStart + i] = newBytes[i];

                    Console.WriteLine("[PePatcher] Patched value " + kv.Key + " -> " + newVal);
                }

                File.WriteAllBytes(output, data);
                Console.WriteLine("[PePatcher] Da ghi file: " + output);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[PePatcher] Exception: " + ex.Message);
                return false;
            }
        }

        private static int FindBytes(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
        }

        public static void DisguiseCurrentProcess(string fakeName)
        {
            Console.WriteLine("[PePatcher] Tien trinh hien tai: " + Process.GetCurrentProcess().ProcessName);
            Console.WriteLine("[PePatcher] Ten gia lap: " + fakeName);
            Console.WriteLine("[PePatcher] CANH BAO KY THUAT: Image name thuc su khong the doi runtime.");
        }
    }

    public static class RegistryDisguise
    {
        private static readonly string[] UninstallRoots =
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };

        // Kiểm tra SEB đang chạy để tránh làm hỏng phần mềm
        private static bool IsSebRunning()
        {
            return Process.GetProcessesByName("SafeExamBrowser").Length > 0
                || Process.GetProcessesByName("seb").Length > 0;
        }

        public static int HideUninstallKeys(string[] keywords = null)
        {
            if (IsSebRunning())
            {
                Console.WriteLine("[RegistryDisguise] SEB dang chay, hoan thao tac.");
                return 0;
            }
            keywords = keywords ?? new[] { "Safe Exam Browser", "SEB", "Kiosk" };
            int hidden = 0;

            foreach (string root in UninstallRoots)
            {
                using (RegistryKey baseKey = Registry.LocalMachine.OpenSubKey(root, true))
                {
                    if (baseKey == null) continue;
                    foreach (string subName in baseKey.GetSubKeyNames())
                    {
                        if (keywords.Any(k => subName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            string newName = subName + "_hidden_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                            try
                            {
                                using (RegistryKey sub = baseKey.OpenSubKey(subName, true))
                                using (RegistryKey renamed = baseKey.CreateSubKey(newName))
                                {
                                    foreach (string valName in sub.GetValueNames())
                                        renamed.SetValue(valName, sub.GetValue(valName), sub.GetValueKind(valName));
                                    foreach (string sk in sub.GetSubKeyNames())
                                    {
                                        using (RegistryKey src = sub.OpenSubKey(sk))
                                        using (RegistryKey dst = renamed.CreateSubKey(sk))
                                            CopyKey(src, dst);
                                    }
                                }
                                baseKey.DeleteSubKeyTree(subName, false);
                                hidden++;
                                Console.WriteLine("[RegistryDisguise] An khoa: " + subName + " -> " + newName);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine("[RegistryDisguise] Loi an khoa " + subName + ": " + ex.Message);
                            }
                        }
                    }
                }
            }
            Console.WriteLine("[RegistryDisguise] Tong khoa da an: " + hidden);
            return hidden;
        }

        private static void CopyKey(RegistryKey src, RegistryKey dst)
        {
            foreach (string val in src.GetValueNames())
                dst.SetValue(val, src.GetValue(val), src.GetValueKind(val));
            foreach (string sk in src.GetSubKeyNames())
            {
                using (RegistryKey s = src.OpenSubKey(sk))
                using (RegistryKey d = dst.CreateSubKey(sk))
                    CopyKey(s, d);
            }
        }

        public static int CleanUserRegistry(string[] keywords = null)
        {
            if (IsSebRunning()) return 0;
            keywords = keywords ?? new[] { "SafeExamBrowser", "SEB" };
            int removed = 0;
            string[] hkcuRoots =
            {
                @"Software",
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (string root in hkcuRoots)
            {
                using (RegistryKey baseKey = Registry.CurrentUser.OpenSubKey(root, true))
                {
                    if (baseKey == null) continue;
                    foreach (string sub in baseKey.GetSubKeyNames())
                    {
                        if (keywords.Any(k => sub.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            try
                            {
                                baseKey.DeleteSubKeyTree(sub, false);
                                removed++;
                                Console.WriteLine("[RegistryDisguise] Xoa HKCU\\" + root + "\\" + sub);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine("[RegistryDisguise] Loi xoa " + sub + ": " + ex.Message);
                            }
                        }
                    }
                }
            }
            return removed;
        }
    }

    // ========================================================================
    // MODULE 4: SEB_LOG_CLEANER
    // ========================================================================
    public static class SebLogCleaner
    {
        private static readonly string[] SebLogPaths =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SafeExamBrowser"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SafeExamBrowser"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SafeExamBrowser"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "SEB"),
            @"C:\ProgramData\SafeExamBrowser",
            @"C:\Temp\SEB"
        };

        private static readonly string[] SuspiciousPatterns =
        {
            "forbidden", "warning", "detected", "blocked", "violation",
            "process", "kiosk", "bypass", "hook", "unauthorized"
        };

        private static bool IsSebRunning()
        {
            return Process.GetProcessesByName("SafeExamBrowser").Length > 0
                || Process.GetProcessesByName("seb").Length > 0;
        }

        public static List<string> ScanForLogDirectories()
        {
            var found = new List<string>();
            foreach (string p in SebLogPaths)
            {
                if (Directory.Exists(p))
                {
                    found.Add(p);
                    Console.WriteLine("[SebLogCleaner][Scanner] Tim thay: " + p);
                }
            }
            string temp = Path.GetTempPath();
            try
            {
                foreach (string dir in Directory.GetDirectories(temp, "*SEB*", SearchOption.AllDirectories))
                {
                    if (!found.Contains(dir))
                    {
                        found.Add(dir);
                        Console.WriteLine("[SebLogCleaner][Scanner] Tim thay (temp): " + dir);
                    }
                }
            }
            catch { }
            Console.WriteLine("[SebLogCleaner][Scanner] Tong thu muc: " + found.Count);
            return found;
        }

        public static string BackupLogs(List<string> directories, string backupRoot = null)
        {
            backupRoot = backupRoot ?? Path.Combine(Path.GetTempPath(),
                "SEB_Backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backupRoot);
            foreach (string dir in directories)
            {
                try
                {
                    string dest = Path.Combine(backupRoot, Path.GetFileName(dir.TrimEnd('\\')));
                    CopyDirectory(dir, dest);
                    Console.WriteLine("[SebLogCleaner][Backup] Sao luu: " + dir + " -> " + dest);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[SebLogCleaner][Backup] Loi: " + ex.Message);
                }
            }
            Console.WriteLine("[SebLogCleaner][Backup] Hoan tat: " + backupRoot);
            return backupRoot;
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(src))
                CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }

        public static int CleanupLogs(List<string> directories, bool deleteDirs = false)
        {
            int cleaned = 0;
            foreach (string dir in directories)
            {
                try
                {
                    foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        string name = Path.GetFileName(file).ToLowerInvariant();
                        if (name.EndsWith(".log") || name.EndsWith(".txt") || name.EndsWith(".json") ||
                            name.EndsWith(".xml") || name.EndsWith(".seb") || name.EndsWith(".cache"))
                        {
                            string content = SafeReadText(file);
                            if (content != null && SuspiciousPatterns.Any(p =>
                                content.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                File.Delete(file);
                                cleaned++;
                                Console.WriteLine("[SebLogCleaner][Cleanup] Xoa: " + file);
                            }
                        }
                    }
                    if (deleteDirs)
                    {
                        Directory.Delete(dir, true);
                        Console.WriteLine("[SebLogCleaner][Cleanup] Xoa thu muc: " + dir);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[SebLogCleaner][Cleanup] Loi: " + ex.Message);
                }
            }
            Console.WriteLine("[SebLogCleaner][Cleanup] Tong file da xoa: " + cleaned);
            return cleaned;
        }

        private static string SafeReadText(string path)
        {
            try { return File.ReadAllText(path); }
            catch { return null; }
        }

        public static void RunFullCleanup(bool deleteDirs = false)
        {
            if (IsSebRunning())
            {
                Console.WriteLine("[SebLogCleaner] SEB dang chay, hoan thao tac.");
                return;
            }
            var dirs = ScanForLogDirectories();
            if (dirs.Count == 0) { Console.WriteLine("[SebLogCleaner] Khong co log nao."); return; }
            BackupLogs(dirs);
            CleanupLogs(dirs, deleteDirs);
        }
    }

    // ========================================================================
    // NATIVE METHODS (dùng chung)
    // ========================================================================
    internal static class NativeMethods
    {
        public const uint PROCESS_VM_OPERATION = 0x0008;
        public const uint PROCESS_VM_READ = 0x0010;
        public const uint PROCESS_VM_WRITE = 0x0020;
        public const uint PROCESS_QUERY_INFORMATION = 0x0400;
        public const uint PROCESS_CREATE_THREAD = 0x0002;
        public const uint MEM_COMMIT = 0x1000;
        public const uint MEM_RESERVE = 0x2000;
        public const uint MEM_RELEASE = 0x8000;
        public const uint PAGE_READWRITE = 0x04;
        public const uint PAGE_EXECUTE_READWRITE = 0x40;

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out int read);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out int written);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, int size, uint type, uint protect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool VirtualFreeEx(IntPtr h, IntPtr addr, int size, uint freeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, int size, uint newProtect, out uint oldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateRemoteThread(IntPtr hProcess, IntPtr lpThreadAttributes,
            uint dwStackSize, IntPtr lpStartAddress, IntPtr lpParameter, uint dwCreationFlags, out uint lpThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetExitCodeThread(IntPtr hThread, out uint lpExitCode);

        [DllImport("psapi.dll", SetLastError = true)]
        public static extern bool EnumProcessModulesEx(IntPtr hProcess, IntPtr[] lphModule, int cb, out int lpcbNeeded, uint filter);

        [DllImport("psapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetModuleBaseNameW(IntPtr hProcess, IntPtr hModule, StringBuilder name, int size);

        [DllImport("psapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool GetModuleFileNameExW(IntPtr hProcess, IntPtr hModule, StringBuilder name, int size);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        public static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        public static IntPtr GetModuleBaseAddress(IntPtr hProcess, string moduleName)
        {
            IntPtr[] modules = new IntPtr[1024];
            int needed;
            if (!EnumProcessModulesEx(hProcess, modules, modules.Length * IntPtr.Size, out needed, 0x03))
                return IntPtr.Zero;
            int count = needed / IntPtr.Size;
            for (int i = 0; i < count; i++)
            {
                StringBuilder sb = new StringBuilder(260);
                GetModuleBaseNameW(hProcess, modules[i], sb, sb.Capacity);
                if (string.Equals(sb.ToString(), moduleName, StringComparison.OrdinalIgnoreCase))
                    return modules[i];
            }
            return IntPtr.Zero;
        }

        public static string GetProcessImageName(IntPtr hProcess)
        {
            try
            {
                Process p = Process.GetProcesses().FirstOrDefault(x =>
                {
                    try { return x.Handle == hProcess; } catch { return false; }
                });
                // Fallback: lấy theo PID
                IntPtr[] modules = new IntPtr[1];
                int needed;
                EnumProcessModulesEx(hProcess, modules, IntPtr.Size, out needed, 0x03);
                StringBuilder sb = new StringBuilder(260);
                GetModuleFileNameExW(hProcess, modules[0], sb, sb.Capacity);
                return Path.GetFileName(sb.ToString());
            }
            catch { return string.Empty; }
        }

        // Tìm địa chỉ hàm trong module của tiến trình đích
        public static IntPtr GetRemoteProcAddress(IntPtr hProcess, string moduleName, string funcName)
        {
            try
            {
                IntPtr baseAddr = GetModuleBaseAddress(hProcess, moduleName);
                if (baseAddr == IntPtr.Zero) return IntPtr.Zero;

                byte[] header = new byte[0x1000];
                int read;
                if (!ReadProcessMemory(hProcess, baseAddr, header, header.Length, out read)) return IntPtr.Zero;

                int peOffset = BitConverter.ToInt32(header, 0x3C);
                int optOffset = peOffset + 24;
                ushort magic = BitConverter.ToUInt16(header, optOffset);
                bool is64 = magic == 0x20B;
                int dataDirOffset = optOffset + (is64 ? 112 : 96);
                int exportRva = BitConverter.ToInt32(header, dataDirOffset);
                int exportSize = BitConverter.ToInt32(header, dataDirOffset + 4);
                if (exportRva == 0) return IntPtr.Zero;

                byte[] expDir = new byte[40];
                ReadProcessMemory(hProcess, IntPtr.Add(baseAddr, exportRva), expDir, 40, out read);
                int numNames = BitConverter.ToInt32(expDir, 24);
                int addrFuncs = BitConverter.ToInt32(expDir, 28);
                int addrNames = BitConverter.ToInt32(expDir, 32);
                int addrOrdinals = BitConverter.ToInt32(expDir, 36);

                for (int i = 0; i < numNames; i++)
                {
                    byte[] nameRvaBuf = new byte[4];
                    ReadProcessMemory(hProcess, IntPtr.Add(baseAddr, addrNames + i * 4), nameRvaBuf, 4, out read);
                    int nameRva = BitConverter.ToInt32(nameRvaBuf, 0);
                    byte[] nb = new byte[260];
                    ReadProcessMemory(hProcess, IntPtr.Add(baseAddr, nameRva), nb, nb.Length, out read);
                    string fn = Encoding.ASCII.GetString(nb).Split('\0')[0];
                    if (!string.Equals(fn, funcName, StringComparison.Ordinal)) continue;

                    byte[] ordBuf = new byte[2];
                    ReadProcessMemory(hProcess, IntPtr.Add(baseAddr, addrOrdinals + i * 2), ordBuf, 2, out read);
                    int ord = BitConverter.ToUInt16(ordBuf, 0);
                    byte[] funcRvaBuf = new byte[4];
                    ReadProcessMemory(hProcess, IntPtr.Add(baseAddr, addrFuncs + ord * 4), funcRvaBuf, 4, out read);
                    int funcRva = BitConverter.ToInt32(funcRvaBuf, 0);
                    return IntPtr.Add(baseAddr, funcRva);
                }
            }
            catch { }
            return IntPtr.Zero;
        }

        // Chạy shellcode trong tiến trình đích qua CreateRemoteThread
        public static bool RunRemoteThread(IntPtr hProcess, byte[] shellcode, out int exitCode)
        {
            exitCode = -1;
            IntPtr mem = VirtualAllocEx(hProcess, IntPtr.Zero, shellcode.Length,
                MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
            if (mem == IntPtr.Zero) return false;
            int written;
            if (!WriteProcessMemory(hProcess, mem, shellcode, shellcode.Length, out written))
            {
                VirtualFreeEx(hProcess, mem, 0, MEM_RELEASE);
                return false;
            }
            uint tid;
            IntPtr hThread = CreateRemoteThread(hProcess, IntPtr.Zero, 0, mem, IntPtr.Zero, 0, out tid);
            if (hThread == IntPtr.Zero)
            {
                VirtualFreeEx(hProcess, mem, 0, MEM_RELEASE);
                return false;
            }
            WaitForSingleObject(hThread, 5000);
            uint ec;
            GetExitCodeThread(hThread, out ec);
            exitCode = (int)ec;
            CloseHandle(hThread);
            VirtualFreeEx(hProcess, mem, 0, MEM_RELEASE);
            return true;
        }

        // Patch IAT entry trong module đích (KHÔNG phải user32.dll)
        public static bool PatchIATEntryInModule(IntPtr hProcess, IntPtr moduleBase,
                                                  string funcName, IntPtr newAddr)
        {
            try
            {
                byte[] header = new byte[0x1000];
                int read;
                if (!ReadProcessMemory(hProcess, moduleBase, header, header.Length, out read))
                    return false;

                int peOffset = BitConverter.ToInt32(header, 0x3C);
                int optOffset = peOffset + 24;
                ushort magic = BitConverter.ToUInt16(header, optOffset);
                bool is64 = magic == 0x20B;
                int dataDirOffset = optOffset + (is64 ? 112 : 96);
                int importRva = BitConverter.ToInt32(header, dataDirOffset + 8);
                if (importRva == 0) return false;

                IntPtr importDir = IntPtr.Add(moduleBase, importRva);
                byte[] importBuf = new byte[20];
                int idx = 0;
                while (true)
                {
                    if (!ReadProcessMemory(hProcess, IntPtr.Add(importDir, idx * 20), importBuf, 20, out read))
                        break;
                    int nameRva = BitConverter.ToInt32(importBuf, 12);
                    int firstThunkRva = BitConverter.ToInt32(importBuf, 16);
                    if (nameRva == 0) break;

                    byte[] nBuf = new byte[260];
                    ReadProcessMemory(hProcess, IntPtr.Add(moduleBase, nameRva), nBuf, nBuf.Length, out read);
                    string dll = Encoding.ASCII.GetString(nBuf).Split('\0')[0];

                    if (dll.IndexOf("user32", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        IntPtr thunkAddr = IntPtr.Add(moduleBase, firstThunkRva);
                        int ptrSize = is64 ? 8 : 4;
                        for (int t = 0; t < 1024; t++)
                        {
                            byte[] ptrBuf = new byte[ptrSize];
                            if (!ReadProcessMemory(hProcess, IntPtr.Add(thunkAddr, t * ptrSize),
                                ptrBuf, ptrSize, out read)) break;
                            long orig = is64 ? BitConverter.ToInt64(ptrBuf, 0) : BitConverter.ToInt32(ptrBuf, 0);
                            if (orig == 0) break;
                            if (orig < 0) continue; // import by ordinal

                            int nameOff = (int)(orig & 0x7FFFFFFF);
                            byte[] fBuf = new byte[260];
                            ReadProcessMemory(hProcess, IntPtr.Add(moduleBase, nameOff), fBuf, fBuf.Length, out read);
                            string fn = Encoding.ASCII.GetString(fBuf).Split('\0')[0];
                            if (string.IsNullOrEmpty(fn)) continue;

                            if (string.Equals(fn, funcName, StringComparison.OrdinalIgnoreCase))
                            {
                                uint old;
                                VirtualProtectEx(hProcess, IntPtr.Add(thunkAddr, t * ptrSize),
                                                 ptrSize, PAGE_READWRITE, out old);
                                byte[] newPtr = is64
                                    ? BitConverter.GetBytes(newAddr.ToInt64())
                                    : BitConverter.GetBytes(newAddr.ToInt32());
                                int written;
                                bool ok = WriteProcessMemory(hProcess,
                                    IntPtr.Add(thunkAddr, t * ptrSize), newPtr, ptrSize, out written);
                                VirtualProtectEx(hProcess, IntPtr.Add(thunkAddr, t * ptrSize),
                                                 ptrSize, old, out old);
                                if (ok) return true;
                            }
                        }
                    }
                    idx++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[NativeMethods] PatchIATEntryInModule: " + ex.Message);
            }
            return false;
        }

        // Wrapper: patch IAT của chính module .exe đích
        public static bool PatchIATInExe(IntPtr hProcess, string exeName, string funcName, IntPtr newAddr)
        {
            IntPtr exeBase = GetModuleBaseAddress(hProcess, exeName);
            if (exeBase == IntPtr.Zero) return false;
            return PatchIATEntryInModule(hProcess, exeBase, funcName, newAddr);
        }

        // Khôi phục IAT về hàm gốc trong user32.dll của tiến trình đích
        public static bool RestoreIATInExe(IntPtr hProcess, string exeName, string funcName)
        {
            IntPtr exeBase = GetModuleBaseAddress(hProcess, exeName);
            if (exeBase == IntPtr.Zero) return false;
            IntPtr remoteFn = GetRemoteProcAddress(hProcess, "user32.dll", funcName);
            if (remoteFn == IntPtr.Zero) return false;
            return PatchIATEntryInModule(hProcess, exeBase, funcName, remoteFn);
        }
    }
}
