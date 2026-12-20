using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace HD2Call
{
    internal sealed class MainWindow : Window
    {
        internal Action<bool,PracticeSheet> SetDialog;
        internal Action TogglePause;
        internal Action<Library> StoreChanges;
        internal bool CanExit;
        internal Library Data;

        private readonly TextBox search=new TextBox();
        private readonly StackPanel groups=UI.V(),entries=UI.V(),all=UI.V();
        private readonly ContentControl headerIcon=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly TextBlock title=UI.T("全部战备",24,UI.Text,true);
        private readonly TextBlock total=UI.Mono("",11.5,UI.Gold,true);
        private readonly ContentControl headerPrefix=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly ScrollViewer listing;
        private readonly Button status=UI.Btn(null,null,"bare"),hotkey=UI.Btn(null,null,"bare");
        private readonly Button editCategory, maximize;
        private readonly Grid shell;
        private readonly Border countPill;
        private readonly Border dropOverlay;
        private readonly Border toastPill;
        private readonly Border toastDot = UI.Dot(UI.Mint, 6);
        private readonly TextBlock toastText = UI.T("", 12, UI.Text, true);
        private readonly DispatcherTimer toastTimer;
        private readonly Dictionary<string, Border> brokenPills = new Dictionary<string, Border>(StringComparer.Ordinal);
        private readonly HashSet<string> brokenIds = new HashSet<string>(StringComparer.Ordinal);
        private int pathCheckGen;
        private string selected;
        private bool rendered;
        private int columns;
        private double captionBudget=420;
        private ListeningState listeningState=ListeningState.Ready;

        internal bool InDialog {get;private set;}

        internal MainWindow(Library lib)
        {
            Data=lib;
            UI.WindowBase(this,"HD2Call",1100,696,true);
            MinWidth=Math.Min(890,SystemParameters.WorkArea.Width);
            MinHeight=Math.Min(510,SystemParameters.WorkArea.Height);
            if(SystemParameters.WorkArea.Height<750) Height=SystemParameters.WorkArea.Height-28;
            RestoreWindowBounds();

            columns=Width>=1020?2:1;
            title.FontWeight=FontWeights.Bold;

            // Sidebar (216 DIP)
            var brandName=UI.T("HD2Call",19,UI.Text,true);
            var brandSub=UI.Margin(UI.T("战备指令启动器",11.5,UI.Muted),0,1);
            var brand=UI.H(new Image {Source=Mark.Logo(true),Width=34,Height=34}, UI.Margin(UI.V(brandName,brandSub),11));
            var logo=UI.Box(UI.Margin(brand,18,0,14,0),"Transparent",0);
            UI.Drag(logo,this,true);

            var addGroup=UI.IconBtn("plus","添加分类",delegate {EditGroup(null);},14,UI.Sub);
            addGroup.Width=26; addGroup.Height=26;
            var catCaption=UI.Row(new double[]{-1,0},UI.T("我的分类",11.5,UI.Muted,true),addGroup);
            var navigation=UI.Scroll(UI.Margin(UI.V(all,UI.Margin(UI.Divider(UI.Line),6,12,6,10),UI.Margin(catCaption,8,0,2,6),groups),12,2,10));

            var practice=Nav("play","呼叫练习",null,false,Practice);
            var settings=Nav("settings","设置",null,false,Preferences);

            hotkey.Height=66; hotkey.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            hotkey.Click+=delegate {Preferences();};
            hotkey.ToolTip="点击修改呼叫方式与快捷键";
            var bottom=UI.V(practice,settings,UI.Margin(UI.Divider(UI.Line),6,10,6,10),UI.Margin(hotkey,0,0,0,14));

            var sidebar=UI.Box(UI.Rows(new double[]{80,-1,0},logo,navigation,UI.Margin(bottom,12,0,12,0)),UI.Sidebar,0);
            sidebar.BorderBrush=UI.B(UI.Line); sidebar.BorderThickness=new Thickness(0,0,1,0);

            // Top Window Bar (44 DIP)
            status.Height=28; status.Padding=new Thickness(0);
            status.Click+=delegate {
                if((listeningState==ListeningState.Ready || listeningState==ListeningState.PausedManual) && TogglePause!=null)
                    TogglePause();
            };
            var min=UI.IconBtn("min","最小化",delegate { WindowState=WindowState.Minimized; },13,UI.Sub);
            maximize=UI.IconBtn("max","最大化",SwitchSize,12,UI.Sub);
            var close=UI.IconBtn("close","关闭到托盘",Close,14,UI.Sub);
            close.Tag="close";
            min.Width=maximize.Width=close.Width=40;
            min.Height=maximize.Height=close.Height=32;
            var sep=new Border {Width=1,Height=14,Background=UI.B(UI.Line)};
            var bar=UI.Row(new double[]{-1,0},null,UI.H(status,UI.Margin(sep,10,0,6),min,maximize,close));
            bar.Background=Brushes.Transparent;
            UI.Drag(bar,this,true);

            // Command Bar
            editCategory=UI.IconBtn("edit","编辑当前分类",delegate {EditGroup(selected);},15,UI.Sub);
            editCategory.Width=28; editCategory.Height=28;
            countPill=UI.Pill(UI.Margin(total,8,2,8,2),UI.Gold,26,64,9);
            var captionBlock=UI.Row(new double[]{0,-1,0,0,0},
                headerIcon, title, UI.Margin(countPill,9,2,0,0), UI.Margin(headerPrefix,10,2,0,0), UI.Margin(editCategory,4,2));
            captionBlock.HorizontalAlignment=HorizontalAlignment.Left;

            var searchField=UI.Search(search,"搜索战备","Ctrl+F");
            searchField.MinWidth=160; searchField.MaxWidth=280; searchField.Width=240;
            searchField.HorizontalAlignment=HorizontalAlignment.Right;
            search.ToolTip="搜索名称、描述、路径或方向指令\n方向搜索支持空格与混合箭头，例如：w d ↓";
            searchField.ToolTip=search.ToolTip;
            var scan=UI.ButtonIcon("scan","扫描应用",Choose);
            var add=UI.ButtonIcon("plus","添加战备",delegate {Edit(null,null);},true);
            var tools=UI.Row(new double[]{-1,0,0,0},captionBlock,searchField,UI.Margin(scan,8),UI.Margin(add,8));
            tools.SizeChanged+=delegate {
                double avail=tools.ActualWidth;
                double target=Math.Max(160,Math.Min(280,160+Math.Max(0,avail-620)*0.55));
                searchField.Width=target;
                captionBudget=avail - target - 230;
                UpdateHeaderPrefixVisibility(captionBudget);
            };

            // Scrollable Card Canvas
            entries.Margin=new Thickness(0,0,10,14);
            listing=UI.Scroll(entries);
            listing.SizeChanged+=OnListingSizeChanged;

            // Bottom Legend / Status Bar (34 DIP)
            var legend=UI.H(
                UI.Keycap('W',KeycapState.Prefix,19), UI.Margin(UI.T("分类前缀",12,UI.Muted),7),
                UI.Margin(UI.Keycap('D',KeycapState.Idle,19),16), UI.Margin(UI.T("后续指令",12,UI.Muted),7));
            var tipRight=UI.T("双击卡片编辑 · 点击 ▶ 测试运行",12,UI.Muted);
            var tips=UI.Rows(new double[]{1,-1},UI.Divider(UI.Line),UI.Row(new double[]{-1,0},legend,UI.Margin(tipRight,0,0,10)));

            var content=UI.Margin(UI.Rows(new double[]{44,12,-1,34},tools,null,listing,tips),24,6,14,0);
            var workspace=UI.Rows(new double[]{44,-1},UI.Margin(bar,0,0,6,0),content);

            toastTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(2200) };
            toastTimer.Tick+=delegate { toastTimer.Stop(); HideToast(); };
            toastPill=UI.BoxBrush(UI.Margin(UI.H(toastDot,UI.Margin(toastText,7,0,0,0)),12,6,14,6),
                UI.Alpha("#141920",240),16,UI.Alpha(UI.LineStrong,200));
            toastPill.HorizontalAlignment=HorizontalAlignment.Center;
            toastPill.VerticalAlignment=VerticalAlignment.Bottom;
            toastPill.Margin=new Thickness(0,0,0,44);
            toastPill.IsHitTestVisible=false;
            toastPill.Opacity=0;
            toastPill.Visibility=Visibility.Collapsed;

            var dropBox=UI.BoxBrush(
                UI.Center(UI.V(
                    UI.Center(UI.Glyph("plus",28,UI.GoldLight,2.0)),
                    UI.Margin(UI.Center(UI.T("松开以添加为战备",15,UI.Text,true)),0,10),
                    UI.Margin(UI.Center(UI.T("支持 .exe、.lnk、文件或文件夹",12,UI.Sub)),0,4))),
                UI.Alpha("#0E131B",222),10,UI.Alpha(UI.Gold,180));
            dropBox.BorderThickness=new Thickness(1.5);
            dropBox.Margin=new Thickness(18,48,18,18);
            dropOverlay=new Border { Child=dropBox, Visibility=Visibility.Collapsed, IsHitTestVisible=false };

            var workspaceHost=new Grid();
            workspaceHost.Children.Add(workspace);
            workspaceHost.Children.Add(toastPill);
            workspaceHost.Children.Add(dropOverlay);

            shell=UI.Row(new double[]{216,-1},sidebar,workspaceHost);
            Content=UI.Box(shell,UI.Base,0,UI.LineStrong);

            AllowDrop=true;
            DragEnter+=OnWindowDragOver;
            DragOver+=OnWindowDragOver;
            DragLeave+=delegate(object sender,DragEventArgs e) {
                if(!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                Point p=e.GetPosition(this);
                if(p.X<=1 || p.Y<=1 || p.X>=ActualWidth-1 || p.Y>=ActualHeight-1)
                    dropOverlay.Visibility=Visibility.Collapsed;
            };
            Drop+=OnWindowDrop;

            search.TextChanged+=delegate { RenderList(true,false); };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control) { search.Focus(); search.SelectAll(); e.Handled=true; return; }
                if(e.Key==Key.Escape && search.IsKeyboardFocusWithin) { search.Clear(); Keyboard.ClearFocus(); e.Handled=true; return; }
                if(InDialog) return;
                if(e.Key==Key.N && Keyboard.Modifiers==ModifierKeys.Control) { e.Handled=true; Edit(null,null); }
                else if(e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control) { e.Handled=true; Preferences(); }
                else if(e.Key==Key.P && Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)) { e.Handled=true; OpenPractice(); }
            };
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args) {
                PersistWindowBounds();
                if(!CanExit) { args.Cancel=true;Hide(); }
            };
            StateChanged+=delegate {
                shell.Margin=new Thickness(WindowState==WindowState.Maximized?7:0);
                maximize.Content=UI.Glyph(WindowState==WindowState.Maximized?"restore":"max",12,UI.Sub);
                maximize.ToolTip=WindowState==WindowState.Maximized?"还原":"最大化";
            };
            ContentRendered+=delegate { rendered=true; UI.SlideIn(content,0,7,175,0.74); };
            SetPaused(false);
            RenderPage();
        }

        private void RestoreWindowBounds()
        {
            Preferences s=Data.Settings;
            if(s.WindowWidth.HasValue && s.WindowHeight.HasValue &&
               !Double.IsNaN(s.WindowWidth.Value) && !Double.IsNaN(s.WindowHeight.Value))
            {
                double w=Math.Max(MinWidth,Math.Min(s.WindowWidth.Value,SystemParameters.WorkArea.Width));
                double h=Math.Max(MinHeight,Math.Min(s.WindowHeight.Value,SystemParameters.WorkArea.Height));
                if(s.WindowLeft.HasValue && s.WindowTop.HasValue &&
                   !Double.IsNaN(s.WindowLeft.Value) && !Double.IsNaN(s.WindowTop.Value))
                {
                    Rect saved=new Rect(s.WindowLeft.Value,s.WindowTop.Value,w,h);
                    Rect screen=new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,
                        SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight);
                    saved.Intersect(screen);
                    if(!saved.IsEmpty && saved.Width>=200 && saved.Height>=150)
                    {
                        WindowStartupLocation=WindowStartupLocation.Manual;
                        Width=w; Height=h;
                        Left=s.WindowLeft.Value; Top=s.WindowTop.Value;
                    }
                }
                else
                {
                    Width=w; Height=h;
                }
            }
            if(s.WindowMaximized) WindowState=WindowState.Maximized;
        }

        private void PersistWindowBounds()
        {
            if(!rendered || !IsVisible || StoreChanges==null) return;
            Rect bounds=WindowState==WindowState.Normal?new Rect(Left,Top,ActualWidth,ActualHeight):RestoreBounds;
            if(bounds.IsEmpty || bounds.Width<200 || bounds.Height<150) return;
            Rect screen=new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight);
            Rect visible=bounds;
            visible.Intersect(screen);
            if(visible.IsEmpty || visible.Width<200 || visible.Height<150) return;
            bool max=WindowState==WindowState.Maximized;
            Preferences s=Data.Settings;
            bool changed=!s.WindowWidth.HasValue || Math.Abs(s.WindowWidth.Value-bounds.Width)>1 ||
                !s.WindowHeight.HasValue || Math.Abs(s.WindowHeight.Value-bounds.Height)>1 ||
                !s.WindowLeft.HasValue || Math.Abs(s.WindowLeft.Value-bounds.Left)>1 ||
                !s.WindowTop.HasValue || Math.Abs(s.WindowTop.Value-bounds.Top)>1 ||
                s.WindowMaximized!=max;
            if(!changed) return;
            try
            {
                var copy=Data.Copy();
                copy.Settings.WindowWidth=Math.Round(bounds.Width);
                copy.Settings.WindowHeight=Math.Round(bounds.Height);
                copy.Settings.WindowLeft=Math.Round(bounds.Left);
                copy.Settings.WindowTop=Math.Round(bounds.Top);
                copy.Settings.WindowMaximized=max;
                StoreChanges(copy);
                Data=copy;
            }
            catch(Exception) { /* Never block closing/hiding on bounds persistence. */ }
        }

        private void OnWindowDragOver(object sender,DragEventArgs e)
        {
            if(!InDialog && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(paths!=null && paths.Length>0 && (File.Exists(paths[0]) || Directory.Exists(paths[0])))
                {
                    e.Effects=DragDropEffects.Copy;
                    dropOverlay.Visibility=Visibility.Visible;
                    e.Handled=true;
                    return;
                }
            }
            e.Effects=DragDropEffects.None;
            dropOverlay.Visibility=Visibility.Collapsed;
            e.Handled=true;
        }

        private void OnWindowDrop(object sender,DragEventArgs e)
        {
            dropOverlay.Visibility=Visibility.Collapsed;
            if(InDialog || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null || paths.Length==0) return;
            string p=paths[0];
            if(!File.Exists(p) && !Directory.Exists(p)) return;
            string kind=Directory.Exists(p)?"folder"
                :new[]{".exe",".lnk"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase)?"app"
                :"file";
            string label=kind=="folder"?new DirectoryInfo(p).Name:Path.GetFileNameWithoutExtension(p);
            e.Handled=true;
            Edit(null,new FoundApp { Name=label, Path=p, Kind=kind });
        }

        internal void ShowToast(string text,string toneHex=UI.Mint)
        {
            toastText.Text=text;
            toastDot.Background=UI.B(toneHex);
            toastPill.BorderBrush=UI.Alpha(toneHex,110);
            toastPill.Visibility=Visibility.Visible;
            toastPill.BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(140)));
            toastTimer.Stop();
            toastTimer.Start();
        }

        private void HideToast()
        {
            var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(180));
            fade.Completed+=delegate { if(toastPill.Opacity<=0.01) toastPill.Visibility=Visibility.Collapsed; };
            toastPill.BeginAnimation(OpacityProperty,fade);
        }

        private static MenuItem MakeMenuItem(string text,string glyph,Action click,bool enabled=true,bool danger=false)
        {
            var mi=new MenuItem { Header=text, IsEnabled=enabled };
            if(!String.IsNullOrEmpty(glyph))
                mi.Icon=UI.Glyph(glyph,13.5,danger?UI.Red:UI.Sub,1.85);
            if(danger) mi.Tag="danger";
            if(click!=null) mi.Click+=delegate { click(); };
            return mi;
        }

        private void ScheduleBrokenPathCheck()
        {
            int gen=++pathCheckGen;
            var snapshot=Data.Entries.Select(e=>new { e.Id, e.Kind, e.Target, e.IconPath }).ToList();
            ThreadPool.QueueUserWorkItem(delegate {
                var bad=new HashSet<string>(StringComparer.Ordinal);
                foreach(var s in snapshot)
                {
                    bool missing=false;
                    try
                    {
                        if(s.Kind=="folder") missing=String.IsNullOrWhiteSpace(s.Target) || !Directory.Exists(s.Target);
                        else if(s.Kind=="file") missing=String.IsNullOrWhiteSpace(s.Target) || !File.Exists(s.Target);
                        else if(s.Kind=="app" && !AppCatalog.Packaged(s.Target ?? ""))
                            missing=String.IsNullOrWhiteSpace(s.Target) || !File.Exists(s.Target);
                        if(!missing && !String.IsNullOrWhiteSpace(s.IconPath) && !File.Exists(s.IconPath))
                            missing=true;
                    }
                    catch(Exception) { missing=true; }
                    if(missing) bad.Add(s.Id);
                }
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                    if(gen!=pathCheckGen) return;
                    brokenIds.Clear();
                    foreach(string id in bad) brokenIds.Add(id);
                    foreach(var pair in brokenPills)
                        pair.Value.Visibility=brokenIds.Contains(pair.Key)?Visibility.Visible:Visibility.Collapsed;
                }));
            });
        }

        private void OnListingSizeChanged(object sender,SizeChangedEventArgs e)
        {
            double width=listing.ViewportWidth>0?listing.ViewportWidth:listing.ActualWidth;
            if(width<=0) return;
            int next=columns;
            if(columns==1 && width>=772) next=2;
            else if(columns==2 && width<752) next=1;
            if(next!=columns)
            {
                columns=next;
                RenderList(false);
            }
        }

        internal void SetPaused(bool value)
        {
            SetListeningState(value?ListeningState.PausedManual:ListeningState.Ready);
        }

        internal void SetListeningState(ListeningState state)
        {
            listeningState=state;
            string tone,text,ink,tip;
            bool interactive=false;
            bool showHalo=false;
            switch(state)
            {
                case ListeningState.WaitingDouble:
                    tone=UI.Gold; ink=UI.GoldLight; text="已收到首次按键";
                    tip="等待第二次触发按键确认呼叫";
                    break;
                case ListeningState.PausedFullScreen:
                    tone=UI.Amber; ink=UI.Amber; text="全屏应用中已暂停";
                    tip="检测到全屏应用，已自动暂停全局呼叫";
                    break;
                case ListeningState.PausedModal:
                    tone=UI.Muted; ink=UI.Sub; text="编辑期间已暂停";
                    tip="编辑窗口打开期间暂不响应全局呼叫";
                    break;
                case ListeningState.Practice:
                    tone=UI.Gold; ink=UI.GoldLight; text="练习模式中";
                    tip="当前按键仅用于呼叫练习";
                    break;
                case ListeningState.PausedManual:
                    tone=UI.Amber; ink=UI.Amber; text="呼叫已暂停";
                    tip="点击恢复全局呼叫";
                    interactive=true;
                    break;
                default:
                    tone=UI.Mint; ink="#C8EFE0"; text="呼叫已就绪";
                    tip="点击暂停全局呼叫";
                    interactive=true;
                    showHalo=true;
                    break;
            }
            var dot=new Border {
                Width=7, Height=7, CornerRadius=new CornerRadius(7),
                Background=UI.B(tone), VerticalAlignment=VerticalAlignment.Center,
                HorizontalAlignment=HorizontalAlignment.Center
            };
            var beacon=new Grid { Width=12, Height=12, VerticalAlignment=VerticalAlignment.Center };
            if(showHalo)
            {
                beacon.Children.Add(new Border {
                    Width=12, Height=12, CornerRadius=new CornerRadius(12),
                    Background=UI.Alpha(tone,68),
                    VerticalAlignment=VerticalAlignment.Center,
                    HorizontalAlignment=HorizontalAlignment.Center
                });
            }
            beacon.Children.Add(dot);
            var pill=UI.Pill(
                UI.Margin(UI.H(beacon, UI.Margin(UI.T(text,12,ink,true),6)),10,3.5,11,3.5),
                tone, 22, 68, 12);
            if(rendered) UI.Pop(pill,0.94,125);
            status.Content=pill;
            status.ToolTip=tip;
            status.Cursor=interactive?Cursors.Hand:Cursors.Arrow;
            AutomationProperties.SetName(status,text);
        }

        private void SwitchSize() {WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}

        private static void BorderTo(Border border,string hex,int ms=115)
        {
            var scb=border.BorderBrush as SolidColorBrush;
            if(scb==null || scb.IsFrozen)
            {
                Color start=scb!=null?scb.Color:Colors.Transparent;
                scb=new SolidColorBrush(start);
                border.BorderBrush=scb;
            }
            scb.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(UI.C(hex),TimeSpan.FromMilliseconds(ms)));
        }

        private static StackPanel PrefixSequence(string prefix,double size,double gap=3)
        {
            var h=UI.H();
            for(int i=0;i<prefix.Length;i++)
                h.Children.Add(UI.Margin(UI.Keycap(prefix[i],KeycapState.Prefix,size),0,0,i==prefix.Length-1?0:gap));
            return h;
        }

        private static StackPanel CardSequence(string code,int prefixLength)
        {
            var h=UI.H();
            for(int i=0;i<code.Length;i++)
            {
                KeycapState st=i<prefixLength?KeycapState.Prefix:KeycapState.Idle;
                h.Children.Add(UI.Margin(UI.Keycap(code[i],st,24),0,0,i==code.Length-1?0:4));
            }
            return h;
        }

        private Button Nav(string symbol,string label,int? count,bool active,Action click,string color=null,string prefix=null)
        {
            string accentColor=color??UI.Gold;
            string ink=active?UI.Text:UI.Sub;
            var text=UI.T(label,13.5,ink,active);
            var icon=UI.Glyph(symbol,16,active?accentColor:(color??UI.Muted),1.85);
            icon.HorizontalAlignment=HorizontalAlignment.Left;

            bool wrappedPrefix=prefix!=null && prefix.Length>3;
            FrameworkElement inlineExtra=null;
            FrameworkElement belowExtra=null;
            if(count.HasValue)
            {
                inlineExtra=UI.BoxBrush(UI.Margin(UI.Mono(count.Value.ToString(),11,active?UI.Gold:UI.Muted,true),7,1,7,1.5),
                    active?UI.Alpha(UI.Gold,28):UI.B("#181C20"),8);
                inlineExtra.VerticalAlignment=VerticalAlignment.Center;
            }
            if(prefix!=null)
            {
                if(prefix=="")
                    inlineExtra=UI.Pill(UI.Margin(UI.T("待设",10.5,UI.Red,true),6,1,6,1.5),UI.Red,24,68,5);
                else if(prefix.Length<=3)
                    inlineExtra=PrefixSequence(prefix,18,2.5);
                else
                    belowExtra=UI.Margin(PrefixSequence(prefix,17,2.5),0,5,0,0);
            }

            var bar=new Border {
                Width=3, Height=wrappedPrefix?30:18, CornerRadius=new CornerRadius(1.5),
                Background=active?UI.B(accentColor):Brushes.Transparent,
                VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(0,0,8,0)
            };

            UIElement labelBlock=belowExtra==null?(UIElement)UI.Margin(text,0,0,6):UI.V(text,belowExtra);
            if(inlineExtra!=null) inlineExtra.VerticalAlignment=wrappedPrefix?VerticalAlignment.Top:VerticalAlignment.Center;
            var grid=UI.Row(new double[]{11,24,-1,0},bar,icon,labelBlock,inlineExtra);
            if(wrappedPrefix) icon.VerticalAlignment=VerticalAlignment.Top;
            if(wrappedPrefix) icon.Margin=new Thickness(0,2,0,0);

            var bgHost=UI.Box(UI.Margin(grid,4,wrappedPrefix?7:0,9,wrappedPrefix?7:0),active?UI.PanelHover:"Transparent",7);
            var btn=UI.Btn(bgHost,click,"bare");
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.Padding=new Thickness(0);
            btn.Height=wrappedPrefix?Double.NaN:38;
            if(wrappedPrefix) btn.MinHeight=56;
            btn.Margin=new Thickness(0,1.5,0,1.5);
            if(active && rendered) UI.GrowY(bar,140);
            btn.MouseEnter+=delegate { if(!active) UI.BgTo(bgHost,UI.Panel,105); };
            btn.MouseLeave+=delegate { if(!active) UI.BgTo(bgHost,"#0016191D",130); };
            AutomationProperties.SetName(btn,label);
            return btn;
        }

        private void SelectGroup(string id)
        {
            selected=id;
            if(search.Text!="") search.Clear();
            RenderPage();
        }

        private void RenderPage()
        {
            Category group=Data.Groups.FirstOrDefault(g=>g.Id==selected);
            if(group==null) selected=null;
            title.Text=group==null?"全部战备":group.Name;
            title.ToolTip=title.Text;
            if(group!=null)
            {
                var badge=UI.BoxBrush(UI.Glyph("folder",16,group.Color,1.9),UI.Alpha(group.Color,28),8,UI.Alpha(group.Color,72));
                badge.Width=badge.Height=30;
                headerIcon.Content=UI.Margin(badge,0,1,10,0);
                double pSize=group.Prefix.Length>4?17:19;
                double pGap=group.Prefix.Length>4?2.5:3;
                headerPrefix.Content=Data.HasUsablePrefix(group)
                    ? (object)PrefixSequence(group.Prefix,pSize,pGap)
                    : UI.Pill(UI.Margin(UI.T("未设前缀",11,UI.Red,true),7,2,7,2),UI.Red,24,68,6);
                if(rendered) { UI.Pop(badge,0.88,135); UI.SlideIn(title,5,0,140,0.72); }
            }
            else
            {
                headerIcon.Content=null;
                headerPrefix.Content=null;
                if(rendered) UI.SlideIn(title,-5,0,140,0.72);
            }
            editCategory.Visibility=group==null?Visibility.Collapsed:Visibility.Visible;
            UpdateHeaderPrefixVisibility(captionBudget);

            all.Children.Clear();
            all.Children.Add(Nav("all","全部战备",Data.Entries.Count,group==null,delegate {SelectGroup(null);}));

            groups.Children.Clear();
            for(int gi=0;gi<Data.Groups.Count;gi++)
            {
                var g=Data.Groups[gi];
                int groupIndex=gi;
                var b=Nav("folder",g.Name,null,selected==g.Id,delegate {SelectGroup(g.Id);},g.Color,Data.HasUsablePrefix(g)?g.Prefix:"");
                string prefixLabel=Data.HasUsablePrefix(g)?Keys.Arrows(g.Prefix):"未设前缀";
                b.ToolTip=g.Name+"  "+prefixLabel+"  ·  "+Data.Entries.Count(e=>e.Group==g.Id)+" 项\n右键打开菜单";
                var cm=new ContextMenu();
                cm.Items.Add(MakeMenuItem("编辑分类","edit",delegate { EditGroup(g.Id); }));
                cm.Items.Add(MakeMenuItem("在此分类添加战备","plus",delegate { Edit(null,null,g.Id); }));
                cm.Items.Add(new Separator());
                cm.Items.Add(MakeMenuItem("上移分类","up",delegate {
                    var copy=Data.Copy();
                    if(copy.MoveGroup(g.Id,-1) && Save(copy,selected)) ShowToast("已上移「"+g.Name+"」");
                },groupIndex>0));
                cm.Items.Add(MakeMenuItem("下移分类","down",delegate {
                    var copy=Data.Copy();
                    if(copy.MoveGroup(g.Id,1) && Save(copy,selected)) ShowToast("已下移「"+g.Name+"」");
                },groupIndex<Data.Groups.Count-1));
                b.ContextMenu=cm;
                groups.Children.Add(b);
            }

            var key=UI.MiniKeycap(Desktop.Hotkey(Data.Settings),11,UI.Text);
            key.HorizontalAlignment=HorizontalAlignment.Right;
            var chev=UI.Glyph("chevron",13,UI.Muted);
            var topLine=UI.Row(new double[]{-1,0},
                UI.H(UI.Glyph("keys",13.5,UI.Muted),UI.Margin(UI.T("呼叫快捷键",11.5,UI.Muted,true),6)),
                chev);
            var bottomLine=UI.Row(new double[]{0,-1},
                UI.Margin(UI.T(Desktop.Mode(Data.Settings),12.5,UI.Sub,true),0,0,8), key);
            var card=UI.Box(UI.Margin(UI.V(topLine,UI.Margin(bottomLine,0,8)),11,9,10,9),
                UI.Panel, 8, UI.Line);
            card.MouseEnter+=delegate { UI.BgTo(card,UI.PanelHover,115); BorderTo(card,UI.LineStrong,115); UI.NudgeX(chev,3,120); };
            card.MouseLeave+=delegate { UI.BgTo(card,UI.Panel,140); BorderTo(card,UI.Line,140); UI.NudgeX(chev,0,140); };
            hotkey.Content=card;

            RenderList(true,true);
            ScheduleBrokenPathCheck();
        }

        private static string Subtitle(Entry item)
        {
            if(!String.IsNullOrEmpty(item.Note)) return item.Note;
            string kind=Rules.KindNames[Array.IndexOf(Rules.Kinds,item.Kind)];
            if(item.Kind=="keys") return "快捷键 · "+Desktop.ChordName(item.Target);
            if(item.Kind=="system")
            {
                string desc=Actions.Description(item);
                return String.Equals(item.Name.Trim(),desc,StringComparison.CurrentCultureIgnoreCase)
                    ? "系统控制" : "系统控制 · "+desc;
            }
            if(item.Kind=="web")
            {
                Uri uri;
                if(Uri.TryCreate(item.Target,UriKind.Absolute,out uri) && !String.IsNullOrEmpty(uri.Host))
                    return "网页 · "+uri.Host;
                return "网页 · "+item.Target;
            }
            if(item.Kind=="app" && AppCatalog.Packaged(item.Target)) return "Windows 应用";
            if(item.Kind=="folder") return "文件夹 · "+item.Target;
            string file=Path.GetFileName(item.Target);
            return String.IsNullOrEmpty(file) ? kind : kind+" · "+file;
        }

        private static bool EntryMatchesQuery(Category group,Entry e,string q,string directionQuery)
        {
            if(q=="") return true;
            string extra=e.Kind=="keys"?Desktop.ChordName(e.Target):e.Kind=="system"?Actions.Description(e):"";
            string gName=group!=null?group.Name:"";
            return String.Join(" ",e.Name,e.Note,gName,e.Code,Keys.Arrows(e.Code),e.Target,extra)
                .IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0 ||
                (directionQuery!="" && e.Code.Contains(directionQuery));
        }

        private void RenderList(bool resetScroll,bool animate=false)
        {
            string q=search.Text.Trim();
            string directionQuery=Rules.DirectionQuery(q);
            entries.Children.Clear();
            brokenPills.Clear();
            if(resetScroll) listing.ScrollToTop();

            int totalCount=0;
            int sectionIndex=0;
            foreach(Category group in Data.Groups.Where(g=>selected==null || g.Id==selected))
            {
                var matched=Data.Entries.Where(e=>e.Group==group.Id && EntryMatchesQuery(group,e,q,directionQuery)).ToList();
                if(matched.Count==0) continue;

                if(selected==null)
                {
                    var accentBar=new Border {
                        Width=3, Height=14, CornerRadius=new CornerRadius(1.5),
                        Background=UI.B(group.Color), VerticalAlignment=VerticalAlignment.Center
                    };
                    var sectionName=UI.T(group.Name,14.5,UI.Text,true);
                    sectionName.FontWeight=FontWeights.Bold;
                    var secCount=UI.Box(UI.Margin(UI.Mono(matched.Count.ToString(),11,UI.Muted,true),6,0.5,6,1),"#181C20",7);
                    FrameworkElement secPrefix=Data.HasUsablePrefix(group)
                        ? (FrameworkElement)PrefixSequence(group.Prefix,19,3)
                        : UI.Pill(UI.Margin(UI.T("未设前缀",10.5,UI.Red,true),6,1,6,1.5),UI.Red,24,68,5);
                    var headRow=UI.Row(new double[]{0,0,0,0,-1},
                        accentBar,
                        UI.Margin(sectionName,8,0,0),
                        UI.Margin(secCount,8,1,0,0),
                        UI.Margin(secPrefix,10,0,12,0),
                        UI.Divider(UI.Line));
                    headRow.Height=30;
                    entries.Children.Add(UI.Margin(headRow,0,sectionIndex==0?2:16,0,6));
                }

                var grid=BuildCardGrid(group,matched);
                entries.Children.Add(grid);
                totalCount+=matched.Count;
                sectionIndex++;
            }

            if(totalCount==0)
            {
                int otherMatches=0;
                if(selected!=null && q!="")
                {
                    otherMatches=Data.Entries.Count(e=>e.Group!=selected &&
                        EntryMatchesQuery(Data.Groups.FirstOrDefault(g=>g.Id==e.Group),e,q,directionQuery));
                }
                string headline=q==""?"这个分类还没有战备":"没有找到匹配的战备";
                string desc=q==""
                    ?"添加一个常用软件、网页或快捷操作，用方向键秒开"
                    :otherMatches>0
                        ?"当前分类未匹配，但其他分类中有 "+otherMatches+" 项匹配"
                        :"试试搜索名称、路径，或带空格、混合的 WASD 与方向箭头（如 w ↓ s）";
                var btnRow=UI.H();
                if(q=="")
                    btnRow.Children.Add(UI.Btn("添加战备",delegate {Edit(null,null);},"primary"));
                else if(otherMatches>0)
                {
                    btnRow.Children.Add(UI.Btn("在全部战备中搜索",delegate { selected=null; RenderPage(); },"primary"));
                    btnRow.Children.Add(UI.Margin(UI.Btn("清空搜索",delegate { search.Clear(); },"normal"),10));
                }
                else
                    btnRow.Children.Add(UI.Btn("清空搜索",delegate { search.Clear(); },"normal"));

                var emblem=UI.BoxBrush(UI.Glyph(q==""?"folder":"search",24,UI.Gold,1.8),UI.Alpha(UI.Gold,22),30,UI.Alpha(UI.Gold,54));
                emblem.Width=emblem.Height=60;
                var empty=UI.V(
                    UI.Center(emblem),
                    UI.Margin(UI.Center(UI.T(headline,15,UI.Text,true)),0,14),
                    UI.Margin(UI.Center(UI.T(desc,12.5,UI.Muted)),0,6),
                    UI.Margin(UI.Center(btnRow),0,16));
                entries.Children.Add(UI.Margin(empty,0,60));
            }

            total.Text=totalCount.ToString();
            if(rendered && resetScroll && animate) UI.SlideIn(entries,0,5,140,0.62);
        }

        private Grid BuildCardGrid(Category group,List<Entry> items)
        {
            int cols=Math.Max(1,columns);
            int rowCount=(items.Count+cols-1)/cols;
            var grid=new Grid();
            if(cols==2)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(12) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            }
            else
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            }
            for(int r=0;r<rowCount;r++)
                grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });

            for(int i=0;i<items.Count;i++)
            {
                int r=i/cols;
                int c=cols==2?(i%2)*2:0;
                var card=BuildCard(group,items[i]);
                card.Margin=new Thickness(0,0,0,r==rowCount-1?0:8);
                Grid.SetRow(card,r);
                Grid.SetColumn(card,c);
                grid.Children.Add(card);
            }
            return grid;
        }

        private Border BuildCard(Category group,Entry item)
        {
            // Row 1: full-width icon + name + optional broken-path badge + subtitle (never squeezed by hover actions)
            var nameText=UI.T(item.Name,14.5,UI.Text,true);
            var brokenPill=UI.Pill(UI.Margin(UI.T("路径失效",10,UI.Amber,true),6,1,6,1.5),UI.Amber,30,100,4);
            brokenPill.ToolTip="目标路径或自定义图标文件不存在，请编辑修正";
            brokenPill.Visibility=brokenIds.Contains(item.Id)?Visibility.Visible:Visibility.Collapsed;
            brokenPills[item.Id]=brokenPill;
            var nameRow=UI.Row(new double[]{-1,0},nameText,UI.Margin(brokenPill,7,0,0,0));
            var subText=UI.Margin(UI.T(Subtitle(item),12,UI.Muted),0,1);
            var textBlock=UI.V(nameRow,subText);
            textBlock.VerticalAlignment=VerticalAlignment.Center;
            var topRow=UI.Row(new double[]{34,-1},UI.EntryIcon(item,34),UI.Margin(textBlock,11,0,0));
            topRow.ToolTip=item.Name+"  ·  "+Rules.KindNames[Array.IndexOf(Rules.Kinds,item.Kind)]+"\n"+Actions.Description(item)+
                (String.IsNullOrEmpty(item.Note)?"":"\n"+item.Note);

            // Row 2: full direction keycaps (left) + always-reserved 96 DIP action zone (right)
            var seqView=new Viewbox {
                StretchDirection=StretchDirection.DownOnly,
                Stretch=Stretch.Uniform,
                HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Center,
                Child=CardSequence(item.Code,group.Prefix.Length)
            };
            seqView.ToolTip=Keys.Arrows(item.Code)+"   ·   "+item.Code;

            var run=UI.IconBtn("run","立即运行 "+item.Name,null,13,UI.Sub);
            run.Click+=delegate { UI.Pop(run,0.82,120); LaunchItem(item); };
            run.MouseEnter+=delegate { run.Content=UI.Glyph("run",13,UI.Mint); };
            run.MouseLeave+=delegate { run.Content=UI.Glyph("run",13,UI.Sub); };

            var edit=UI.IconBtn("edit","编辑 "+item.Name,delegate {Edit(item,null);},14,UI.Sub);
            edit.MouseEnter+=delegate { edit.Content=UI.Glyph("edit",14,UI.Gold); };
            edit.MouseLeave+=delegate { edit.Content=UI.Glyph("edit",14,UI.Sub); };

            var remove=UI.IconBtn("trash","删除 "+item.Name,delegate {Delete(item);},14,UI.Sub);
            remove.MouseEnter+=delegate { remove.Content=UI.Glyph("trash",14,UI.Red); };
            remove.MouseLeave+=delegate { remove.Content=UI.Glyph("trash",14,UI.Sub); };

            run.Width=edit.Width=remove.Width=28;
            run.Height=edit.Height=remove.Height=28;

            var actions=new StackPanel {
                Orientation=Orientation.Horizontal,
                HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Center,
                Width=96,
                Opacity=0.60,
                Background=Brushes.Transparent
            };
            actions.Children.Add(run);
            actions.Children.Add(UI.Margin(edit,6));
            actions.Children.Add(UI.Margin(remove,6));
            actions.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ClickCount==2) e.Handled=true;
            };

            var bottomRow=UI.Row(new double[]{-1,96},UI.Margin(seqView,0,0,8),actions);
            bottomRow.Height=28;
            bottomRow.VerticalAlignment=VerticalAlignment.Bottom;

            var body=UI.Rows(new double[]{36,-1},topRow,bottomRow);
            var card=UI.Box(body,UI.Panel,7,UI.Line);
            card.Height=84;
            card.Padding=new Thickness(12,7,10,6);
            card.Cursor=Cursors.Arrow;

            var groupItems=Data.Entries.Where(e=>e.Group==group.Id).ToList();
            int posInGroup=groupItems.FindIndex(e=>e.Id==item.Id);
            var cardMenu=new ContextMenu();
            cardMenu.Items.Add(MakeMenuItem("立即运行","run",delegate { LaunchItem(item); }));
            cardMenu.Items.Add(MakeMenuItem("编辑战备","edit",delegate { Edit(item,null); }));
            cardMenu.Items.Add(new Separator());
            cardMenu.Items.Add(MakeMenuItem("上移","up",delegate {
                var copy=Data.Copy();
                if(copy.MoveEntry(item.Id,-1) && Save(copy,selected)) ShowToast("已上移「"+item.Name+"」");
            },posInGroup>0));
            cardMenu.Items.Add(MakeMenuItem("下移","down",delegate {
                var copy=Data.Copy();
                if(copy.MoveEntry(item.Id,1) && Save(copy,selected)) ShowToast("已下移「"+item.Name+"」");
            },posInGroup>=0 && posInGroup<groupItems.Count-1));
            var otherGroups=Data.Groups.Where(g=>g.Id!=group.Id).ToList();
            if(otherGroups.Count>0)
            {
                var moveSub=MakeMenuItem("移动到分类","move",null);
                foreach(var targetGroup in otherGroups)
                {
                    Category dest=targetGroup;
                    moveSub.Items.Add(MakeMenuItem(dest.Name,"folder",delegate { MoveEntryToGroup(item,group,dest); }));
                }
                cardMenu.Items.Add(moveSub);
            }
            cardMenu.Items.Add(new Separator());
            cardMenu.Items.Add(MakeMenuItem("删除战备","trash",delegate { Delete(item); },true,true));
            card.ContextMenu=cardMenu;

            Action highlightOn=delegate {
                UI.BgTo(card,UI.PanelHover,110);
                BorderTo(card,UI.LineStrong,110);
                UI.FadeTo(actions,1.0,110);
            };
            Action highlightOff=delegate {
                if(card.IsMouseOver || card.IsKeyboardFocusWithin) return;
                UI.BgTo(card,UI.Panel,140);
                BorderTo(card,UI.Line,140);
                UI.FadeTo(actions,0.60,140);
            };
            card.MouseEnter+=delegate { highlightOn(); };
            card.MouseLeave+=delegate { highlightOff(); };
            card.GotKeyboardFocus+=delegate { highlightOn(); };
            card.LostKeyboardFocus+=delegate { highlightOff(); };
            card.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ClickCount==2) { e.Handled=true; Edit(item,null); }
            };
            return card;
        }

        private void UpdateHeaderPrefixVisibility(double captionBudget)
        {
            Category group=Data.Groups.FirstOrDefault(g=>g.Id==selected);
            if(group==null) { headerPrefix.Visibility=Visibility.Collapsed; return; }
            double prefixNeed=Data.HasUsablePrefix(group) ? group.Prefix.Length*23 + 14 : 68;
            // Ensure category name and edit button always remain clearly visible on narrow (890 DIP) windows.
            headerPrefix.Visibility=(captionBudget - prefixNeed) >= 135 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MoveEntryToGroup(Entry item,Category src,Category dest)
        {
            var copy=Data.Copy();
            Entry moving=copy.Entries.FirstOrDefault(e=>e.Id==item.Id);
            Category destCopy=copy.Groups.FirstOrDefault(g=>g.Id==dest.Id);
            if(moving==null || destCopy==null) return;
            string suffix=moving.Code.Length>=src.Prefix.Length?moving.Code.Substring(src.Prefix.Length):"";
            if(copy.HasUsablePrefix(destCopy) && suffix.Length>0 &&
               Rules.CheckCode(copy.Entries,moving.Id,destCopy.Prefix+suffix,destCopy.Prefix)==null)
            {
                moving.Group=destCopy.Id;
                moving.Code=destCopy.Prefix+suffix;
                if(Save(copy,selected)) ShowToast("已移至「"+destCopy.Name+"」");
                return;
            }
            moving.Group=destCopy.Id;
            moving.Code=destCopy.Prefix+suffix;
            var sheet=new Editor(copy,destCopy.Id,moving);
            if(Dialog(sheet) && Save(copy,selected==null?null:sheet.Result.Group))
            {
                var actual=copy.Groups.First(g=>g.Id==sheet.Result.Group);
                ShowToast(actual.Id==src.Id ? "已更新「"+sheet.Result.Name+"」" : "已移至「"+actual.Name+"」");
            }
        }

        private void LaunchItem(Entry item)
        {
            bool accepted=Actions.Run(item,delegate(string error) {
                Dialog(new NoticeSheet("执行失败",error,"知道了",true));
            }, delegate { return IsLoaded && !InDialog; });
            string toast = FormatLaunchToast(item, accepted);
            if (toast != null) ShowToast(toast);
        }

        internal static string FormatLaunchToast(Entry item, bool started)
        {
            if (!started) return null;
            return (item.Kind == "keys" ? "已安排发送：" : "已运行：") + item.Name;
        }

        private bool Dialog(Window w)
        {
            w.Owner=this;
            InDialog=true;
            try
            {
                if(SetDialog!=null) SetDialog(true,w as PracticeSheet);
                return w.ShowDialog()==true;
            }
            finally
            {
                InDialog=false;
                if(SetDialog!=null) SetDialog(false,null);
            }
        }

        private bool Save(Library updated,string group)
        {
            try
            {
                Rules.Validate(updated);
                if(StoreChanges!=null) StoreChanges(updated);
                Data=updated;
                SelectGroup(group);
                return true;
            }
            catch(Exception ex) { Dialog(new NoticeSheet("保存失败",ex.Message,"知道了",true)); return false; }
        }

        private void Edit(Entry item,FoundApp found,string defaultGroup=null)
        {
            var copy=Data.Copy();
            var sheet=new Editor(copy,defaultGroup??selected,item==null?null:copy.Entries.First(e=>e.Id==item.Id),found);
            if(Dialog(sheet)) Save(copy,selected==null?null:sheet.Result.Group);
        }

        private void Delete(Entry item)
        {
            if(!Dialog(new ConfirmSheet("删除战备","从 HD2Call 移除「"+item.Name+"」？原文件将保留。","删除"))) return;
            var copy=Data.Copy(); copy.Entries.RemoveAll(e=>e.Id==item.Id);Save(copy,selected);
        }

        private void EditGroup(string id)
        {
            var copy=Data.Copy();
            var editor=new GroupEditor(copy,copy.Groups.FirstOrDefault(g=>g.Id==id));
            if(Dialog(editor)) Save(copy,editor.Group.Id);
        }

        private void Choose()
        {
            var chooser=new ScanSheet(Data);
            if(Dialog(chooser)) Edit(null,chooser.Selection);
        }

        internal void Preferences()
        {
            if(InDialog) return;
            var copy=Data.Copy();
            if(Dialog(new SettingsSheet(copy.Settings))) Save(copy,selected);
        }

        internal void OpenPractice()
        {
            if(InDialog) return;
            Dialog(new PracticeSheet(Data.Settings,Data));
        }

        private void Practice()
        {
            OpenPractice();
        }
    }
}
