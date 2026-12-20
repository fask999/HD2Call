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
[assembly: AssemblyVersion("1.3.4.0")]
[assembly: AssemblyFileVersion("1.3.4.0")]

namespace HD2Call
{
    internal sealed class Program : Application
    {
        private Library data;
        private KeyboardService input;
        private MainWindow main;
        private Overlay overlay;
        private Forms.NotifyIcon tray;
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
            main=new MainWindow(data);
            MainWindow=main;
            overlay=new Overlay();
            main.SetDialog=delegate(bool modal,PracticeSheet sheet) {
                practice=sheet;
                Configure(modal && sheet==null);
            };
            main.TogglePause=Toggle;
            main.StoreChanges=Persist;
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
        private sealed class DarkColorTable : Forms.ProfessionalColorTable
        {
            private static readonly System.Drawing.Color Bg=System.Drawing.Color.FromArgb(20,24,29);
            private static readonly System.Drawing.Color Hover=System.Drawing.Color.FromArgb(30,40,54);
            private static readonly System.Drawing.Color Edge=System.Drawing.Color.FromArgb(54,62,74);
            private static readonly System.Drawing.Color Sep=System.Drawing.Color.FromArgb(37,42,51);
            public override System.Drawing.Color ToolStripDropDownBackground { get { return Bg; } }
            public override System.Drawing.Color MenuBorder { get { return Edge; } }
            public override System.Drawing.Color MenuItemBorder { get { return System.Drawing.Color.FromArgb(62,88,125); } }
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
        private sealed class DarkMenuRenderer : Forms.ToolStripProfessionalRenderer
        {
            internal DarkMenuRenderer() : base(new DarkColorTable()) { RoundedEdges=false; }
            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor=e.Item.Enabled
                    ?System.Drawing.Color.FromArgb(236,239,244)
                    :System.Drawing.Color.FromArgb(130,140,155);
                base.OnRenderItemText(e);
            }
            protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
            {
                int y=e.Item.Height/2;
                using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(37,42,51)))
                    e.Graphics.DrawLine(pen,12,y,e.Item.Width-12,y);
            }
        }
        private void SetupTray()
        {
            var menu=new Forms.ContextMenuStrip {
                Renderer=new DarkMenuRenderer(),
                BackColor=System.Drawing.Color.FromArgb(20,24,29),
                ForeColor=System.Drawing.Color.FromArgb(236,239,244),
                ShowImageMargin=false,
                Padding=new Forms.Padding(4)
            };
            var openItem=new Forms.ToolStripMenuItem("打开 HD2Call",null,delegate { Reveal(); });
            pause=new Forms.ToolStripMenuItem("暂停呼叫",null,delegate { Toggle(); });
            var practiceItem=new Forms.ToolStripMenuItem("呼叫练习",null,delegate { Reveal(); main.OpenPractice(); });
            var settingsItem=new Forms.ToolStripMenuItem("设置",null,delegate { Reveal(); main.Preferences(); });
            var quitItem=new Forms.ToolStripMenuItem("退出",null,delegate { Quit(); });
            foreach(var item in new[] { openItem, pause, practiceItem, settingsItem, quitItem })
                item.Padding=new Forms.Padding(8,5,12,5);
            menu.Items.Add(openItem);
            menu.Items.Add(pause);
            menu.Items.Add(practiceItem);
            menu.Items.Add(settingsItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(quitItem);
            tray=new Forms.NotifyIcon { Text="HD2Call",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                ContextMenuStrip=menu,Visible=true };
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
            Configure(main.InDialog && practice==null);
        }
        private bool CanExecuteNow()
        {
            return !exiting && practice==null && !paused && !main.InDialog &&
                (!data.Settings.PauseInFullScreen || !Desktop.FullScreen());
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
                bool accepted = Actions.Run(match,delegate(string error) {
                    if(!exiting) tray.ShowBalloonTip(4000,"HD2Call",error,Forms.ToolTipIcon.Warning);
                },delegate { return version==configVersion && CanExecuteNow(); });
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
