using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace HD2Call
{
    internal static class Desktop
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int L,T,R,B; }
        [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X,Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct MonitorDetails { public int Size; public Rect Bounds,Work; public int Flags; }
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromRect(ref Rect lprc, uint dwFlags);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr proc, uint flags, StringBuilder path, ref int length);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorDetails info);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder text, int count);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool ShowWindowAsync(IntPtr window, int cmd);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
        private static readonly uint CurrentProcessId = (uint)Process.GetCurrentProcess().Id;
        private static readonly HashSet<string> NoiseProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "idle.exe", "system.exe", "registry.exe", "memory compression.exe", "secure system.exe",
            "lsaiso.exe", "svchost.exe", "csrss.exe", "smss.exe", "wininit.exe", "services.exe",
            "lsass.exe", "dwm.exe", "fontdrvhost.exe", "winlogon.exe", "spoolsv.exe", "searchindexer.exe",
            "conhost.exe", "runtimebroker.exe", "sihost.exe", "taskhostw.exe", "ctfmon.exe",
            "dllhost.exe", "wmiprvse.exe", "audiodg.exe", "dashost.exe", "mousocoreworker.exe",
            "tiworker.exe", "trustedinstaller.exe"
        };
        internal static MonitorDetails Monitor(string mode = "foreground")
        {
            string m = Rules.NormalizeOverlayMonitor(mode);
            var info = new MonitorDetails { Size = Marshal.SizeOf(typeof(MonitorDetails)) };
            IntPtr hMon = IntPtr.Zero;
            if (m == "cursor")
            {
                Point pt;
                if (GetCursorPos(out pt)) hMon = MonitorFromPoint(pt, 2);
            }
            else if (m == "primary")
            {
                hMon = MonitorFromPoint(new Point { X = 0, Y = 0 }, 1);
            }
            else
            {
                hMon = MonitorFromWindow(GetForegroundWindow(), 1);
            }
            if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref info)) return info;
            var area = SystemParameters.WorkArea;
            var fallback = new Rect {
                L = (int)Math.Round(area.Left),
                T = (int)Math.Round(area.Top),
                R = (int)Math.Round(area.Right),
                B = (int)Math.Round(area.Bottom)
            };
            info.Bounds = fallback;
            info.Work = fallback;
            return info;
        }
        internal static string ForegroundProcessName()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return "";
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0 || pid == CurrentProcessId) return "";
                IntPtr proc = OpenProcess(0x1000, false, pid);
                if (proc == IntPtr.Zero) return "";
                try
                {
                    var sb = new StringBuilder(1024);
                    int length = sb.Capacity;
                    if (!QueryFullProcessImageName(proc, 0, sb, ref length)) return "";
                    return Path.GetFileName(sb.ToString()) ?? "";
                }
                finally { CloseHandle(proc); }
            }
            catch (Exception) { return ""; }
        }
        internal static List<string> RunningProcessNames()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            Process[] all;
            try { all = Process.GetProcesses(); }
            catch (Exception) { return result; }
            foreach (Process proc in all)
            {
                try
                {
                    if ((uint)proc.Id == CurrentProcessId) continue;
                    string baseName = proc.ProcessName;
                    if (String.IsNullOrWhiteSpace(baseName)) continue;
                    string exe = baseName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? baseName : baseName + ".exe";
                    string norm = Rules.NormalizeProcessName(exe);
                    if (norm.Length == 0 || NoiseProcesses.Contains(norm)) continue;
                    if (seen.Add(norm)) result.Add(exe);
                }
                catch (Exception) { /* Process may exit or deny access during enumeration. */ }
                finally { proc.Dispose(); }
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }
        internal static bool TryMonitorDpi(Rect bounds, out double scaleX, out double scaleY)
        {
            scaleX = 1.0;
            scaleY = 1.0;
            try
            {
                IntPtr hMon = MonitorFromRect(ref bounds, 2);
                if (hMon == IntPtr.Zero) return false;
                uint dx, dy;
                if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx > 0 && dy > 0)
                {
                    scaleX = dx / 96.0;
                    scaleY = dy / 96.0;
                    return true;
                }
            }
            catch (Exception) { /* Older Windows falls back to HwndSource transform. */ }
            return false;
        }
        internal static void MakePassive(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            SetWindowLong(handle, -20, GetWindowLong(handle,-20) | 0x08000000 | 0x80 | 0x20);
        }
        internal static bool FullScreen(bool enabled)
        {
            return enabled && FullScreen();
        }
        internal static bool FullScreen()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero || IsIconic(hwnd) || !IsWindowVisible(hwnd)) return false;
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == CurrentProcessId) return false;
            Rect client;
            if (!GetClientRect(hwnd, out client)) return false;
            StringBuilder cls = new StringBuilder(128);
            GetClassName(hwnd, cls, cls.Capacity);
            int style = GetWindowLong(hwnd, -16);
            bool zoomed = IsZoomed(hwnd);
            Point origin = new Point();
            if (!ClientToScreen(hwnd, ref origin)) return false;
            var m = new MonitorDetails { Size = Marshal.SizeOf(typeof(MonitorDetails)) };
            if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref m)) return false;
            return IsFullScreenWindow(m.Bounds, origin, client, cls.ToString(), style, zoomed);
        }
        internal static bool IsFullScreenWindow(Rect monitor, Point origin, Rect client, string className, int style, bool zoomed)
        {
            if (className == "Progman" || className == "WorkerW" ||
                className == "Shell_TrayWnd" || className == "Shell_SecondaryTrayWnd" ||
                (className != null && className.StartsWith("Shell_", StringComparison.Ordinal)))
                return false;
            // Standard maximized windows (WS_CAPTION | WS_THICKFRAME) can cover the whole monitor
            // when the taskbar auto-hides; keep them unblocked while preserving borderless/F11 games.
            if (zoomed && (style & 0x00C00000) == 0x00C00000 && (style & 0x00040000) != 0)
                return false;
            return Covers(monitor, origin, client);
        }
        internal static bool Covers(Rect monitor, Point origin, Rect client)
        {
            return origin.X <= monitor.L && origin.Y <= monitor.T &&
                origin.X + client.R >= monitor.R && origin.Y + client.B >= monitor.B;
        }
        internal static int Modifiers()
        {
            return ((GetAsyncKeyState(17) & 0x8000) != 0 ? 1 : 0) |
                   ((GetAsyncKeyState(16) & 0x8000) != 0 ? 2 : 0) |
                   ((GetAsyncKeyState(18) & 0x8000) != 0 ? 4 : 0) |
                   (((GetAsyncKeyState(91) | GetAsyncKeyState(92)) & 0x8000) != 0 ? 8 : 0);
        }
        internal static string KeyName(int key)
        {
            switch(key)
            {
                case 162: return "左 Ctrl"; case 163: return "右 Ctrl";
                case 160: return "左 Shift"; case 161: return "右 Shift";
                case 164: return "左 Alt"; case 165: return "右 Alt";
                case 17: return "任意 Ctrl"; case 16: return "任意 Shift"; case 18: return "任意 Alt";
                case 91: case 92: return "Win";
                case 32: return "空格"; case 13: return "Enter"; case 8: return "退格";
                case 37: return "←"; case 38: return "↑"; case 39: return "→"; case 40: return "↓";
            }
            return key >= 48 && key <= 57 ? ((char)key).ToString() : KeyInterop.KeyFromVirtualKey(key).ToString();
        }
        private static string ModifierName(int key)
        {
            switch(key)
            {
                case 17: return "Ctrl"; case 16: return "Shift"; case 18: return "Alt";
                default: return KeyName(key);
            }
        }
        internal static string ChordName(string value)
        {
            if (String.IsNullOrEmpty(value)) return "";
            string[] parts = value.Split('+');
            return String.Join(" + ", parts.Select((k, i) => {
                int vk = int.Parse(k);
                return i < parts.Length - 1 ? ModifierName(vk) : KeyName(vk);
            }));
        }
        internal static string Hotkey(Preferences prefs)
        {
            if (prefs.Modifiers == 0 && (prefs.Trigger == 17 || prefs.Trigger == 16 || prefs.Trigger == 18))
                return KeyName(prefs.Trigger);
            return ChordName(Keys.Chord(prefs.Modifiers, prefs.Trigger));
        }
        internal static string Mode(Preferences prefs) { return prefs.Mode=="tap" ? "点按" : prefs.Mode=="double" ? "双击" : "按住"; }
    }

    // Hook callbacks run on a dedicated message loop and never perform file I/O or render WPF.
    internal sealed class KeyboardService : IDisposable
    {
        private delegate IntPtr Procedure(int n, IntPtr msg, IntPtr data);
        [DllImport("user32.dll",SetLastError=true)] private static extern IntPtr SetWindowsHookEx(int type, Procedure proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int n, IntPtr msg, IntPtr data);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        private readonly Dispatcher ui;
        private readonly DispatcherTimer fullScreenCheck;
        private readonly Procedure callback;
        private readonly CallEngine engine;
        private readonly Stopwatch stopwatch = Stopwatch.StartNew();
        private readonly Thread worker;
        private readonly KeyReleaseTracker downModifiers = new KeyReleaseTracker();
        private readonly List<int> clearedConsumedKeys = new List<int>();
        private Dispatcher loop;
        private IntPtr hook;
        private int trigger;
        private bool disabled;
        private bool limited;
        private bool modalBlocked;
        private volatile bool pauseInFullScreen;
        private volatile bool cachedFullScreen;
        private volatile HashSet<string> pauseProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private volatile string cachedBlockedProcess = "";
        private int requestedGeneration;
        private int appliedGeneration;
        private int currentStateValue;
        private ListeningState lastState;
        private long lastReportedGapMs;
        private readonly Action<bool,string,bool,Entry> publish;
        internal Action<ListeningState, long> StateChanged;
        private readonly ManualResetEvent ready = new ManualResetEvent(false);
        private readonly uint ownProcessId = (uint)Process.GetCurrentProcess().Id;
        internal string BlockedProcessName { get { return cachedBlockedProcess ?? ""; } }
        internal KeyboardService(Library lib, Action<bool,string,bool,Entry> show, bool initiallyDisabled=false)
        {
            disabled = initiallyDisabled;
            pauseInFullScreen = lib.Settings.PauseInFullScreen;
            pauseProcesses = BuildProcessSet(lib.Settings.PauseProcesses);
            ui = Dispatcher.CurrentDispatcher;
            RefreshFullScreen(this, EventArgs.Empty);
            callback = Handle;
            publish = show;
            engine = new CallEngine(lib);
            trigger = lib.Settings.Trigger;
            lastState = ComputeState();
            currentStateValue = (int)lastState;
            worker = new Thread(Run) { IsBackground=true, Name="HD2Call input" };
            worker.Start();
            ready.WaitOne();
            ready.Dispose();
            if (hook == IntPtr.Zero) throw new InvalidOperationException("无法启用全局呼叫键。请退出 HD2Call 后重试。");
            fullScreenCheck = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromMilliseconds(180) };
            fullScreenCheck.Tick += RefreshFullScreen;
            fullScreenCheck.Start();
        }
        internal ListeningState CurrentState()
        {
            return (ListeningState)Interlocked.CompareExchange(ref currentStateValue, 0, 0);
        }
        private void Run()
        {
            loop = Dispatcher.CurrentDispatcher;
            hook = SetWindowsHookEx(13, callback, GetModuleHandle(null),0);
            ready.Set();
            if (hook == IntPtr.Zero) return;
            DispatcherTimer check = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            check.Tick += delegate { OnTick(); };
            check.Start();
            try { Dispatcher.Run(); }
            finally { check.Stop(); UnhookWindowsHookEx(hook); }
        }
        private void OnTick()
        {
            long now = stopwatch.ElapsedMilliseconds;
            clearedConsumedKeys.Clear();
            engine.Reconcile(now, IsPassthroughKeyDown, clearedConsumedKeys);
            foreach (int key in clearedConsumedKeys) downModifiers.Remove(key);
            downModifiers.Reconcile(now, IsPassthroughKeyDown, engine.IsConsumed);

            bool changed = engine.Changed;
            if ((engine.Active || engine.Waiting) && Blocked())
            {
                changed |= engine.Active;
                engine.Cancel();
            }
            if (changed) Notify();
            PublishStateIfChanged(false);
        }
        private static bool IsPassthroughKeyDown(int key)
        {
            return (Desktop.GetAsyncKeyState(key) & 0x8000) != 0;
        }
        internal static HashSet<string> BuildProcessSet(IEnumerable<string> names)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (names == null) return set;
            foreach (string raw in names)
            {
                string norm = Rules.NormalizeProcessName(raw);
                if (norm.Length > 0) set.Add(norm);
            }
            return set;
        }
        internal static string MatchBlockedProcess(HashSet<string> blacklist, string foregroundProcess)
        {
            if (blacklist == null || blacklist.Count == 0 || String.IsNullOrWhiteSpace(foregroundProcess)) return "";
            string norm = Rules.NormalizeProcessName(foregroundProcess);
            return (norm.Length > 0 && blacklist.Contains(norm)) ? norm : "";
        }
        internal void UpdateBlockedProcess(string foregroundProcess)
        {
            cachedBlockedProcess = MatchBlockedProcess(pauseProcesses, foregroundProcess);
            loop.Invoke(new Action(delegate {
                if ((engine.Active || engine.Waiting) && Blocked())
                {
                    bool changed = engine.Active;
                    engine.Cancel();
                    if (changed) Notify();
                }
                PublishStateIfChanged(false);
            }));
        }
        private void RefreshFullScreen(object sender, EventArgs e)
        {
            cachedFullScreen = pauseInFullScreen && Desktop.FullScreen();
            HashSet<string> blacklist = pauseProcesses;
            cachedBlockedProcess = blacklist.Count == 0 ? "" : MatchBlockedProcess(blacklist, Desktop.ForegroundProcessName());
        }
        internal static bool IsFullScreenBlocked(bool pauseInFullScreen, bool cachedFullScreen)
        {
            return pauseInFullScreen && cachedFullScreen;
        }
        private bool OwnForeground()
        {
            uint pid;
            Desktop.GetWindowThreadProcessId(Desktop.GetForegroundWindow(), out pid);
            return pid == ownProcessId;
        }
        private bool Blocked()
        {
            if (disabled) return true;
            if (limited && !OwnForeground()) return true;
            if (!String.IsNullOrEmpty(cachedBlockedProcess)) return true;
            return IsFullScreenBlocked(pauseInFullScreen, cachedFullScreen);
        }
        internal static bool HandleKeyEvent(CallEngine engine, KeyReleaseTracker downModifiers,
            List<int> clearedConsumedKeys, int key, bool down, long now, bool blocked)
        {
            clearedConsumedKeys.Clear();
            bool eat = engine.Handle(key, down, now, downModifiers.DownKeys, blocked, clearedConsumedKeys);
            foreach (int stale in clearedConsumedKeys) downModifiers.Remove(stale);
            if (Keys.Modifier(key) != 0)
            {
                if (down && !engine.IsRepeatSuppressed(key)) downModifiers.PressKey(key, now);
                else downModifiers.Remove(key);
            }
            return eat;
        }
        internal static ListeningState ComputeListeningState(bool modalBlocked, bool disabled, bool waiting,
            bool limited, string blockedProcess, bool pauseInFullScreen, bool cachedFullScreen)
        {
            if (modalBlocked) return ListeningState.PausedModal;
            if (disabled) return ListeningState.PausedManual;
            if (waiting) return ListeningState.WaitingDouble;
            if (limited) return ListeningState.Practice;
            if (!String.IsNullOrEmpty(blockedProcess)) return ListeningState.PausedProcess;
            if (IsFullScreenBlocked(pauseInFullScreen, cachedFullScreen))
                return ListeningState.PausedFullScreen;
            return ListeningState.Ready;
        }
        private ListeningState ComputeState()
        {
            return ComputeListeningState(modalBlocked, disabled, engine.Waiting, limited,
                cachedBlockedProcess, pauseInFullScreen, cachedFullScreen);
        }
        private void PublishStateIfChanged(bool force)
        {
            ListeningState state = ComputeState();
            long gap = engine.LastTapGapMs;
            Interlocked.Exchange(ref currentStateValue, (int)state);
            if (!force && state == lastState && gap == lastReportedGapMs) return;
            lastState = state;
            lastReportedGapMs = gap;
            int epoch = appliedGeneration;
            Action<ListeningState, long> handler = StateChanged;
            if (handler != null)
                ui.BeginInvoke(new Action(delegate {
                    if (Interlocked.CompareExchange(ref requestedGeneration, 0, 0) == epoch)
                        handler(state, gap);
                }));
        }
        internal void Configure(Library lib, bool pause, bool practice)
        {
            Configure(lib, pause, practice, false);
        }
        internal void Configure(Library lib, bool pause, bool practice, bool modal)
        {
            // Edits publish a fresh library. Pausing and opening dialogs reuse the current one.
            CallIndex current = engine.Index;
            CallIndex next = ReferenceEquals(current.Library, lib) ? current : new CallIndex(lib);
            int nextGen = Interlocked.Increment(ref requestedGeneration);
            HashSet<string> nextProcesses = BuildProcessSet(lib.Settings.PauseProcesses);
            pauseProcesses = nextProcesses;
            cachedFullScreen = lib.Settings.PauseInFullScreen && Desktop.FullScreen();
            cachedBlockedProcess = nextProcesses.Count == 0 ? "" : MatchBlockedProcess(nextProcesses, Desktop.ForegroundProcessName());
            loop.Invoke(new Action(delegate {
                engine.ApplyIndex(next);
                trigger = lib.Settings.Trigger;
                pauseInFullScreen = lib.Settings.PauseInFullScreen;
                disabled = pause || modal;
                modalBlocked = modal;
                limited = practice;
                appliedGeneration = nextGen;
                lastReportedGapMs = 0;
                PublishStateIfChanged(true);
            }));
        }
        private void Notify()
        {
            bool active = engine.Active, wrong = engine.Wrong;
            string code = engine.Code;
            Entry result = engine.Result;
            int epoch = appliedGeneration;
            ui.BeginInvoke(new Action(delegate {
                if (Interlocked.CompareExchange(ref requestedGeneration, 0, 0) == epoch)
                    publish(active, code, wrong, result);
            }));
        }
        private IntPtr Handle(int n, IntPtr msg, IntPtr data)
        {
            if (n >= 0 && (Marshal.ReadInt32(data,8) & 0x10) == 0)
            {
                int key = Marshal.ReadInt32(data);
                bool down = msg.ToInt32() == 0x100 || msg.ToInt32() == 0x104;
                long now = stopwatch.ElapsedMilliseconds;
                bool relevant = Keys.MatchesTrigger(trigger, key) || engine.Active || engine.Waiting;
                bool blocked = disabled || (relevant && Blocked());
                bool eat = HandleKeyEvent(engine, downModifiers, clearedConsumedKeys, key, down, now, blocked);
                if (engine.Changed) Notify();
                if (relevant || engine.Waiting) PublishStateIfChanged(false);
                if (eat) return new IntPtr(1);
            }
            return CallNextHookEx(hook,n,msg,data);
        }
        public void Dispose()
        {
            Interlocked.Increment(ref requestedGeneration);
            fullScreenCheck.Stop();
            fullScreenCheck.Tick -= RefreshFullScreen;
            loop.BeginInvokeShutdown(DispatcherPriority.Send);
            worker.Join(1200);
        }
    }

    internal static class Startup
    {
        private static readonly string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "HD2Call.lnk");
        internal static bool Enabled()
        {
            return File.Exists(Link);
        }
        internal static void Set(bool enabled)
        {
            Set(enabled, Type.GetTypeFromProgID);
        }
        internal static void Set(bool enabled, Func<string, Type> resolveType)
        {
            if (!enabled) { File.Delete(Link);return; }
            Type shellType = resolveType("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("Windows 脚本宿主不可用，无法创建开机自启动快捷方式。");
            Directory.CreateDirectory(Path.GetDirectoryName(Link));
            string program = System.Reflection.Assembly.GetEntryAssembly().Location;
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic shortcut = shell.CreateShortcut(Link);
            shortcut.TargetPath=program;
            shortcut.Arguments="--background";
            shortcut.WorkingDirectory=Path.GetDirectoryName(program);
            shortcut.Description="HD2Call";
            shortcut.Save();
        }
    }

    internal sealed class FoundApp
    {
        public string Name;
        public string Path;
        public string Kind;
    }

    internal static class AppCatalog
    {
        private static List<FoundApp> cachedScan;
        private static readonly object scanLock = new object();
        internal const string AppsFolder = @"shell:AppsFolder\";
        internal static bool Packaged(string target) { return target.StartsWith(AppsFolder,StringComparison.OrdinalIgnoreCase); }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        private struct ShellIconInfo
        {
            public IntPtr Icon;
            public int Index;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string Kind;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int SHParseDisplayName(string source,IntPtr context,out IntPtr pidl,uint flags,IntPtr attributes);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(IntPtr pidl,uint attributes,out ShellIconInfo info,uint size,uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
        internal static System.Windows.Media.ImageSource PackagedIcon(string target)
        {
            IntPtr pidl;
            if(SHParseDisplayName(target,IntPtr.Zero,out pidl,0,IntPtr.Zero)!=0) return null;
            try
            {
                ShellIconInfo info;
                // SHGFI_PIDL | SHGFI_ICON, without relying on a package version or install path.
                if(SHGetFileInfo(pidl,0,out info,(uint)Marshal.SizeOf(typeof(ShellIconInfo)),0x108)==IntPtr.Zero ||
                    info.Icon==IntPtr.Zero) return null;
                try
                {
                    return Imaging.CreateBitmapSourceFromHIcon(info.Icon,Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                }
                finally {DestroyIcon(info.Icon);}
            }
            finally {Marshal.FreeCoTaskMem(pidl);}
        }
        internal static string IconSource(string path)
        {
            if(!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)) return path;
            try
            {
                dynamic wsh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link=wsh.CreateShortcut(path);
                string icon=link.IconLocation;
                int comma=icon.LastIndexOf(',');
                icon=Environment.ExpandEnvironmentVariables((comma>=0?icon.Substring(0,comma):icon).Trim().Trim('"'));
                if(icon.EndsWith(".ico",StringComparison.OrdinalIgnoreCase) && File.Exists(icon)) return icon;
                string exe=link.TargetPath;
                if(String.IsNullOrWhiteSpace(link.Arguments) && exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && File.Exists(exe)) return exe;
            }
            catch(Exception) { /* The shortcut itself can still provide an icon. */ }
            return path;
        }
        internal static List<FoundApp> Scan(bool forceRefresh = false)
        {
            lock (scanLock)
            {
                if (!forceRefresh && cachedScan != null)
                    return new List<FoundApp>(cachedScan);
            }
            Dictionary<string,FoundApp> apps = new Dictionary<string,FoundApp>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var root in new[]{ Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                var pending = new Stack<string>();
                string folder = Environment.GetFolderPath(root);
                if (Directory.Exists(folder)) pending.Push(folder);
                while (pending.Count != 0)
                {
                    DirectoryInfo dir = new DirectoryInfo(pending.Pop());
                    try
                    {
                        foreach (FileInfo file in dir.GetFiles("*.lnk"))
                        {
                            string name = Path.GetFileNameWithoutExtension(file.Name);
                            if (name.Equals("HD2Call",StringComparison.OrdinalIgnoreCase) ||
                                name.IndexOf("uninstall",StringComparison.OrdinalIgnoreCase)>=0 || name.Contains("卸载")) continue;
                            apps[name] = new FoundApp { Name=name, Path=file.FullName, Kind="app" };
                        }
                        foreach (DirectoryInfo sub in dir.GetDirectories())
                            if ((sub.Attributes & FileAttributes.ReparsePoint) == 0) pending.Push(sub.FullName);
                    }
                    catch (IOException) {} catch (UnauthorizedAccessException) {}
                }
            }
            // Add Microsoft Store applications as shell identifiers, without opening any of them.
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic list = shell.NameSpace("shell:AppsFolder");
                if (list != null)
                    foreach (dynamic item in list.Items())
                    {
                        string id = item.Path, name = item.Name;
                        if (!String.IsNullOrWhiteSpace(name) && !String.IsNullOrEmpty(id) && id.Contains("!") &&
                            id.IndexOfAny(new [] {'\\','/',':','"'}) < 0 && !apps.ContainsKey(name))
                            apps.Add(name, new FoundApp {Name=name, Path=AppsFolder + id, Kind="app"});
                    }
            }
            catch (Exception) { /* The start menus are also available without AppsFolder. */ }
            var result = apps.Values.OrderBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            lock (scanLock) { cachedScan = result; }
            return new List<FoundApp>(result);
        }
        internal static string ShortcutPath(string path, out string args)
        {
            args = "";
            if (!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)) return path;
            try
            {
                dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link = wsh.CreateShortcut(path);
                args = link.Arguments;
                return link.TargetPath ?? "";
            }
            catch (Exception) { return path; }
        }
    }
}
