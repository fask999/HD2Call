using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace HD2Call
{
    internal static class Actions
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            public ushort Key, Scan;
            public uint Flags, Time;
            public IntPtr Extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public int X,Y;
            public uint Data, Flags, Time;
            public IntPtr Extra;
        }
        [StructLayout(LayoutKind.Explicit)]
        private struct Data
        {
            [FieldOffset(0)] public MouseInput Mouse;
            [FieldOffset(0)] public KeyboardInput Key;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Input { public uint Type; public Data Value; }
        [DllImport("user32.dll", SetLastError=true)] private static extern uint SendInput(uint count, Input[] items, int size);
        [DllImport("user32.dll", SetLastError=true)] private static extern bool LockWorkStation();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr hwnd, bool fAltTab);
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Desktop.Rect rect);
        [DllImport("user32.dll", EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr process, ref uint length, System.Text.StringBuilder id);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr proc,uint flags,System.Text.StringBuilder path,ref int length);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        private delegate bool EnumProc(IntPtr hwnd,IntPtr data);

        private static readonly HashSet<string> GenericHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "explorer.exe", "rundll32.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe",
            "wscript.exe", "cscript.exe", "msiexec.exe", "javaw.exe", "java.exe", "python.exe",
            "pythonw.exe", "node.exe", "svchost.exe", "dllhost.exe", "applicationframehost.exe", "update.exe"
        };

        private static readonly Dictionary<string, string> ModernAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "calc.exe", "Microsoft.WindowsCalculator_" },
            { "notepad.exe", "Microsoft.WindowsNotepad_" },
            { "mspaint.exe", "Microsoft.Paint_" },
            { "wt.exe", "Microsoft.WindowsTerminal_" }
        };

        internal static string Description(Entry e)
        {
            if (e.Kind=="keys") return Desktop.ChordName(e.Target);
            if (e.Kind=="system") return Rules.CommandNames[Array.IndexOf(Rules.Commands,e.Target)];
            if (e.Kind=="script") return (Rules.NormalizeScriptShell(e.ScriptShell)=="cmd"?"CMD":"PowerShell")+" · "+e.Target;
            if (e.Kind=="combo") return "组合战备 ("+Rules.ParseComboSteps(e.Target).Count+" 步)";
            return e.Target;
        }
        internal static string ValidateTarget(Entry e)
        {
            return ValidateTarget(e, null);
        }
        internal static string ValidateTarget(Entry e, Library lib)
        {
            switch(e.Kind)
            {
                case "web":
                    Uri url;
                    if (!Uri.TryCreate(e.Target,UriKind.Absolute,out url) || String.IsNullOrEmpty(url.Host) ||
                        (url.Scheme != "http" && url.Scheme != "https")) return "请输入以 https:// 或 http:// 开头的网址。";
                    break;
                case "folder":
                    if (!Directory.Exists(e.Target)) return "找不到文件夹，请检查路径。";
                    break;
                case "file": case "app":
                    if (e.Kind=="app" && AppCatalog.Packaged(e.Target))
                    {
                        string id = e.Target.Substring(AppCatalog.AppsFolder.Length);
                        if (id.Contains("!") && id.IndexOfAny(new [] {'\\','/',':','"',','}) < 0) return null;
                        return "应用标识无效，请重新扫描。";
                    }
                    if (!File.Exists(e.Target)) return "找不到文件，请检查路径。";
                    if (e.Kind=="app" && !new[]{".lnk",".exe"}.Contains(Path.GetExtension(e.Target),StringComparer.OrdinalIgnoreCase))
                        return "请选择 .exe 应用程序或 .lnk 快捷方式。";
                    if (e.Kind=="app" && !String.IsNullOrWhiteSpace(e.WorkingDir) && !Directory.Exists(e.WorkingDir))
                        return "找不到工作目录，请检查路径。";
                    break;
                case "keys": if (!Keys.ValidKeys(e.Target)) return "请录入要发送的按键组合。"; break;
                case "system": if (!Rules.Commands.Contains(e.Target)) return "请选择系统操作。"; break;
                case "script":
                    if (String.IsNullOrWhiteSpace(e.Target)) return "请输入要执行的命令或脚本。";
                    if (String.IsNullOrWhiteSpace(e.ScriptShell) || !Rules.ScriptShells.Contains(e.ScriptShell))
                        return "请选择 PowerShell 或 CMD。";
                    if (!String.IsNullOrWhiteSpace(e.WorkingDir) && !Directory.Exists(e.WorkingDir))
                        return "找不到工作目录，请检查路径。";
                    break;
                case "combo":
                    if (lib != null && lib.Entries != null)
                        return Rules.ValidateCombo(lib.Entries, e.Id, e.Target);
                    if (Rules.ParseComboSteps(e.Target).Count == 0)
                        return "请至少添加一个组合步骤。";
                    break;
                default: return "不支持这个操作类型。";
            }
            return null;
        }
        internal static bool IsExtendedKey(int vk)
        {
            return (vk >= 33 && vk <= 46) || vk == 91 || vk == 92 || vk == 93 ||
                vk == 111 || vk == 163 || vk == 165 || (vk >= 166 && vk <= 183);
        }
        internal static uint KeyFlags(int vk, bool up)
        {
            return (up ? 2u : 0u) | (IsExtendedKey(vk) ? 1u : 0u);
        }
        private static Input Key(int vk, bool up)
        {
            Input input = new Input { Type = 1 };
            input.Value.Key.Key = (ushort)vk;
            input.Value.Key.Flags = KeyFlags(vk, up);
            return input;
        }
        private static bool SendKeys(string chord, Action<string> error, Func<bool> stillValid = null, bool bindForeground = false)
        {
            int[] keys = chord.Split('+').Select(int.Parse).ToArray();
            Input[] events = keys.Select(k=>Key(k,false)).Concat(keys.Reverse().Select(k=>Key(k,true))).ToArray();
            IntPtr originFg = bindForeground ? Desktop.GetForegroundWindow() : IntPtr.Zero;
            if (bindForeground && originFg == IntPtr.Zero)
            {
                error("没有可接收快捷键的前台窗口。");
                return false;
            }
            int attempts = 0;
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            timer.Tick += delegate {
                if (stillValid != null && !stillValid()) { timer.Stop(); return; }
                if (bindForeground && Desktop.GetForegroundWindow() != originFg) { timer.Stop(); return; }
                if (Desktop.Modifiers()!=0 && ++attempts < 60) return;
                timer.Stop();
                if (stillValid != null && !stillValid()) return;
                if (bindForeground && Desktop.GetForegroundWindow() != originFg) return;
                if (attempts>=60) { error("请先松开修饰键，再次呼叫。"); return; }
                if (SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input))) != events.Length)
                    error("无法发送快捷键，请检查目标窗口的权限。");
            };
            timer.Start();
            return true;
        }
        private static string ProcessIdentity(uint pid, bool packaged)
        {
            IntPtr proc = OpenProcess(0x1000,false,pid);
            if (proc==IntPtr.Zero) return "";
            try
            {
                var result = new System.Text.StringBuilder(1024);
                if (packaged)
                {
                    uint len = (uint)result.Capacity;
                    return GetApplicationUserModelId(proc,ref len,result)==0 ? result.ToString() : "";
                }
                int length = result.Capacity;
                return QueryFullProcessImageName(proc,0,result,ref length) ? result.ToString() : "";
            }
            finally { CloseHandle(proc); }
        }
        internal static string ExtractLauncherExe(string args)
        {
            if (String.IsNullOrWhiteSpace(args)) return "";
            var m = Regex.Match(args, @"--processStart(?:=|\s+)(?:""([^""]+\.exe)""|([^\s""]+\.exe))", RegexOptions.IgnoreCase);
            if (!m.Success) return "";
            string hit = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            return Path.GetFileName(hit);
        }
        private static bool IsAppSpecificDir(string dir)
        {
            if (String.IsNullOrWhiteSpace(dir)) return false;
            string norm = dir.TrimEnd('\\');
            foreach (var special in new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.SystemX86),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            })
            {
                if (!String.IsNullOrEmpty(special) && String.Equals(norm, special.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return norm.Length > 3;
        }
        internal static bool IsMainCandidate(IntPtr hwnd)
        {
            if (!Desktop.IsWindowVisible(hwnd)) return false;
            int cloak;
            if (DwmGetWindowAttribute(hwnd, 14, out cloak, 4) == 0 && cloak != 0) return false;
            int exStyle = GetWindowLong(hwnd, -20);
            bool appWindow = (exStyle & 0x00040000) != 0;
            bool toolWindow = (exStyle & 0x00000080) != 0;
            if (toolWindow && !appWindow) return false;
            IntPtr owner = GetWindow(hwnd, 4);
            if (!appWindow && owner != IntPtr.Zero && Desktop.IsWindowVisible(owner)) return false;
            if (!Desktop.IsIconic(hwnd))
            {
                Desktop.Rect rect;
                if (!GetWindowRect(hwnd, out rect)) return false;
                if ((rect.R - rect.L) < 48 || (rect.B - rect.T) < 48) return false;
            }
            return true;
        }
        internal static int MatchProcessPath(string procPath, string targetPath, string targetDir, string expectedExe, bool launcherHint)
        {
            if (String.IsNullOrEmpty(procPath)) return 0;
            bool explicitChild = launcherHint && !String.IsNullOrEmpty(expectedExe) &&
                !String.Equals(Path.GetFileName(targetPath), expectedExe, StringComparison.OrdinalIgnoreCase);
            if (!explicitChild && String.Equals(procPath, targetPath, StringComparison.OrdinalIgnoreCase)) return 3;
            if (String.IsNullOrEmpty(targetDir) || !procPath.StartsWith(targetDir + "\\", StringComparison.OrdinalIgnoreCase))
                return 0;
            string procExe = Path.GetFileName(procPath);
            if (GenericHosts.Contains(procExe)) return 0;
            if (String.Equals(procExe, expectedExe, StringComparison.OrdinalIgnoreCase)) return 2;
            if (!launcherHint || explicitChild) return 0;
            // A launcher can share its directory with updaters, crash reporters and other apps.
            string stem = Regex.Replace(Path.GetFileNameWithoutExtension(targetPath),
                @"[-_. ]*(launcher|updater|boot)$", "", RegexOptions.IgnoreCase);
            if (stem.Length == 0) stem = Path.GetFileName(targetDir);
            return String.Equals(procExe, stem + ".exe", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }
        internal static string ModernAlias(string path)
        {
            string alias;
            if (!ModernAliases.TryGetValue(Path.GetFileName(path), out alias)) return null;
            string dir = Path.GetDirectoryName(path);
            foreach (var system in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.System,
                                           Environment.SpecialFolder.SystemX86 })
                if (String.Equals(dir, Environment.GetFolderPath(system), StringComparison.OrdinalIgnoreCase)) return alias;
            string aliases = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                          @"Microsoft\WindowsApps");
            return String.Equals(dir, aliases, StringComparison.OrdinalIgnoreCase) ? alias : null;
        }
        internal static IntPtr FindExistingWindow(string target)
        {
            string args;
            string path = AppCatalog.ShortcutPath(target, out args);
            bool packaged = AppCatalog.Packaged(path);
            if (!packaged && !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
            string exeName = packaged ? "" : Path.GetFileName(path);
            string launcherExe = packaged ? "" : ExtractLauncherExe(args);
            if (!packaged && !String.IsNullOrWhiteSpace(args) && String.IsNullOrEmpty(launcherExe) && GenericHosts.Contains(exeName))
                return IntPtr.Zero;
            string identity = packaged ? path.Substring(AppCatalog.AppsFolder.Length) : Path.GetFullPath(path);
            string rawDir = packaged ? "" : Path.GetDirectoryName(identity);
            string appDir = IsAppSpecificDir(rawDir) ? rawDir.TrimEnd('\\') : "";
            string expectedExe = !String.IsNullOrEmpty(launcherExe) ? launcherExe : (GenericHosts.Contains(exeName) ? "" : exeName);
            bool launcherHint = !String.IsNullOrEmpty(launcherExe) ||
                exeName.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exeName.IndexOf("updater", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exeName.IndexOf("boot", StringComparison.OrdinalIgnoreCase) >= 0;
            string modernPrefix = packaged ? null : ModernAlias(identity);

            Dictionary<uint, int> cache = new Dictionary<uint, int>();
            Func<IntPtr, int> scoreWindow = delegate(IntPtr hwnd) {
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                int known;
                if (cache.TryGetValue(pid, out known)) return known;
                int score = 0;
                if (packaged)
                {
                    string aumid = ProcessIdentity(pid, true);
                    if (String.Equals(aumid, identity, StringComparison.OrdinalIgnoreCase)) score = 3;
                }
                else
                {
                    string procPath = ProcessIdentity(pid, false);
                    score = MatchProcessPath(procPath, identity, appDir, expectedExe, launcherHint);
                    if (score == 0 && modernPrefix != null)
                    {
                        string appId = ProcessIdentity(pid, true);
                        if (appId.StartsWith(modernPrefix, StringComparison.OrdinalIgnoreCase)) score = 3;
                    }
                }
                return cache[pid] = score;
            };

            IntPtr best = IntPtr.Zero;
            int bestScore = 0;
            bool bestRestored = false;
            EnumWindows(delegate(IntPtr hwnd, IntPtr unused) {
                if (!IsMainCandidate(hwnd)) return true;
                int score = scoreWindow(hwnd);
                if (score == 0 && (packaged || modernPrefix != null))
                {
                    EnumChildWindows(hwnd, delegate(IntPtr child, IntPtr p) {
                        int childScore = scoreWindow(child);
                        if (childScore > score) { score = childScore; return false; }
                        return true;
                    }, IntPtr.Zero);
                }
                if (score > 0)
                {
                    bool restored = !Desktop.IsIconic(hwnd);
                    // Prefer higher match specificity, then non-minimized windows, then topmost Z-order.
                    if (score > bestScore || (score == bestScore && restored && !bestRestored))
                    {
                        best = hwnd;
                        bestScore = score;
                        bestRestored = restored;
                        if (bestScore == 3 && bestRestored) return false;
                    }
                }
                return true;
            }, IntPtr.Zero);
            return best;
        }
        internal static IntPtr FindExistingFolderWindow(string folderPath)
        {
            if (String.IsNullOrWhiteSpace(folderPath)) return IntPtr.Zero;
            string expected;
            try { expected = Path.GetFullPath(folderPath).TrimEnd('\\'); }
            catch (Exception) { return IntPtr.Zero; }
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic windows = shell.Windows();
                if (windows == null) return IntPtr.Zero;
                foreach (dynamic win in windows)
                {
                    try
                    {
                        string url = win.LocationURL;
                        if (String.IsNullOrEmpty(url)) continue;
                        Uri uri;
                        if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || !uri.IsFile) continue;
                        string current = Path.GetFullPath(uri.LocalPath).TrimEnd('\\');
                        if (String.Equals(current, expected, StringComparison.OrdinalIgnoreCase))
                        {
                            IntPtr hwnd = new IntPtr((long)win.HWND);
                            if (hwnd != IntPtr.Zero && Desktop.IsWindowVisible(hwnd)) return hwnd;
                        }
                    }
                    catch (Exception) { /* Ignore non-Explorer shell windows. */ }
                }
            }
            catch (Exception) { /* Explorer window enumeration is best-effort. */ }
            return IntPtr.Zero;
        }
        internal static bool BringToFront(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Desktop.IsWindowVisible(hwnd)) return false;
            IntPtr popup = GetLastActivePopup(hwnd);
            IntPtr target = (popup != IntPtr.Zero && Desktop.IsWindowVisible(popup)) ? popup : hwnd;
            if (Desktop.IsIconic(hwnd)) ShowWindow(hwnd, 9);
            if (Desktop.GetForegroundWindow() == target) return true;
            if (Desktop.SetForegroundWindow(target) && Desktop.GetForegroundWindow() == target) return true;

            IntPtr fg = Desktop.GetForegroundWindow();
            uint unusedPid;
            uint curTid = GetCurrentThreadId();
            uint fgTid = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out unusedPid) : 0;
            uint dstTid = GetWindowThreadProcessId(target, out unusedPid);
            bool attachedFg = fgTid != 0 && fgTid != curTid && AttachThreadInput(curTid, fgTid, true);
            bool attachedDst = dstTid != 0 && dstTid != curTid && dstTid != fgTid && AttachThreadInput(curTid, dstTid, true);
            try
            {
                BringWindowToTop(target);
                Desktop.SetForegroundWindow(target);
            }
            finally
            {
                if (attachedDst) AttachThreadInput(curTid, dstTid, false);
                if (attachedFg) AttachThreadInput(curTid, fgTid, false);
            }
            if (Desktop.GetForegroundWindow() != target) SwitchToThisWindow(target, true);
            return Desktop.GetForegroundWindow() == target;
        }
        internal static bool ShouldToggleMinimize(bool toggleEnabled, IntPtr existing, IntPtr popup, IntPtr foreground, bool isIconic)
        {
            if (!toggleEnabled || existing == IntPtr.Zero || foreground == IntPtr.Zero || isIconic) return false;
            return existing == foreground || (popup != IntPtr.Zero && popup == foreground);
        }
        private static List<Entry> FlattenCombo(Entry combo, Library lib, HashSet<string> stack, out string error)
        {
            error = null;
            var result = new List<Entry>();
            if (!stack.Add(combo.Id))
            {
                error = "检测到循环引用，已停止执行。";
                return null;
            }
            try
            {
                var ids = Rules.ParseComboSteps(combo.Target);
                if (ids.Count == 0)
                {
                    error = "请至少添加一个组合步骤。";
                    return null;
                }
                foreach (string id in ids)
                {
                    Entry step = lib.Entries.FirstOrDefault(e => e.Id == id);
                    if (step == null)
                    {
                        error = "引用的战备不存在，可能已被删除。";
                        return null;
                    }
                    if (step.Kind == "combo")
                    {
                        var nested = FlattenCombo(step, lib, stack, out error);
                        if (nested == null) return null;
                        result.AddRange(nested);
                    }
                    else
                    {
                        result.Add(step);
                    }
                }
                return result;
            }
            finally { stack.Remove(combo.Id); }
        }
        // True means the action was accepted; queued key sends recheck the foreground on dispatch.
        internal static bool Run(Entry entry, Action<string> error, Func<bool> stillValid = null)
        {
            return Run(entry, null, error, stillValid, true);
        }
        internal static bool Run(Entry entry, Library lib, Action<string> error, Func<bool> stillValid = null, bool bindForeground = false)
        {
            return RunInternal(entry, lib, error, stillValid, bindForeground, new HashSet<string>(StringComparer.Ordinal));
        }
        private static bool RunInternal(Entry entry, Library lib, Action<string> error, Func<bool> stillValid, bool bindForeground, HashSet<string> visited)
        {
            try
            {
                string issue = ValidateTarget(entry, lib);
                if (issue!=null) { error(entry.Name+" · "+issue); return false; }
                if (stillValid != null && !stillValid()) return false;
                if (entry.Kind == "combo")
                {
                    if (lib == null || lib.Entries == null)
                    {
                        error(entry.Name + " · 无法解析组合步骤。");
                        return false;
                    }
                    string comboErr = Rules.ValidateCombo(lib.Entries, entry.Id, entry.Target);
                    if (comboErr != null) { error(entry.Name + " · " + comboErr); return false; }
                    string flattenErr;
                    List<Entry> steps = FlattenCombo(entry, lib, visited, out flattenErr);
                    if (steps == null || steps.Count == 0)
                    {
                        error(entry.Name + " · " + (flattenErr ?? "请至少添加一个组合步骤。"));
                        return false;
                    }
                    bool accepted = RunInternal(steps[0], lib, error, stillValid, bindForeground, new HashSet<string>(StringComparer.Ordinal));
                    if (steps.Count > 1)
                    {
                        int nextIndex = 1;
                        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
                        timer.Tick += delegate {
                            if (stillValid != null && !stillValid()) { timer.Stop(); return; }
                            if (nextIndex >= steps.Count) { timer.Stop(); return; }
                            Entry current = steps[nextIndex++];
                            if (nextIndex >= steps.Count) timer.Stop();
                            RunInternal(current, lib, error, stillValid, bindForeground, new HashSet<string>(StringComparer.Ordinal));
                        };
                        timer.Start();
                    }
                    return accepted;
                }
                if (entry.Kind == "keys") return SendKeys(entry.Target,error,stillValid,bindForeground);
                if (entry.Kind == "system")
                {
                    if (entry.Target == "lock")
                    {
                        if (LockWorkStation()) return true;
                        error("Windows 无法锁定工作站。");
                        return false;
                    }
                    string[] chords = { "173", "175", "174", "179", "176", "177", "91+68", "91+73" };
                    return SendKeys(chords[Array.IndexOf(Rules.Commands,entry.Target)], error, stillValid);
                }
                if (entry.Kind == "script")
                {
                    string shell = Rules.NormalizeScriptShell(entry.ScriptShell);
                    var psi = new ProcessStartInfo {
                        UseShellExecute = false,
                        CreateNoWindow = entry.Silent,
                        WindowStyle = entry.Silent ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
                    };
                    if (shell == "cmd")
                    {
                        string cmdPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
                        psi.FileName = File.Exists(cmdPath) ? cmdPath : "cmd.exe";
                        psi.Arguments = "/s /c \"" + entry.Target + "\"";
                    }
                    else
                    {
                        string psPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
                        psi.FileName = File.Exists(psPath) ? psPath : "powershell.exe";
                        string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(entry.Target));
                        psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -EncodedCommand " + encoded;
                    }
                    if (!String.IsNullOrWhiteSpace(entry.WorkingDir)) psi.WorkingDirectory = entry.WorkingDir;
                    using (Process proc = Process.Start(psi)) {}
                    return true;
                }
                if ((entry.Kind == "app" || entry.Kind == "folder") && !entry.NewInstance)
                {
                    IntPtr match = entry.Kind == "folder" ? FindExistingFolderWindow(entry.Target) : FindExistingWindow(entry.Target);
                    if (stillValid != null && !stillValid()) return false;
                    if (match != IntPtr.Zero)
                    {
                        bool toggle = lib != null && lib.Settings != null && lib.Settings.ToggleExistingWindow;
                        IntPtr fg = Desktop.GetForegroundWindow();
                        IntPtr popup = GetLastActivePopup(match);
                        if (ShouldToggleMinimize(toggle, match, popup, fg, Desktop.IsIconic(match)))
                        {
                            ShowWindow(match, 6);
                            return true;
                        }
                        if (BringToFront(match)) return true;
                        error(entry.Name + " 已打开，但未能切换到该窗口。");
                        return false;
                    }
                }
                var start = new ProcessStartInfo { FileName=entry.Target, UseShellExecute=true };
                if (entry.Kind=="web") start.FileName = new Uri(entry.Target).AbsoluteUri;
                if (entry.Kind=="app" && AppCatalog.Packaged(entry.Target))
                {
                    start.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                    start.Arguments = "\"" + entry.Target + "\"";
                }
                else if (entry.Kind=="app")
                {
                    if (!String.IsNullOrWhiteSpace(entry.Arguments)) start.Arguments = entry.Arguments;
                    start.WorkingDirectory = !String.IsNullOrWhiteSpace(entry.WorkingDir)
                        ? entry.WorkingDir
                        : Path.GetDirectoryName(entry.Target);
                }
                using (Process proc = Process.Start(start)) {}
                return true;
            }
            catch (Exception ex) { error("无法执行「"+entry.Name+"」\n"+ex.Message); return false; }
        }
    }
}
