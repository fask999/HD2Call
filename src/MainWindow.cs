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
        private const string EntryDragFormat = "HD2Call.EntryId";
        private const string GroupDragFormat = "HD2Call.GroupId";

        internal Action<bool,PracticeSheet> SetDialog;
        internal Action TogglePause;
        internal Action<Library> StoreChanges;
        internal Func<string> BlockedProcessProvider;
        internal bool CanExit;
        internal Library Data;

        private readonly TextBox search=new TextBox();
        private readonly StackPanel groups=UI.V(),entries=UI.V(),all=UI.V();
        private readonly ContentControl headerIcon=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly TextBlock title=UI.T("全部战备",21,UI.Palette.InkText,true);
        private readonly TextBlock total=UI.T("",13,UI.Palette.InkMuted,false);
        private readonly ContentControl headerPrefix=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly ScrollViewer listing;
        private readonly Button status=UI.Btn(null,null,"bare"),hotkey=UI.Btn(null,null,"bare");
        private readonly Button addGroup, editCategory, minBtn, maximize, closeBtn;
        private readonly TextBlock brandName, catCaptionText;
        private readonly Border catDivider, bottomDivider, chromeSep;
        private readonly ContentControl searchHost=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly ContentControl scanBtnHost=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly ContentControl addBtnHost=new ContentControl { VerticalAlignment=VerticalAlignment.Center };
        private readonly ContentControl practiceHost=new ContentControl();
        private readonly ContentControl settingsHost=new ContentControl();
        private readonly ContentControl specularHost=new ContentControl { IsHitTestVisible=false, VerticalAlignment=VerticalAlignment.Top };
        private readonly Grid shell;
        private readonly Border rootBorder, sidebar, workspaceHost;
        private readonly Border dropOverlay, dropBox;
        private readonly Border toastPill;
        private readonly Border toastDot = UI.Dot(UI.Palette.InkMint, 5.5);
        private readonly TextBlock toastText = UI.T("", 12, UI.Palette.InkText, false);
        private readonly DispatcherTimer toastTimer;
        private readonly Dictionary<string, FrameworkElement> brokenPills = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
        private readonly HashSet<string> brokenIds = new HashSet<string>(StringComparer.Ordinal);
        private Border statusWrap;
        private bool statusInteractive;
        private bool hasBackdrop = true;
        private bool dropVisible;
        private int pathCheckGen;
        private string selected;
        private bool rendered;
        private int columns;
        private double captionBudget=420;
        private ListeningState listeningState=ListeningState.Ready;
        private Point? dragStartPoint;
        private string dragEntryId;
        private string dragGroupId;

        internal bool InDialog {get;private set;}

        internal MainWindow(Library lib)
        {
            Data=lib;
            GlassPalette p=UI.Palette;
            UI.WindowBase(this,"HD2Call",1080,680,true,ApplyBackdropState);
            MinWidth=Math.Min(890,SystemParameters.WorkArea.Width);
            MinHeight=Math.Min(510,SystemParameters.WorkArea.Height);
            if(SystemParameters.WorkArea.Height<750) Height=SystemParameters.WorkArea.Height-28;
            RestoreWindowBounds();

            columns=Width>=1000?2:1;

            // Sidebar (212 DIP)
            brandName=UI.T("HD2Call",15,p.InkText,true);
            var brand=UI.H(new Image {Source=Mark.Logo(true),Width=20,Height=20}, UI.Margin(brandName,9));
            var logo=new Border { Child=UI.Margin(brand,16,0,12,0), Background=Brushes.Transparent };
            UI.Drag(logo,this,true);

            addGroup=UI.IconBtn("plus","添加分类",delegate {EditGroup(null);},13,p.InkMuted);
            addGroup.Width=24; addGroup.Height=24;
            catCaptionText=UI.T("分类",11,p.InkMuted,false);
            var catCaption=UI.Row(new double[]{-1,0},catCaptionText,addGroup);
            catDivider=UI.Divider(p.BorderSoft);
            var navigation=UI.Scroll(UI.Margin(UI.V(all,UI.Margin(catDivider,8,10,8,10),UI.Margin(catCaption,10,0,4,5),groups),10,0,10));

            practiceHost.Content=Nav("play","呼叫练习",null,false,Practice);
            settingsHost.Content=Nav("settings","设置",null,false,Preferences);

            hotkey.Height=34; hotkey.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            hotkey.Click+=delegate {Preferences();};
            hotkey.ToolTip="点击修改呼叫方式与快捷键";
            bottomDivider=UI.Divider(p.BorderSoft);
            var bottom=UI.V(practiceHost,settingsHost,UI.Margin(bottomDivider,8,8,8,8),UI.Margin(hotkey,0,0,0,12));

            sidebar=new Border {
                Child=UI.Rows(new double[]{52,-1,0},logo,navigation,UI.Margin(bottom,10,0,10,0)),
                Background=UI.B(p.GlassSidebar),
                BorderBrush=UI.B(p.BorderHairline),
                BorderThickness=new Thickness(0,0,1,0),
                CornerRadius=new CornerRadius(UI.WindowCornerRadius,0,0,UI.WindowCornerRadius),
                SnapsToDevicePixels=true
            };

            // Top Window Bar (38 DIP)
            status.Height=24; status.Padding=new Thickness(0);
            status.Click+=delegate {
                if((listeningState==ListeningState.Ready || listeningState==ListeningState.PausedManual) && TogglePause!=null)
                    TogglePause();
            };
            status.MouseEnter+=delegate {
                if(statusInteractive && statusWrap!=null)
                    statusWrap.Background=UI.B(UI.Palette.SurfaceStatusHover);
            };
            status.MouseLeave+=delegate {
                if(statusInteractive && statusWrap!=null)
                    statusWrap.Background=Brushes.Transparent;
            };
            minBtn=UI.IconBtn("min","最小化",delegate { WindowState=WindowState.Minimized; },11.5,p.InkMuted);
            maximize=UI.IconBtn("max","最大化",SwitchSize,11,p.InkMuted);
            closeBtn=UI.IconBtn("close","关闭到托盘",Close,12.5,p.InkMuted);
            closeBtn.Tag="close";
            minBtn.Width=maximize.Width=closeBtn.Width=36;
            minBtn.Height=maximize.Height=closeBtn.Height=26;
            chromeSep=new Border {Width=1,Height=12,Background=UI.B(p.BorderHairline)};
            var bar=UI.Row(new double[]{-1,0},null,UI.H(status,UI.Margin(chromeSep,8,0,6),minBtn,maximize,closeBtn));
            bar.Background=Brushes.Transparent;
            UI.Drag(bar,this,true);

            // Command Header Row
            editCategory=UI.IconBtn("edit","编辑当前分类",delegate {EditGroup(selected);},13.5,p.InkMuted);
            editCategory.Width=26; editCategory.Height=26;
            var captionBlock=UI.Row(new double[]{0,-1,0,0,0},
                headerIcon, title, UI.Margin(total,9,2,0,0), UI.Margin(headerPrefix,12,2,0,0), UI.Margin(editCategory,6,1,0,0));
            captionBlock.HorizontalAlignment=HorizontalAlignment.Left;

            search.ToolTip="搜索名称、描述、路径或方向指令\n方向搜索支持空格与混合箭头，例如：w d ↓";
            BuildHeaderActionControls();
            searchHost.MinWidth=160; searchHost.MaxWidth=260; searchHost.Width=220;
            searchHost.HorizontalAlignment=HorizontalAlignment.Right;
            searchHost.ToolTip=search.ToolTip;
            var tools=UI.Row(new double[]{-1,0,0,0},captionBlock,searchHost,UI.Margin(scanBtnHost,8),UI.Margin(addBtnHost,8));
            tools.SizeChanged+=delegate {
                double avail=tools.ActualWidth;
                double target=Math.Max(160,Math.Min(260,160+Math.Max(0,avail-620)*0.5));
                searchHost.Width=target;
                captionBudget=avail - target - 230;
                UpdateHeaderPrefixVisibility(captionBudget);
            };

            // Scrollable Card Canvas
            entries.Margin=new Thickness(0,0,10,18);
            listing=UI.Scroll(entries);
            listing.SizeChanged+=OnListingSizeChanged;

            var content=UI.Margin(UI.Rows(new double[]{40,14,-1},tools,null,listing),24,6,14,4);
            var workspace=UI.Rows(new double[]{38,-1},UI.Margin(bar,0,0,8,0),content);

            toastTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(2100) };
            toastTimer.Tick+=delegate { toastTimer.Stop(); HideToast(); };
            toastPill=UI.BoxBrush(UI.Margin(UI.H(toastDot,UI.Margin(toastText,7,0,0,0)),12,5.5,14,5.5),
                UI.B(p.SurfaceToast),14,UI.B(p.BorderOverlay));
            toastPill.HorizontalAlignment=HorizontalAlignment.Center;
            toastPill.VerticalAlignment=VerticalAlignment.Bottom;
            toastPill.Margin=new Thickness(0,0,0,22);
            toastPill.IsHitTestVisible=false;
            toastPill.Opacity=0;
            toastPill.Visibility=Visibility.Collapsed;

            dropBox=UI.BoxBrush(null,UI.B(p.SurfaceDrop),10,UI.B(p.BorderDrop));
            dropBox.BorderThickness=new Thickness(1);
            dropBox.Margin=new Thickness(18,44,18,18);
            RebuildDropBoxContent();
            dropOverlay=new Border { Child=dropBox, Opacity=0, Visibility=Visibility.Collapsed, IsHitTestVisible=false };

            specularHost.Content=UI.SpecularTopLine(16,p);
            var workspaceLayer=new Grid();
            workspaceLayer.Children.Add(specularHost);
            workspaceLayer.Children.Add(workspace);
            workspaceLayer.Children.Add(toastPill);
            workspaceLayer.Children.Add(dropOverlay);

            workspaceHost=new Border {
                Child=workspaceLayer,
                Background=UI.Grad(p.GlassBaseTop,p.GlassBaseBottom),
                CornerRadius=new CornerRadius(0,UI.WindowCornerRadius,UI.WindowCornerRadius,0),
                SnapsToDevicePixels=true
            };

            shell=UI.Row(new double[]{212,-1},sidebar,workspaceHost);
            rootBorder=new Border {
                Child=shell,
                Background=Brushes.Transparent,
                BorderBrush=UI.B(p.BorderWindow),
                BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(UI.WindowCornerRadius),
                SnapsToDevicePixels=true
            };
            Content=rootBorder;

            AllowDrop=true;
            DragEnter+=OnWindowDragOver;
            DragOver+=OnWindowDragOver;
            DragLeave+=delegate(object sender,DragEventArgs e) {
                if(!e.Data.GetDataPresent(DataFormats.FileDrop) || IsInternalDrag(e.Data)) return;
                Point pt=e.GetPosition(this);
                if(pt.X<=1 || pt.Y<=1 || pt.X>=ActualWidth-1 || pt.Y>=ActualHeight-1)
                    SetDropOverlayVisible(false);
            };
            Drop+=OnWindowDrop;

            search.TextChanged+=delegate { RenderList(true,false); };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(HandleShortcut(e.Key,Keyboard.Modifiers)) e.Handled=true;
            };
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args) {
                PersistWindowBounds();
                if(!CanExit) { args.Cancel=true;Hide(); }
            };
            StateChanged+=delegate {
                bool max = WindowState==WindowState.Maximized;
                shell.Margin=new Thickness(max?7:0);
                rootBorder.CornerRadius=new CornerRadius(max?0:UI.WindowCornerRadius);
                rootBorder.BorderThickness=new Thickness(max?0:1);
                sidebar.CornerRadius=new CornerRadius(max?0:UI.WindowCornerRadius,0,0,max?0:UI.WindowCornerRadius);
                workspaceHost.CornerRadius=new CornerRadius(0,max?0:UI.WindowCornerRadius,max?0:UI.WindowCornerRadius,0);
                maximize.Content=UI.Glyph(max?"restore":"max",11,UI.Palette.InkMuted,1.55);
                maximize.ToolTip=max?"还原":"最大化";
            };
            ContentRendered+=delegate { rendered=true; UI.SlideIn(content,0,6,160,0.78); };
            SetPaused(false);
            RenderPage();
        }

        private void BuildHeaderActionControls()
        {
            var oldParent = search.Parent as Panel;
            if (oldParent != null) oldParent.Children.Remove(search);
            searchHost.Content = UI.Search(search, "搜索战备", "Ctrl F");
            scanBtnHost.Content = UI.ButtonIcon("scan", "扫描应用", Choose);
            addBtnHost.Content = UI.ButtonIcon("plus", "添加战备", delegate { Edit(null, null); }, true);
        }

        private void RebuildDropBoxContent()
        {
            GlassPalette p = UI.Palette;
            dropBox.Background = UI.B(p.SurfaceDrop);
            dropBox.BorderBrush = UI.B(p.BorderDrop);
            dropBox.Child = UI.Center(UI.V(
                UI.Center(UI.Glyph("plus", 24, p.InkText, 1.6)),
                UI.Margin(UI.Center(UI.T("松开以添加为战备", 14.5, p.InkText, true)), 0, 10),
                UI.Margin(UI.Center(UI.T("支持 .exe、.lnk、文件或文件夹", 12, p.InkSub)), 0, 4)));
        }

        internal void ApplyGlassPreset()
        {
            GlassPalette p = UI.Palette;
            Foreground = UI.B(p.InkText);
            hasBackdrop = UI.ApplyBackdrop(this, BackdropRole.Main);
            ApplyBackdropState(hasBackdrop);
            rootBorder.BorderBrush = UI.B(p.BorderWindow);
            sidebar.BorderBrush = UI.B(p.BorderHairline);
            brandName.Foreground = UI.B(p.InkText);
            catCaptionText.Foreground = UI.B(p.InkMuted);
            catDivider.Background = UI.B(p.BorderSoft);
            bottomDivider.Background = UI.B(p.BorderSoft);
            chromeSep.Background = UI.B(p.BorderHairline);
            title.Foreground = UI.B(p.InkText);
            total.Foreground = UI.B(p.InkMuted);
            toastPill.Background = UI.B(p.SurfaceToast);
            toastPill.BorderBrush = UI.B(p.BorderOverlay);
            toastText.Foreground = UI.B(p.InkText);
            UI.SetGlyphColor((FrameworkElement)addGroup.Content, p.InkMuted);
            UI.SetGlyphColor((FrameworkElement)editCategory.Content, p.InkMuted);
            UI.SetGlyphColor((FrameworkElement)minBtn.Content, p.InkMuted);
            UI.SetGlyphColor((FrameworkElement)maximize.Content, p.InkMuted);
            UI.SetGlyphColor((FrameworkElement)closeBtn.Content, p.InkMuted);
            practiceHost.Content = Nav("play", "呼叫练习", null, false, Practice);
            settingsHost.Content = Nav("settings", "设置", null, false, Preferences);
            specularHost.Content = UI.SpecularTopLine(16, p);
            BuildHeaderActionControls();
            RebuildDropBoxContent();
            SetListeningState(listeningState);
            RenderPage();
        }

        private void ApplyBackdropState(bool active)
        {
            hasBackdrop = active;
            GlassPalette p = UI.Palette;
            if (active)
            {
                sidebar.Background = UI.B(p.GlassSidebar);
                workspaceHost.Background = UI.Grad(p.GlassBaseTop, p.GlassBaseBottom);
            }
            else
            {
                sidebar.Background = UI.B(p.SurfaceSidebar);
                workspaceHost.Background = UI.Grad(p.FallbackBaseTop, p.FallbackBaseBottom);
            }
        }

        internal bool HandleShortcut(Key key,ModifierKeys mods)
        {
            if((key==Key.F || key==Key.K) && mods==ModifierKeys.Control) { search.Focus(); search.SelectAll(); return true; }
            if(key==Key.Escape && search.IsKeyboardFocusWithin) { search.Clear(); Keyboard.ClearFocus(); return true; }
            if(InDialog) return false;
            if(mods==ModifierKeys.Control)
            {
                if(key==Key.D0 || key==Key.NumPad0) { SelectGroup(null); return true; }
                int groupIdx=-1;
                if(key>=Key.D1 && key<=Key.D9) groupIdx=key-Key.D1;
                else if(key>=Key.NumPad1 && key<=Key.NumPad9) groupIdx=key-Key.NumPad1;
                if(groupIdx>=0)
                {
                    if(groupIdx<Data.Groups.Count) SelectGroup(Data.Groups[groupIdx].Id);
                    return true;
                }
                if(key==Key.N) { Edit(null,null); return true; }
                if(key==Key.OemComma) { Preferences(); return true; }
            }
            else if(mods==(ModifierKeys.Control|ModifierKeys.Shift))
            {
                if(key==Key.P) { OpenPractice(); return true; }
                if(key==Key.S) { Choose(); return true; }
            }
            return false;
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

        private static bool IsInternalDrag(IDataObject data)
        {
            return data != null && (data.GetDataPresent(EntryDragFormat) || data.GetDataPresent(GroupDragFormat));
        }

        private void SetDropOverlayVisible(bool show)
        {
            if(dropVisible==show) return;
            dropVisible=show;
            if(show)
            {
                dropOverlay.Visibility=Visibility.Visible;
                dropOverlay.BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(120)) { EasingFunction=UI.EaseOut });
            }
            else
            {
                var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(140)) { EasingFunction=UI.EaseIn };
                fade.Completed+=delegate { if(!dropVisible) dropOverlay.Visibility=Visibility.Collapsed; };
                dropOverlay.BeginAnimation(OpacityProperty,fade);
            }
        }

        private void OnWindowDragOver(object sender,DragEventArgs e)
        {
            if(IsInternalDrag(e.Data))
            {
                SetDropOverlayVisible(false);
                e.Effects=DragDropEffects.None;
                e.Handled=true;
                return;
            }
            if(!InDialog && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(paths!=null && paths.Length>0 && (File.Exists(paths[0]) || Directory.Exists(paths[0])))
                {
                    e.Effects=DragDropEffects.Copy;
                    SetDropOverlayVisible(true);
                    e.Handled=true;
                    return;
                }
            }
            e.Effects=DragDropEffects.None;
            SetDropOverlayVisible(false);
            e.Handled=true;
        }

        private void OnWindowDrop(object sender,DragEventArgs e)
        {
            SetDropOverlayVisible(false);
            if(IsInternalDrag(e.Data) || InDialog || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null || paths.Length==0) return;
            string pt=paths[0];
            if(!File.Exists(pt) && !Directory.Exists(pt)) return;
            string kind=Directory.Exists(pt)?"folder"
                :new[]{".exe",".lnk"}.Contains(Path.GetExtension(pt),StringComparer.OrdinalIgnoreCase)?"app"
                :"file";
            string label=kind=="folder"?new DirectoryInfo(pt).Name:Path.GetFileNameWithoutExtension(pt);
            e.Handled=true;
            Edit(null,new FoundApp { Name=label, Path=pt, Kind=kind });
        }

        internal void ShowToast(string text,string toneHex=null)
        {
            GlassPalette p=UI.Palette;
            toastText.Text=text;
            toastText.Foreground=UI.B(p.InkText);
            toastDot.Background=UI.B(toneHex ?? p.InkMint);
            toastPill.Visibility=Visibility.Visible;
            toastPill.BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(130)));
            toastTimer.Stop();
            toastTimer.Start();
        }

        private void HideToast()
        {
            var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(170));
            fade.Completed+=delegate { if(toastPill.Opacity<=0.01) toastPill.Visibility=Visibility.Collapsed; };
            toastPill.BeginAnimation(OpacityProperty,fade);
        }

        private static MenuItem MakeMenuItem(string text,string glyph,Action click,bool enabled=true,bool danger=false)
        {
            GlassPalette p=UI.Palette;
            var mi=new MenuItem { Header=text, IsEnabled=enabled };
            if(!String.IsNullOrEmpty(glyph))
                mi.Icon=UI.Glyph(glyph,13,danger?p.InkRed:p.InkSub,1.6);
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
            if(columns==1 && width>=760) next=2;
            else if(columns==2 && width<740) next=1;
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
            GlassPalette p=UI.Palette;
            listeningState=state;
            string dotHex,text,textHex,tip;
            bool interactive=false;
            switch(state)
            {
                case ListeningState.WaitingDouble:
                    dotHex=p.InkAccentDot; textHex=p.InkSub; text="等待双击";
                    tip="等待第二次触发按键确认呼叫";
                    break;
                case ListeningState.PausedFullScreen:
                    dotHex=p.InkAmber; textHex=p.InkAmber; text="全屏暂停";
                    tip="检测到全屏应用，已自动暂停全局呼叫";
                    break;
                case ListeningState.PausedProcess:
                    dotHex=p.InkAmber; textHex=p.InkAmber; text="特定应用中已暂停";
                    string blocked = BlockedProcessProvider != null ? BlockedProcessProvider() : "";
                    tip = !String.IsNullOrEmpty(blocked)
                        ? "当前前台程序为 " + blocked + "，已自动暂停全局呼叫"
                        : "检测到暂停列表中的应用，已自动暂停全局呼叫";
                    break;
                case ListeningState.PausedModal:
                    dotHex=p.InkMuted; textHex=p.InkMuted; text="编辑暂停";
                    tip="编辑窗口打开期间暂不响应全局呼叫";
                    break;
                case ListeningState.Practice:
                    dotHex=p.InkAccentDot; textHex=p.InkSub; text="练习中";
                    tip="当前按键仅用于呼叫练习";
                    break;
                case ListeningState.PausedManual:
                    dotHex=p.InkAmber; textHex=p.InkAmber; text="已暂停";
                    tip="点击恢复全局呼叫";
                    interactive=true;
                    break;
                default:
                    dotHex=p.InkMint; textHex=p.InkSub; text="就绪";
                    tip="点击暂停全局呼叫";
                    interactive=true;
                    break;
            }
            statusInteractive=interactive;
            statusWrap=new Border {
                Child=UI.Margin(UI.H(UI.Dot(dotHex,5.5), UI.Margin(UI.T(text,11.5,textHex,false),6)),8,3,8,3),
                Background=(interactive && status.IsMouseOver)?UI.B(p.SurfaceStatusHover):Brushes.Transparent,
                CornerRadius=new CornerRadius(6),
                VerticalAlignment=VerticalAlignment.Center
            };
            status.Content=statusWrap;
            status.ToolTip=tip;
            status.Cursor=interactive?Cursors.Hand:Cursors.Arrow;
            AutomationProperties.SetName(status,text);
        }

        private void SwitchSize() {WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}

        private static StackPanel CardSequence(string code,int prefixLength)
        {
            var h=UI.H();
            for(int i=0;i<code.Length;i++)
            {
                KeycapState st=i<prefixLength?KeycapState.Prefix:KeycapState.Idle;
                h.Children.Add(UI.Margin(UI.Keycap(code[i],st,22),0,0,i==code.Length-1?0:4));
            }
            return h;
        }

        private Button Nav(string symbol,string label,int? count,bool active,Action click,string dotColor=null,string prefix=null)
        {
            GlassPalette p=UI.Palette;
            string ink=active?p.InkText:p.InkNav;
            var text=UI.T(label,13,ink,active);

            FrameworkElement lead;
            if (dotColor != null)
                lead = UI.Center(UI.Dot(dotColor, 6));
            else
                lead = UI.Glyph(symbol, 14, active ? p.InkText : p.InkMuted, 1.55);

            bool wrappedPrefix=prefix!=null && prefix.Length>3;
            FrameworkElement inlineExtra=null;
            FrameworkElement belowExtra=null;
            if(count.HasValue)
            {
                inlineExtra=UI.T(count.Value.ToString(),11.5,active?p.InkSub:p.InkMuted,false);
                inlineExtra.VerticalAlignment=VerticalAlignment.Center;
            }
            if(prefix!=null)
            {
                if(prefix=="")
                    inlineExtra=UI.T("待设",10.5,p.InkRed);
                else if(prefix.Length<=3)
                    inlineExtra=UI.PrefixGlyphs(prefix,10.5,active?p.InkSub:p.InkDim);
                else
                    belowExtra=UI.Margin(UI.PrefixGlyphs(prefix,10.5,active?p.InkSub:p.InkDim),0,3,0,0);
            }

            FrameworkElement labelBlock=belowExtra==null?(FrameworkElement)UI.Margin(text,0,0,6):UI.V(text,belowExtra);
            if(inlineExtra!=null) inlineExtra.VerticalAlignment=wrappedPrefix?VerticalAlignment.Top:VerticalAlignment.Center;
            var grid=UI.Row(new double[]{18,-1,0},lead,UI.Margin(labelBlock,6,0,0),inlineExtra);
            if(wrappedPrefix) lead.VerticalAlignment=VerticalAlignment.Top;
            if(wrappedPrefix) lead.Margin=new Thickness(0,5,0,0);

            var bgHost=new Border {
                Child=UI.Margin(grid,9,wrappedPrefix?7:0,10,wrappedPrefix?7:0),
                Background=active?UI.B(p.SurfaceNavActive):Brushes.Transparent,
                BorderBrush=Brushes.Transparent,
                BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(7),
                SnapsToDevicePixels=true
            };
            var btn=UI.Btn(bgHost,click,"bare");
            btn.Tag=bgHost;
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.Padding=new Thickness(0);
            btn.Height=wrappedPrefix?Double.NaN:33;
            if(wrappedPrefix) btn.MinHeight=52;
            btn.Margin=new Thickness(0,1,0,1);
            btn.MouseEnter+=delegate { if(!active) UI.BgTo(bgHost,UI.Palette.SurfaceNavHover,95); };
            btn.MouseLeave+=delegate { if(!active) UI.BgTo(bgHost,"#00FFFFFF",120); };
            AutomationProperties.SetName(btn,label);
            return btn;
        }

        private void SelectGroup(string id)
        {
            selected=id;
            if(search.Text!="") search.Clear();
            RenderPage();
        }

        private static bool IsInsideButton(DependencyObject source)
        {
            while(source!=null)
            {
                if(source is Button) return true;
                source=VisualTreeHelper.GetParent(source);
            }
            return false;
        }

        private void AttachGroupDragDrop(Button btn, Border bgHost, Category group)
        {
            var topLine=new Border { Height=2, CornerRadius=new CornerRadius(1), Background=UI.B(UI.Palette.BorderFocus), VerticalAlignment=VerticalAlignment.Top, Margin=new Thickness(6,0,6,0), Opacity=0, IsHitTestVisible=false };
            var botLine=new Border { Height=2, CornerRadius=new CornerRadius(1), Background=UI.B(UI.Palette.BorderFocus), VerticalAlignment=VerticalAlignment.Bottom, Margin=new Thickness(6,0,6,0), Opacity=0, IsHitTestVisible=false };
            var inner=bgHost.Child;
            bgHost.Child=null;
            var hostGrid=new Grid();
            hostGrid.Children.Add(inner);
            hostGrid.Children.Add(topLine);
            hostGrid.Children.Add(botLine);
            bgHost.Child=hostGrid;

            btn.AllowDrop=true;
            btn.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                dragStartPoint=e.GetPosition(this);
                dragGroupId=group.Id;
                dragEntryId=null;
            };
            btn.PreviewMouseMove+=delegate(object sender,MouseEventArgs e) {
                if(e.LeftButton!=MouseButtonState.Pressed || dragGroupId!=group.Id || !dragStartPoint.HasValue) return;
                Vector diff=e.GetPosition(this)-dragStartPoint.Value;
                if(Math.Abs(diff.X)>=SystemParameters.MinimumHorizontalDragDistance || Math.Abs(diff.Y)>=SystemParameters.MinimumVerticalDragDistance)
                {
                    dragStartPoint=null;
                    string movingId=dragGroupId;
                    dragGroupId=null;
                    DragDrop.DoDragDrop(btn,new DataObject(GroupDragFormat,movingId),DragDropEffects.Move);
                }
            };
            Action clearCue=delegate {
                topLine.Opacity=0;
                botLine.Opacity=0;
                bgHost.BorderBrush=Brushes.Transparent;
            };
            btn.DragOver+=delegate(object sender,DragEventArgs e) {
                GlassPalette p=UI.Palette;
                if(e.Data.GetDataPresent(EntryDragFormat))
                {
                    string entryId=e.Data.GetData(EntryDragFormat) as string;
                    Entry moving=Data.Entries.FirstOrDefault(x=>x.Id==entryId);
                    if(moving!=null && moving.Group!=group.Id)
                    {
                        topLine.Opacity=0; botLine.Opacity=0;
                        bgHost.BorderBrush=UI.B(p.BorderFocus);
                        e.Effects=DragDropEffects.Move;
                        e.Handled=true;
                        return;
                    }
                    clearCue();
                    e.Effects=DragDropEffects.None;
                    e.Handled=true;
                    return;
                }
                if(e.Data.GetDataPresent(GroupDragFormat))
                {
                    string movingGroupId=e.Data.GetData(GroupDragFormat) as string;
                    if(!String.IsNullOrEmpty(movingGroupId) && movingGroupId!=group.Id)
                    {
                        bool after=e.GetPosition(btn).Y>=btn.ActualHeight*0.5;
                        topLine.Background=UI.B(p.BorderFocus);
                        botLine.Background=UI.B(p.BorderFocus);
                        topLine.Opacity=after?0:1;
                        botLine.Opacity=after?1:0;
                        bgHost.BorderBrush=Brushes.Transparent;
                        e.Effects=DragDropEffects.Move;
                        e.Handled=true;
                        return;
                    }
                    clearCue();
                    e.Effects=DragDropEffects.None;
                    e.Handled=true;
                }
            };
            btn.DragLeave+=delegate { clearCue(); };
            btn.Drop+=delegate(object sender,DragEventArgs e) {
                clearCue();
                if(e.Data.GetDataPresent(EntryDragFormat))
                {
                    string entryId=e.Data.GetData(EntryDragFormat) as string;
                    Entry moving=Data.Entries.FirstOrDefault(x=>x.Id==entryId);
                    if(moving!=null && moving.Group!=group.Id)
                    {
                        Category src=Data.Groups.FirstOrDefault(g=>g.Id==moving.Group);
                        if(src!=null) MoveEntryToGroup(moving,src,group);
                    }
                    e.Handled=true;
                    return;
                }
                if(e.Data.GetDataPresent(GroupDragFormat))
                {
                    string movingGroupId=e.Data.GetData(GroupDragFormat) as string;
                    if(!String.IsNullOrEmpty(movingGroupId) && movingGroupId!=group.Id)
                    {
                        bool after=e.GetPosition(btn).Y>=btn.ActualHeight*0.5;
                        var copy=Data.Copy();
                        if(copy.ReorderGroup(movingGroupId,group.Id,after) && Save(copy,selected))
                            ShowToast("已调整分类顺序");
                    }
                    e.Handled=true;
                }
            };
        }

        private void RenderPage()
        {
            GlassPalette p=UI.Palette;
            Category group=Data.Groups.FirstOrDefault(g=>g.Id==selected);
            if(group==null) selected=null;
            title.Text=group==null?"全部战备":group.Name;
            title.ToolTip=title.Text;
            if(group!=null)
            {
                headerIcon.Content=UI.Margin(UI.Dot(group.Color,7),0,2,10,0);
                headerPrefix.Content=Data.HasUsablePrefix(group)
                    ? (FrameworkElement)UI.PrefixGlyphs(group.Prefix,12,p.InkMuted)
                    : UI.T("未设前缀",11.5,p.InkRed);
                if(rendered) UI.SlideIn(title,4,0,130,0.75);
            }
            else
            {
                headerIcon.Content=null;
                headerPrefix.Content=null;
                if(rendered) UI.SlideIn(title,-4,0,130,0.75);
            }
            editCategory.Visibility=group==null?Visibility.Collapsed:Visibility.Visible;
            UpdateHeaderPrefixVisibility(captionBudget);

            all.Children.Clear();
            all.Children.Add(Nav("all","全部战备",Data.Entries.Count,group==null,delegate {SelectGroup(null);}));

            var groupCounts=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var entry in Data.Entries)
            {
                int existing;
                groupCounts.TryGetValue(entry.Group,out existing);
                groupCounts[entry.Group]=existing+1;
            }

            groups.Children.Clear();
            for(int gi=0;gi<Data.Groups.Count;gi++)
            {
                var g=Data.Groups[gi];
                int groupIndex=gi;
                int gCount;
                groupCounts.TryGetValue(g.Id,out gCount);
                var b=Nav("folder",g.Name,null,selected==g.Id,delegate {SelectGroup(g.Id);},g.Color,Data.HasUsablePrefix(g)?g.Prefix:"");
                var bgHost=(Border)b.Tag;
                AttachGroupDragDrop(b,bgHost,g);
                string prefixLabel=Data.HasUsablePrefix(g)?Keys.Arrows(g.Prefix):"未设前缀";
                b.ToolTip=g.Name+"  "+prefixLabel+"  ·  "+gCount+" 项\n可拖拽排序或接收战备 · 右键打开菜单";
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

            // Sleek single-row translucent hotkey bar
            var chev=UI.Glyph("chevron",11.5,p.InkDim,1.6);
            var barInner=UI.Row(new double[]{0,-1,0},
                UI.Glyph("keys",12.5,p.InkMuted,1.5),
                UI.Margin(UI.T(Desktop.Mode(Data.Settings)+" · "+Desktop.Hotkey(Data.Settings),11.5,p.InkSub,false),8,0,6),
                chev);
            var card=new Border {
                Child=UI.Margin(barInner,10,0,9,0),
                Background=UI.B(p.SurfaceSubtle),
                BorderBrush=UI.B(p.BorderHairline),
                BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(7),
                Height=34,
                SnapsToDevicePixels=true
            };
            card.MouseEnter+=delegate { UI.BgTo(card,UI.Palette.SurfaceCardHover,100); UI.BorderTo(card,UI.Palette.BorderHover,100); UI.NudgeX(chev,2,110); };
            card.MouseLeave+=delegate { UI.BgTo(card,UI.Palette.SurfaceSubtle,120); UI.BorderTo(card,UI.Palette.BorderHairline,120); UI.NudgeX(chev,0,120); };
            hotkey.Content=card;

            RenderList(true,true);
            ScheduleBrokenPathCheck();
        }

        private static string Subtitle(Entry item)
        {
            if(!String.IsNullOrEmpty(item.Note)) return item.Note;
            string kind=Rules.KindNames[Array.IndexOf(Rules.Kinds,item.Kind)];
            if(item.Kind=="keys") return Desktop.ChordName(item.Target);
            if(item.Kind=="system")
            {
                string desc=Actions.Description(item);
                return String.Equals(item.Name.Trim(),desc,StringComparison.CurrentCultureIgnoreCase)
                    ? "系统控制" : desc;
            }
            if(item.Kind=="web")
            {
                Uri uri;
                if(Uri.TryCreate(item.Target,UriKind.Absolute,out uri) && !String.IsNullOrEmpty(uri.Host))
                    return uri.Host;
                return item.Target;
            }
            if(item.Kind=="app" && AppCatalog.Packaged(item.Target)) return "Windows 应用";
            if(item.Kind=="folder") return item.Target;
            if(item.Kind=="script") return (Rules.NormalizeScriptShell(item.ScriptShell)=="cmd"?"CMD":"PowerShell")+(item.Silent?" · 静默":"");
            if(item.Kind=="combo") return Rules.ParseComboSteps(item.Target).Count+" 个步骤";
            string file=Path.GetFileName(item.Target);
            return String.IsNullOrEmpty(file) ? kind : file;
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
            GlassPalette p=UI.Palette;
            string q=search.Text.Trim();
            string directionQuery=Rules.DirectionQuery(q);
            entries.Children.Clear();
            brokenPills.Clear();
            if(resetScroll) listing.ScrollToTop();

            var entriesByGroup=new Dictionary<string,List<Entry>>(StringComparer.Ordinal);
            var indexInGroup=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(Entry e in Data.Entries)
            {
                List<Entry> bucket;
                if(!entriesByGroup.TryGetValue(e.Group,out bucket))
                {
                    bucket=new List<Entry>();
                    entriesByGroup[e.Group]=bucket;
                }
                indexInGroup[e.Id]=bucket.Count;
                bucket.Add(e);
            }

            int totalCount=0;
            int scopeTotal=0;
            int sectionIndex=0;
            foreach(Category group in Data.Groups.Where(g=>selected==null || g.Id==selected))
            {
                List<Entry> allInGroup;
                if(!entriesByGroup.TryGetValue(group.Id,out allInGroup)) continue;
                scopeTotal+=allInGroup.Count;
                var matched=q=="" ? allInGroup : allInGroup.Where(e=>EntryMatchesQuery(group,e,q,directionQuery)).ToList();
                if(matched.Count==0) continue;

                if(selected==null)
                {
                    var sectionName=UI.T(group.Name,12.5,p.InkSub,true);
                    var secCount=UI.T(matched.Count.ToString(),11.5,p.InkMuted,false);
                    FrameworkElement secPrefix=Data.HasUsablePrefix(group)
                        ? (FrameworkElement)UI.PrefixGlyphs(group.Prefix,11,p.InkDim)
                        : UI.T("未设前缀",11,p.InkRed);
                    var headRow=UI.H(
                        sectionName,
                        UI.Margin(secCount,8,0,0,0),
                        UI.Margin(secPrefix,10,0,0,0));
                    entries.Children.Add(UI.Margin(headRow,2,sectionIndex==0?4:22,0,9));
                }

                var grid=BuildCardGrid(group,matched,indexInGroup,allInGroup.Count);
                entries.Children.Add(grid);
                totalCount+=matched.Count;
                sectionIndex++;
            }

            if(totalCount==0)
            {
                int otherMatches=0;
                if(selected!=null && q!="")
                {
                    foreach(Category other in Data.Groups)
                    {
                        if(other.Id==selected) continue;
                        List<Entry> bucket;
                        if(entriesByGroup.TryGetValue(other.Id,out bucket))
                            otherMatches+=bucket.Count(e=>EntryMatchesQuery(other,e,q,directionQuery));
                    }
                }
                string headline=q==""?"这个分类还没有战备":"没有找到匹配的战备";
                string desc=q==""
                    ?"添加一个常用软件、网页或快捷操作，用方向键秒开"
                    :otherMatches>0
                        ?"当前分类未匹配，但其他分类中有 "+otherMatches+" 项匹配"
                        :"试试搜索名称、路径，或带空格的 WASD 与方向箭头（如 w ↓ s）";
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

                var empty=UI.V(
                    UI.Center(UI.Glyph(q==""?"folder":"search",24,p.InkDim,1.4)),
                    UI.Margin(UI.Center(UI.T(headline,14.5,p.InkText,true)),0,12),
                    UI.Margin(UI.Center(UI.T(desc,12.5,p.InkMuted)),0,6),
                    UI.Margin(UI.Center(btnRow),0,16));
                entries.Children.Add(UI.Margin(empty,0,72));
            }

            total.Text=q=="" ? totalCount.ToString() : (totalCount+" / "+scopeTotal);
            if(rendered && resetScroll && animate) UI.SlideIn(entries,0,4,130,0.68);
        }

        private Grid BuildCardGrid(Category group,List<Entry> items,Dictionary<string,int> indexInGroup,int groupCount)
        {
            int cols=Math.Max(1,columns);
            int rowCount=(items.Count+cols-1)/cols;
            var grid=new Grid();
            if(cols==2)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(10) });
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
                int posInGroup;
                if(!indexInGroup.TryGetValue(items[i].Id,out posInGroup)) posInGroup=-1;
                var card=BuildCard(group,items[i],posInGroup,groupCount);
                card.Margin=new Thickness(0,0,0,r==rowCount-1?0:10);
                Grid.SetRow(card,r);
                Grid.SetColumn(card,c);
                grid.Children.Add(card);
            }
            return grid;
        }

        private Border BuildCard(Category group,Entry item,int posInGroup,int groupCount)
        {
            GlassPalette p=UI.Palette;
            var nameText=UI.T(item.Name,14,p.InkText,true);

            var brokenBadge=UI.Btn(UI.T("路径失效",10,p.InkAmber,false),delegate { Edit(item,null); },"bare");
            brokenBadge.Height=18;
            brokenBadge.Padding=new Thickness(6,0,6,0);
            brokenBadge.Background=UI.Alpha(p.InkAmber,32);
            brokenBadge.BorderBrush=UI.Alpha(p.InkAmber,84);
            brokenBadge.BorderThickness=new Thickness(1);
            brokenBadge.ToolTip="目标路径或自定义图标文件不存在，点击立即修复";
            brokenBadge.Visibility=brokenIds.Contains(item.Id)?Visibility.Visible:Visibility.Collapsed;
            brokenPills[item.Id]=brokenBadge;

            var nameRow=UI.Row(new double[]{-1,0},nameText,UI.Margin(brokenBadge,7,0,0,0));
            var subText=UI.Margin(UI.T(Subtitle(item),11.5,p.InkMuted),0,1.5);
            var textBlock=UI.V(nameRow,subText);
            textBlock.VerticalAlignment=VerticalAlignment.Center;
            var topRow=UI.Row(new double[]{32,-1},UI.EntryIcon(item,32),UI.Margin(textBlock,11,0,0));
            topRow.ToolTip=item.Name+"  ·  "+Rules.KindNames[Array.IndexOf(Rules.Kinds,item.Kind)]+"\n"+Actions.Description(item)+
                (String.IsNullOrEmpty(item.Note)?"":"\n"+item.Note);

            var seqView=new Viewbox {
                StretchDirection=StretchDirection.DownOnly,
                Stretch=Stretch.Uniform,
                HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Center,
                Child=CardSequence(item.Code,group.Prefix.Length)
            };
            seqView.ToolTip=Keys.Arrows(item.Code)+"   ·   "+item.Code;

            var run=UI.IconBtn("run","立即运行 "+item.Name,null,12,p.InkSub);
            var runGlyph=(FrameworkElement)run.Content;
            run.Click+=delegate { UI.Pop(run,0.86,110); LaunchItem(item); };
            run.MouseEnter+=delegate { UI.SetGlyphColor(runGlyph,UI.Palette.InkMint); run.Background=UI.Alpha(UI.Palette.InkMint,UI.Palette.MintRowAlpha); };
            run.MouseLeave+=delegate { UI.SetGlyphColor(runGlyph,UI.Palette.InkSub); run.Background=Brushes.Transparent; };

            var edit=UI.IconBtn("edit","编辑 "+item.Name,delegate {Edit(item,null);},12.5,p.InkSub);
            var editGlyph=(FrameworkElement)edit.Content;
            edit.MouseEnter+=delegate { UI.SetGlyphColor(editGlyph,UI.Palette.InkText); edit.Background=UI.B(UI.Palette.HoverGhost); };
            edit.MouseLeave+=delegate { UI.SetGlyphColor(editGlyph,UI.Palette.InkSub); edit.Background=Brushes.Transparent; };

            var remove=UI.IconBtn("trash","删除 "+item.Name,delegate {Delete(item);},12.5,p.InkSub);
            var removeGlyph=(FrameworkElement)remove.Content;
            remove.MouseEnter+=delegate { UI.SetGlyphColor(removeGlyph,UI.Palette.InkRed); remove.Background=UI.Alpha(UI.Palette.InkRed,UI.Palette.RedRowAlpha); };
            remove.MouseLeave+=delegate { UI.SetGlyphColor(removeGlyph,UI.Palette.InkSub); remove.Background=Brushes.Transparent; };

            run.Width=edit.Width=remove.Width=26;
            run.Height=edit.Height=remove.Height=26;

            var actions=new StackPanel {
                Orientation=Orientation.Horizontal,
                HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Center,
                Width=86,
                Opacity=0.0,
                Background=Brushes.Transparent
            };
            actions.Children.Add(run);
            actions.Children.Add(UI.Margin(edit,4));
            actions.Children.Add(UI.Margin(remove,4));
            actions.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ClickCount==2) e.Handled=true;
            };

            var bottomRow=UI.Row(new double[]{-1,86},UI.Margin(seqView,0,0,8),actions);
            bottomRow.Height=26;
            bottomRow.VerticalAlignment=VerticalAlignment.Bottom;

            var body=UI.Margin(UI.Rows(new double[]{36,-1},topRow,bottomRow),14,10,12,10);

            var beforeBar=new Border { Width=2, CornerRadius=new CornerRadius(1), Background=UI.B(p.BorderFocus), HorizontalAlignment=HorizontalAlignment.Left, Margin=new Thickness(0,10,0,10), Opacity=0, IsHitTestVisible=false };
            var afterBar=new Border { Width=2, CornerRadius=new CornerRadius(1), Background=UI.B(p.BorderFocus), HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,10,0,10), Opacity=0, IsHitTestVisible=false };
            var topBar=new Border { Height=2, CornerRadius=new CornerRadius(1), Background=UI.B(p.BorderFocus), VerticalAlignment=VerticalAlignment.Top, Margin=new Thickness(10,0,10,0), Opacity=0, IsHitTestVisible=false };
            var botBar=new Border { Height=2, CornerRadius=new CornerRadius(1), Background=UI.B(p.BorderFocus), VerticalAlignment=VerticalAlignment.Bottom, Margin=new Thickness(10,0,10,0), Opacity=0, IsHitTestVisible=false };
            var cardLayer=new Grid();
            cardLayer.Children.Add(body);
            cardLayer.Children.Add(beforeBar);
            cardLayer.Children.Add(afterBar);
            cardLayer.Children.Add(topBar);
            cardLayer.Children.Add(botBar);

            var card=new Border {
                Child=cardLayer,
                Background=UI.B(p.SurfaceCard),
                BorderBrush=UI.B(p.BorderHairline),
                BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(10),
                Height=84,
                Cursor=Cursors.Arrow,
                AllowDrop=true,
                SnapsToDevicePixels=true
            };

            var cardMenu=new ContextMenu();
            card.ContextMenu=cardMenu;
            card.ContextMenuOpening+=delegate {
                PopulateCardMenu(cardMenu,group,item,posInGroup,groupCount);
            };

            Action highlightOn=delegate {
                UI.BgTo(card,UI.Palette.SurfaceCardHover,100);
                UI.BorderTo(card,UI.Palette.BorderHover,100);
                UI.FadeTo(actions,0.92,100);
            };
            Action highlightOff=delegate {
                if(card.IsMouseOver || card.IsKeyboardFocusWithin) return;
                UI.BgTo(card,UI.Palette.SurfaceCard,130);
                UI.BorderTo(card,UI.Palette.BorderHairline,130);
                UI.FadeTo(actions,0.0,130);
            };
            card.MouseEnter+=delegate { highlightOn(); };
            card.MouseLeave+=delegate { highlightOff(); };
            card.GotKeyboardFocus+=delegate { highlightOn(); };
            card.LostKeyboardFocus+=delegate { highlightOff(); };
            card.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(IsInsideButton(e.OriginalSource as DependencyObject))
                {
                    dragStartPoint=null;
                    dragEntryId=null;
                    return;
                }
                dragStartPoint=e.GetPosition(this);
                dragEntryId=item.Id;
                dragGroupId=null;
            };
            card.PreviewMouseMove+=delegate(object sender,MouseEventArgs e) {
                if(e.LeftButton!=MouseButtonState.Pressed || dragEntryId!=item.Id || !dragStartPoint.HasValue) return;
                Vector diff=e.GetPosition(this)-dragStartPoint.Value;
                if(Math.Abs(diff.X)>=SystemParameters.MinimumHorizontalDragDistance || Math.Abs(diff.Y)>=SystemParameters.MinimumVerticalDragDistance)
                {
                    dragStartPoint=null;
                    string movingId=dragEntryId;
                    dragEntryId=null;
                    DragDrop.DoDragDrop(card,new DataObject(EntryDragFormat,movingId),DragDropEffects.Move);
                }
            };
            card.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ClickCount==2 && !IsInsideButton(e.OriginalSource as DependencyObject)) { e.Handled=true; Edit(item,null); }
            };
            Action clearDropCue=delegate {
                beforeBar.Opacity=afterBar.Opacity=topBar.Opacity=botBar.Opacity=0;
                card.BorderBrush=UI.B(card.IsMouseOver?UI.Palette.BorderHover:UI.Palette.BorderHairline);
            };
            card.DragOver+=delegate(object sender,DragEventArgs e) {
                if(!e.Data.GetDataPresent(EntryDragFormat)) return;
                string movingId=e.Data.GetData(EntryDragFormat) as string;
                Entry moving=Data.Entries.FirstOrDefault(x=>x.Id==movingId);
                if(moving==null || moving.Id==item.Id || moving.Group!=item.Group)
                {
                    clearDropCue();
                    e.Effects=DragDropEffects.None;
                    e.Handled=true;
                    return;
                }
                Point pt=e.GetPosition(card);
                bool twoCol=columns==2;
                bool insertAfter=twoCol ? (pt.X>=card.ActualWidth*0.5) : (pt.Y>=card.ActualHeight*0.5);
                beforeBar.Opacity=(twoCol && !insertAfter)?1:0;
                afterBar.Opacity=(twoCol && insertAfter)?1:0;
                topBar.Opacity=(!twoCol && !insertAfter)?1:0;
                botBar.Opacity=(!twoCol && insertAfter)?1:0;
                card.BorderBrush=UI.B(UI.Palette.BorderFocus);
                e.Effects=DragDropEffects.Move;
                e.Handled=true;
            };
            card.DragLeave+=delegate { clearDropCue(); };
            card.Drop+=delegate(object sender,DragEventArgs e) {
                clearDropCue();
                if(!e.Data.GetDataPresent(EntryDragFormat)) return;
                string movingId=e.Data.GetData(EntryDragFormat) as string;
                Entry moving=Data.Entries.FirstOrDefault(x=>x.Id==movingId);
                if(moving!=null && moving.Id!=item.Id && moving.Group==item.Group)
                {
                    Point pt=e.GetPosition(card);
                    bool insertAfter=columns==2 ? (pt.X>=card.ActualWidth*0.5) : (pt.Y>=card.ActualHeight*0.5);
                    var copy=Data.Copy();
                    if(copy.ReorderEntry(moving.Id,item.Id,insertAfter) && Save(copy,selected))
                        ShowToast("已调整排序");
                }
                e.Handled=true;
            };
            return card;
        }

        private void PopulateCardMenu(ContextMenu cardMenu,Category group,Entry item,int posInGroup,int groupCount)
        {
            cardMenu.Items.Clear();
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
            },posInGroup>=0 && posInGroup<groupCount-1));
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
        }

        private void UpdateHeaderPrefixVisibility(double captionBudget)
        {
            Category group=Data.Groups.FirstOrDefault(g=>g.Id==selected);
            if(group==null) { headerPrefix.Visibility=Visibility.Collapsed; return; }
            double prefixNeed=Data.HasUsablePrefix(group) ? group.Prefix.Length*16 + 14 : 62;
            headerPrefix.Visibility=(captionBudget - prefixNeed) >= 120 ? Visibility.Visible : Visibility.Collapsed;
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
            bool accepted=Actions.Run(item,Data,delegate(string error) {
                Dialog(new NoticeSheet("执行失败",error,"知道了",true));
            }, delegate { return IsLoaded && !InDialog; }, true);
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
                string nextPreset=Rules.NormalizeGlassPreset(updated.Settings.GlassPreset);
                bool themeChanged=!String.Equals(UI.CurrentGlassPreset,nextPreset,StringComparison.Ordinal);
                if(StoreChanges!=null) StoreChanges(updated);
                Data=updated;
                if(themeChanged)
                {
                    UI.ApplyGlassPreset(nextPreset,Application.Current);
                    selected=group;
                    if(search.Text!="") search.Clear();
                    ApplyGlassPreset();
                }
                else
                {
                    SelectGroup(group);
                }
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
            var referencing = Data.FindCombosReferencing(item.Id);
            string body = "从 HD2Call 移除「" + item.Name + "」？原文件将保留。";
            double height = 212;
            if (referencing.Count > 0)
            {
                var names = referencing.Take(4).Select(c => "「" + c.Name + "」");
                string list = String.Join("、", names) + (referencing.Count > 4 ? " 等 " + referencing.Count + " 项" : "");
                body += "\n\n以下组合战备引用了此项，删除后将移除对应步骤（若组合变空将一并删除）：\n" + list;
                height = 258;
            }
            if(!Dialog(new ConfirmSheet("删除战备",body,"删除",height))) return;
            var copy=Data.Copy();
            copy.RemoveEntryCleaningCombos(item.Id);
            Save(copy,selected);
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
            if(!Dialog(chooser)) return;
            if(chooser.BatchSelection!=null && chooser.BatchSelection.Count>0)
            {
                var copy=Data.Copy();
                Category targetGroup=copy.Groups.FirstOrDefault(g=>g.Id==chooser.BatchGroupId);
                if(targetGroup==null || !copy.HasUsablePrefix(targetGroup))
                {
                    Dialog(new NoticeSheet("无法批量添加","所选分类尚未设置有效前缀，请先在分类设置中完善。","知道了",true));
                    return;
                }
                int added=0, skipped=0;
                foreach(FoundApp app in chooser.BatchSelection)
                {
                    var suffixes=Rules.SuggestSuffixes(copy,targetGroup,null,null);
                    if(suffixes.Count==0) { skipped++; continue; }
                    copy.Entries.Add(new Entry {
                        Group=targetGroup.Id,
                        Name=app.Name,
                        Kind=String.IsNullOrEmpty(app.Kind)?"app":app.Kind,
                        Target=app.Path,
                        Code=targetGroup.Prefix+suffixes[0]
                    });
                    added++;
                }
                if(added>0)
                {
                    if(Save(copy,selected))
                    {
                        string msg="已批量添加 "+added+" 个应用至「"+targetGroup.Name+"」";
                        if(skipped>0) msg+="（跳过 "+skipped+" 项：可用指令已满）";
                        ShowToast(msg,skipped>0?UI.Palette.InkAmber:UI.Palette.InkMint);
                    }
                }
                else
                {
                    Dialog(new NoticeSheet("未能添加应用","所选分类「"+targetGroup.Name+"」的可用方向指令已满，无法自动分配。","知道了",true));
                }
                return;
            }
            if(chooser.Selection!=null) Edit(null,chooser.Selection);
        }

        internal void Preferences()
        {
            if(InDialog) return;
            var copy=Data.Copy();
            var sheet=new SettingsSheet(copy.Settings,Data);
            if(!Dialog(sheet)) return;
            if(sheet.ImportedLibrary!=null)
            {
                if(Save(sheet.ImportedLibrary,null))
                    ShowToast("已导入配置");
                return;
            }
            Save(copy,selected);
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
