using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

[assembly: AssemblyTitle("HD2Call")]
[assembly: AssemblyProduct("HD2Call")]
[assembly: AssemblyDescription("WASD 方向指令启动器")]
[assembly: AssemblyCompany("HD2Call")]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]

namespace HD2Call
{
    internal sealed class Program : Application
    {
        private Library data;
        private KeyboardService input;
        private MainWindow main;
        private Overlay overlay;
        private Forms.NotifyIcon tray;
        private Forms.ContextMenuStrip trayMenu;
        private Forms.ToolStripMenuItem pause;
        private bool paused;
        private PracticeSheet practice;
        private RegisteredWaitHandle onAnother;
        private int configVersion;
        private bool exiting;
        private readonly string dataPath;
        internal Program(string path,bool startPaused=false)
        {
            dataPath=path;
            paused=startPaused;
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            UI.Initialize(this);
        }
        [STAThread]
        private static int Main(string[] args)
        {
            bool first;
            using(var handle=new Mutex(true,@"Local\HD2Call.Main.B1F033A8",out first))
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\HD2Call.Show.B1F033A8"))
            {
                if(!first) { if(!args.Contains("--background")) show.Set();return 0; }
                try
                {
                    var app=new Program(Store.FileName);
                    app.onAnother=ThreadPool.RegisterWaitForSingleObject(show,delegate(object state,bool timeout) {
                        if(!app.exiting) app.Dispatcher.BeginInvoke(new Action(app.Reveal));
                    },null,-1,false);
                    return app.Run();
                }
                catch(Exception ex)
                {
                    MessageBox.Show(ex.Message,"HD2Call",MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                }
                finally {handle.ReleaseMutex();}
            }
        }
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            string recovery;
            try
            {
                data=Store.LoadOrCreate(dataPath,out recovery);
            }
            catch(Exception ex)
            {
                var notice=new NoticeSheet("无法加载配置","为保留原有内容，已停止启动。\n"+dataPath+"\n"+ex.Message,"退出",true)
                    { WindowStartupLocation=WindowStartupLocation.CenterScreen };
                notice.ShowDialog();
                Shutdown(1);return;
            }
            if(recovery!=null)
            {
                var notice=new NoticeSheet("已恢复备份配置",recovery,"知道了",false)
                    { WindowStartupLocation=WindowStartupLocation.CenterScreen };
                notice.ShowDialog();
            }
            data.Settings.AutoStart=HD2Call.Startup.Enabled();
            UI.ApplyGlassPreset(data.Settings.GlassPreset,this);
            main=new MainWindow(data);
            MainWindow=main;
            overlay=new Overlay();
            main.SetDialog=delegate(bool modal,PracticeSheet sheet) {
                practice=sheet;
                Configure(modal && sheet==null);
            };
            main.TogglePause=Toggle;
            main.StoreChanges=Persist;
            main.BlockedProcessProvider=delegate { return input!=null ? input.BlockedProcessName : ""; };
            SetupTray();
            input=new KeyboardService(data,Display,paused);
            input.StateChanged=OnListeningStateChanged;
            if(paused) {main.SetPaused(true);pause.Text="恢复呼叫";}
            ListeningState initial=input.CurrentState();
            UpdateTrayText(initial);
            main.SetListeningState(initial);
            if(!e.Args.Contains("--background")) Reveal();
        }
        private void UpdateTrayText(ListeningState state)
        {
            if(tray==null) return;
            switch(state)
            {
                case ListeningState.PausedManual: tray.Text="HD2Call · 已暂停"; break;
                case ListeningState.PausedFullScreen: tray.Text="HD2Call · 全屏暂避"; break;
                case ListeningState.PausedProcess: tray.Text="HD2Call · 特定应用暂避"; break;
                case ListeningState.PausedModal: tray.Text="HD2Call · 编辑中暂停"; break;
                case ListeningState.Practice: tray.Text="HD2Call · 练习模式"; break;
                case ListeningState.WaitingDouble: tray.Text="HD2Call · 等待第二次双击"; break;
                default: tray.Text="HD2Call · 就绪"; break;
            }
        }
        private void OnListeningStateChanged(ListeningState state,long gapMs)
        {
            if(exiting) return;
            UpdateTrayText(state);
            if(main!=null) main.SetListeningState(state);
            if(practice!=null) practice.SetDiagnostic(state,gapMs);
        }
        private sealed class ThemedColorTable : Forms.ProfessionalColorTable
        {
            private static System.Drawing.Color Bg { get { return UI.IsLightGlass ? System.Drawing.Color.FromArgb(246,248,251) : System.Drawing.Color.FromArgb(21,23,28); } }
            private static System.Drawing.Color Hover { get { return UI.IsLightGlass ? System.Drawing.Color.FromArgb(228,233,241) : System.Drawing.Color.FromArgb(38,41,49); } }
            private static System.Drawing.Color Edge { get { return UI.IsLightGlass ? System.Drawing.Color.FromArgb(208,213,222) : System.Drawing.Color.FromArgb(48,51,60); } }
            private static System.Drawing.Color Sep { get { return UI.IsLightGlass ? System.Drawing.Color.FromArgb(220,224,232) : System.Drawing.Color.FromArgb(36,39,46); } }
            public override System.Drawing.Color ToolStripDropDownBackground { get { return Bg; } }
            public override System.Drawing.Color MenuBorder { get { return Edge; } }
            public override System.Drawing.Color MenuItemBorder { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelected { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelectedGradientBegin { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelectedGradientEnd { get { return Hover; } }
            public override System.Drawing.Color MenuItemPressedGradientBegin { get { return Hover; } }
            public override System.Drawing.Color MenuItemPressedGradientEnd { get { return Hover; } }
            public override System.Drawing.Color ImageMarginGradientBegin { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientMiddle { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientEnd { get { return Bg; } }
            public override System.Drawing.Color SeparatorDark { get { return Sep; } }
            public override System.Drawing.Color SeparatorLight { get { return Bg; } }
        }
        private sealed class ThemedMenuRenderer : Forms.ToolStripProfessionalRenderer
        {
            internal ThemedMenuRenderer() : base(new ThemedColorTable()) { RoundedEdges=false; }
            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor=e.Item.Enabled
                    ?(UI.IsLightGlass?System.Drawing.Color.FromArgb(20,23,29):System.Drawing.Color.FromArgb(242,244,248))
                    :(UI.IsLightGlass?System.Drawing.Color.FromArgb(142,150,164):System.Drawing.Color.FromArgb(107,115,128));
                base.OnRenderItemText(e);
            }
            protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
            {
                int y=e.Item.Height/2;
                var col=UI.IsLightGlass?System.Drawing.Color.FromArgb(220,224,232):System.Drawing.Color.FromArgb(36,39,46);
                using(var pen=new System.Drawing.Pen(col))
                    e.Graphics.DrawLine(pen,12,y,e.Item.Width-12,y);
            }
        }
        private void RefreshTrayTheme()
        {
            if(trayMenu==null) return;
            trayMenu.BackColor=UI.IsLightGlass?System.Drawing.Color.FromArgb(246,248,251):System.Drawing.Color.FromArgb(21,23,28);
            trayMenu.ForeColor=UI.IsLightGlass?System.Drawing.Color.FromArgb(20,23,29):System.Drawing.Color.FromArgb(242,244,248);
        }
        private void SetupTray()
        {
            trayMenu=new Forms.ContextMenuStrip {
                Renderer=new ThemedMenuRenderer(),
                ShowImageMargin=false,
                Padding=new Forms.Padding(4)
            };
            RefreshTrayTheme();
            trayMenu.Opening+=delegate { RefreshTrayTheme(); };
            var openItem=new Forms.ToolStripMenuItem("打开 HD2Call",null,delegate { Reveal(); });
            pause=new Forms.ToolStripMenuItem("暂停呼叫",null,delegate { Toggle(); });
            var practiceItem=new Forms.ToolStripMenuItem("呼叫练习",null,delegate { Reveal(); main.OpenPractice(); });
            var settingsItem=new Forms.ToolStripMenuItem("设置",null,delegate { Reveal(); main.Preferences(); });
            var quitItem=new Forms.ToolStripMenuItem("退出",null,delegate { Quit(); });
            foreach(var item in new[] { openItem, pause, practiceItem, settingsItem, quitItem })
                item.Padding=new Forms.Padding(8,5,12,5);
            trayMenu.Items.Add(openItem);
            trayMenu.Items.Add(pause);
            trayMenu.Items.Add(practiceItem);
            trayMenu.Items.Add(settingsItem);
            trayMenu.Items.Add(new Forms.ToolStripSeparator());
            trayMenu.Items.Add(quitItem);
            tray=new Forms.NotifyIcon { Text="HD2Call",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                ContextMenuStrip=trayMenu,Visible=true };
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) {if(e.Button==Forms.MouseButtons.Left) Reveal();};
        }
        private void Reveal()
        {
            if(exiting || main==null || main.InDialog) return;
            if(!main.IsVisible) main.Show();
            if(main.WindowState==WindowState.Minimized) main.WindowState=WindowState.Normal;
            main.Activate();
        }
        private void Toggle()
        {
            paused=!paused;
            pause.Text=paused?"恢复呼叫":"暂停呼叫";
            main.SetPaused(paused);
            Configure(main.InDialog && practice==null);
        }
        private void Configure(bool modal)
        {
            configVersion++;
            overlay.Dismiss("none");
            input.Configure(data,paused && practice==null,practice!=null,modal);
        }
        private void Persist(Library next)
        {
            bool before=data.Settings.AutoStart;
            bool changed=before!=next.Settings.AutoStart;
            if(changed) HD2Call.Startup.Set(next.Settings.AutoStart);
            try {Store.Save(dataPath,next);}
            catch {if(changed) HD2Call.Startup.Set(before);throw;}
            data=next;
            if(!String.Equals(UI.CurrentGlassPreset,Rules.NormalizeGlassPreset(data.Settings.GlassPreset),StringComparison.Ordinal))
                UI.ApplyGlassPreset(data.Settings.GlassPreset,this);
            RefreshTrayTheme();
            Configure(main.InDialog && practice==null);
        }
        private bool CanExecuteNow()
        {
            return !exiting && practice==null && !paused && !main.InDialog &&
                (!data.Settings.PauseInFullScreen || !Desktop.FullScreen()) &&
                (input==null || String.IsNullOrEmpty(input.BlockedProcessName));
        }
        private void Display(bool active,string code,bool wrong,Entry match)
        {
            if(exiting) return;
            if(practice!=null)
            {
                practice.State(active,code,wrong,match,data.SelectedGroup(code));
                if(active) {overlay.Present(data,code,wrong,true);return;}
                if(match!=null) overlay.Confirm(data,match,true);
                else overlay.Dismiss(data.Settings.Animation);
                return;
            }
            if(active) {overlay.Present(data,code,wrong,false);return;}
            bool canExecute = match!=null && CanExecuteNow();
            if(canExecute)
            {
                int version = configVersion;
                bool accepted = Actions.Run(match,data,delegate(string error) {
                    if(!exiting) tray.ShowBalloonTip(4000,"HD2Call",error,Forms.ToolTipIcon.Warning);
                },delegate { return version==configVersion && CanExecuteNow(); },true);
                if (version!=configVersion || exiting) return;
                if (accepted) overlay.Confirm(data,match,false);
                else overlay.Dismiss(data.Settings.Animation);
            }
            else
            {
                overlay.Dismiss(data.Settings.Animation);
            }
        }
        private void Quit()
        {
            if(exiting) return;
            main.CanExit=true;
            Shutdown();
        }
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            if(main!=null) main.CanExit=true;
            base.OnSessionEnding(e);
        }
        protected override void OnExit(ExitEventArgs e)
        {
            exiting=true;
            if(onAnother!=null) onAnother.Unregister(null);
            if(input!=null) input.Dispose();
            if(tray!=null) {tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Icon.Dispose();tray.Dispose();}
            base.OnExit(e);
        }
    }
}
