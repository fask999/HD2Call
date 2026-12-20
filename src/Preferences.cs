using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace HD2Call
{
    internal sealed class SettingsSheet : Sheet
    {
        private readonly Preferences prefs;
        private readonly KeyCapture trigger = new KeyCapture(true);
        private readonly ComboBox mode, animation;
        private readonly CheckBox pauseFullScreen = new CheckBox { Content = "全屏应用时自动暂停呼叫" };
        private readonly CheckBox startup = new CheckBox { Content = "登录 Windows 后在后台启动" };
        private readonly TextBlock help = UI.Wrap("", 12, UI.Sub);
        private readonly StackPanel presetRow = UI.H();
        private readonly List<ChipItem> chips = new List<ChipItem>();
        private readonly List<PosChip> posChips = new List<PosChip>();
        private readonly Border screenHudIndicator = new Border {
            Width = 34, Height = 20, CornerRadius = new CornerRadius(3),
            Background = UI.Alpha(UI.Gold, 110), BorderBrush = UI.B(UI.GoldLight), BorderThickness = new Thickness(1)
        };
        private string selectedPos;
        private readonly string[] modes = { "hold", "tap", "double" }, animations = { "fade", "slide", "none" };

        private sealed class ChipItem
        {
            internal int Key;
            internal int Mask;
            internal Button Btn;
            internal TextBlock Label;
        }

        private sealed class PosChip
        {
            internal string Pos;
            internal Button Btn;
            internal TextBlock Label;
        }

        internal SettingsSheet(Preferences options) : base("设置", 522, 686)
        {
            prefs = options;
            selectedPos = Rules.NormalizeOverlayPosition(prefs.OverlayPosition);
            mode = Options(new[] { "长按", "点按", "双击" }, Array.IndexOf(modes, prefs.Mode));
            animation = Options(new[] { "快速淡入淡出", "从左侧滑入", "无动画" }, Array.IndexOf(animations, prefs.Animation));
            trigger.Trigger = prefs.Trigger;
            trigger.Mask = prefs.Modifiers;
            trigger.Value = Keys.Chord(prefs.Modifiers, prefs.Trigger);
            trigger.RenderValue();
            pauseFullScreen.IsChecked = prefs.PauseInFullScreen;
            startup.IsChecked = prefs.AutoStart;

            mode.SelectionChanged += delegate { UpdateHelp(true); };
            trigger.Recorded += delegate { RefreshChips(); };
            UpdateHelp(false);

            BuildPresets();
            FrameworkElement posPicker = BuildPositionPicker();

            var callout = UI.Margin(UI.Row(new double[] { 2, -1 },
                new Border { Background = UI.B(UI.Gold), CornerRadius = new CornerRadius(1) },
                UI.Margin(help, 11, 0, 0, 0)), 0, 12, 0, 2);

            Version ver = Assembly.GetExecutingAssembly().GetName().Version;
            string verText = ver != null ? ("v" + ver.Major + "." + ver.Minor + "." + ver.Build) : "v1.3.4";
            var version = UI.Margin(UI.Row(new double[] { -1, 0 },
                UI.T("HD2Call 战备指令启动器", 12, UI.Muted),
                UI.Pill(UI.Margin(UI.Mono(verText, 11, UI.Sub, true), 8, 2, 8, 2), UI.LineStrong, 60, 120, 8)), 0, 6, 0, 0);

            Add(
                SectionTitle("触发与快捷键", 0, 2),
                Pair(Label("呼叫方式", mode, 4, 5), Label("呼叫快捷键", trigger, 4, 5)),
                UI.Margin(UI.Row(new double[] { 0, -1 },
                    UI.Margin(UI.T("快捷选择", 11.5, UI.Muted), 0, 0, 10),
                    presetRow), 0, 10, 0, 0),
                callout,
                UI.Margin(UI.Divider(UI.Line), 0, 13, 0, 11),
                SectionTitle("浮窗与系统", 0, 2),
                Label("呼叫浮窗动画", animation, 4, 5),
                Label("呼叫浮窗位置", posPicker, 10, 4),
                UI.Margin(pauseFullScreen, 0, 12, 0, 4),
                UI.Margin(startup, 0, 2, 0, 2),
                UI.Margin(UI.Wrap("关闭主窗口后，HD2Call 会继续驻留在系统托盘。", 12, UI.Muted), 0, 6, 0, 0),
                UI.Margin(UI.Divider(UI.Line), 0, 12, 0, 6),
                version
            );

            var reset = UI.Btn(UI.H(UI.Glyph("reset", 14, UI.Gold), UI.Margin(UI.T("恢复默认快捷键", 12.5, UI.Gold), 6)), delegate {
                ApplyTrigger(165, 0);
                mode.SelectedIndex = 0;
            }, "bare");
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            Footer("保存设置", Save, reset);
        }

        private FrameworkElement BuildPositionPicker()
        {
            var screenCanvas = new Grid { Margin = new Thickness(8) };
            screenCanvas.Children.Add(screenHudIndicator);
            var screenBox = UI.Box(screenCanvas, "#0A0C0F", 6, UI.LineStrong);
            screenBox.Width = 148;
            screenBox.Height = 76;
            var stand = new Border { Width = 44, Height = 3, CornerRadius = new CornerRadius(1.5), Background = UI.B(UI.LineStrong), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            var monitor = UI.V(screenBox, stand);

            var topRow = UI.H();
            var botRow = UI.H();
            posChips.Clear();
            for (int i = 0; i < Rules.OverlayPositions.Length; i++)
            {
                string pos = Rules.OverlayPositions[i];
                string label = Rules.OverlayPositionNames[i];
                var lbl = UI.T(label, 11.5, UI.Sub, true);
                var btn = UI.Btn(lbl, null, "normal");
                btn.Height = 28;
                btn.Padding = new Thickness(11, 0, 11, 0);
                btn.Margin = new Thickness(0, 0, (i == 2 || i == 4) ? 0 : 7, 0);
                btn.Click += delegate { selectedPos = pos; RefreshPositionPicker(true); };
                AutomationProperties.SetName(btn, "浮窗位置 " + label);
                posChips.Add(new PosChip { Pos = pos, Btn = btn, Label = lbl });
                if (i < 3) topRow.Children.Add(btn);
                else botRow.Children.Add(btn);
            }

            var buttonsCol = UI.V(topRow, UI.Margin(botRow, 0, 7, 0, 0));
            buttonsCol.VerticalAlignment = VerticalAlignment.Center;
            RefreshPositionPicker(false);
            return UI.Row(new double[] { 148, -1 }, monitor, UI.Margin(buttonsCol, 16, 0, 0, 0));
        }

        private void RefreshPositionPicker(bool animate)
        {
            foreach (var chip in posChips)
            {
                bool active = chip.Pos == selectedPos;
                chip.Btn.Background = UI.B(active ? "#182231" : "#1A1E24");
                chip.Btn.BorderBrush = UI.B(active ? "#3E587D" : UI.Line);
                chip.Label.Foreground = UI.B(active ? UI.GoldLight : UI.Sub);
            }
            if (selectedPos == "top-center")
            {
                screenHudIndicator.HorizontalAlignment = HorizontalAlignment.Center;
                screenHudIndicator.VerticalAlignment = VerticalAlignment.Top;
            }
            else if (selectedPos == "top-right")
            {
                screenHudIndicator.HorizontalAlignment = HorizontalAlignment.Right;
                screenHudIndicator.VerticalAlignment = VerticalAlignment.Top;
            }
            else if (selectedPos == "bottom-left")
            {
                screenHudIndicator.HorizontalAlignment = HorizontalAlignment.Left;
                screenHudIndicator.VerticalAlignment = VerticalAlignment.Bottom;
            }
            else if (selectedPos == "bottom-right")
            {
                screenHudIndicator.HorizontalAlignment = HorizontalAlignment.Right;
                screenHudIndicator.VerticalAlignment = VerticalAlignment.Bottom;
            }
            else
            {
                screenHudIndicator.HorizontalAlignment = HorizontalAlignment.Left;
                screenHudIndicator.VerticalAlignment = VerticalAlignment.Top;
            }
            if (animate) UI.Pop(screenHudIndicator, 0.78, 125);
        }

        private void BuildPresets()
        {
            var items = new[] {
                new { Name = "右 Alt", Key = 165, Mask = 0 },
                new { Name = "左 Ctrl", Key = 162, Mask = 0 },
                new { Name = "右 Ctrl", Key = 163, Mask = 0 },
                new { Name = "任意 Ctrl", Key = 17, Mask = 0 }
            };
            presetRow.Children.Clear();
            chips.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                var def = items[i];
                var lbl = UI.T(def.Name, 11.5, UI.Sub, true);
                var btn = UI.Btn(lbl, null, "normal");
                btn.Height = 26;
                btn.Padding = new Thickness(10, 0, 10, 0);
                btn.Margin = new Thickness(0, 0, i == items.Length - 1 ? 0 : 7, 0);
                btn.Click += delegate { ApplyTrigger(def.Key, def.Mask); };
                chips.Add(new ChipItem { Key = def.Key, Mask = def.Mask, Btn = btn, Label = lbl });
                presetRow.Children.Add(btn);
            }
            RefreshChips();
        }

        private void ApplyTrigger(int key, int mask)
        {
            trigger.Trigger = key;
            trigger.Mask = mask;
            trigger.Value = Keys.Chord(mask, key);
            trigger.RenderValue();
            RefreshChips();
            UI.Pop(trigger, 0.96, 125);
        }

        private void RefreshChips()
        {
            foreach (var chip in chips)
            {
                bool active = trigger.Trigger == chip.Key && trigger.Mask == chip.Mask;
                chip.Btn.Background = UI.B(active ? "#182231" : "#1A1E24");
                chip.Btn.BorderBrush = UI.B(active ? "#3E587D" : UI.Line);
                chip.Label.Foreground = UI.B(active ? UI.GoldLight : UI.Sub);
            }
        }

        private void UpdateHelp(bool animate)
        {
            help.Text = (mode.SelectedIndex == 0 ? "按住呼叫键" : mode.SelectedIndex == 1 ? "点按呼叫键" : "500 毫秒内连按两次呼叫键") +
                "，用 WASD 输入分类前缀，展开后输入剩余方向。" +
                (mode.SelectedIndex == 0 ? "松开呼叫键执行。" : "匹配后立即执行。") + "按其他任意键取消。";
            if (animate) UI.SlideIn(help, 0, 3, 130, 0.5);
        }

        private void Save()
        {
            if (!Keys.ValidTrigger(trigger.Trigger)) { Warn("这个按键无法作为呼叫键。"); return; }
            prefs.Mode = modes[mode.SelectedIndex];
            prefs.Animation = animations[animation.SelectedIndex];
            prefs.OverlayPosition = selectedPos;
            prefs.PauseInFullScreen = pauseFullScreen.IsChecked == true;
            prefs.AutoStart = startup.IsChecked == true;
            prefs.Trigger = trigger.Trigger;
            prefs.Modifiers = trigger.Mask;
            Accept();
        }
    }

    internal sealed class ScanSheet : Sheet
    {
        private sealed class ScanItem : INotifyPropertyChanged
        {
            private bool isSelected;
            private ImageSource icon;
            internal bool IconTried;
            public FoundApp App { get; set; }
            public string Name { get { return App.Name; } }
            public string Path { get { return App.Path; } }
            public bool Packaged { get; set; }
            public bool AlreadyAdded { get; set; }
            public string SourceLabel { get { return Packaged ? "Windows 应用" : "开始菜单"; } }
            public Brush TintBrush { get { return UI.B(Packaged ? "#5AC8F5" : UI.Gold); } }
            public Brush BadgeBg { get { return UI.Alpha(Packaged ? "#5AC8F5" : UI.Gold, 28); } }
            public Brush BadgeBorder { get { return UI.Alpha(Packaged ? "#5AC8F5" : UI.Gold, 56); } }
            public Visibility AddedVisibility { get { return AlreadyAdded ? Visibility.Visible : Visibility.Collapsed; } }
            public ImageSource Icon
            {
                get { return icon; }
                set
                {
                    icon = value;
                    Notify("Icon");
                    Notify("IconVisibility");
                    Notify("GlyphVisibility");
                }
            }
            public Visibility IconVisibility { get { return icon != null ? Visibility.Visible : Visibility.Collapsed; } }
            public Visibility GlyphVisibility { get { return icon == null ? Visibility.Visible : Visibility.Collapsed; } }
            public bool IsSelected
            {
                get { return isSelected; }
                set
                {
                    if (isSelected == value) return;
                    isSelected = value;
                    Notify("IsSelected");
                    Notify("BarBrush");
                    Notify("RowBg");
                    Notify("RowBorder");
                    Notify("CheckVisibility");
                    Notify("ChevronVisibility");
                }
            }
            public Brush BarBrush { get { return isSelected ? UI.B(UI.Gold) : Brushes.Transparent; } }
            public Brush RowBg { get { return isSelected ? UI.B("#182231") : Brushes.Transparent; } }
            public Brush RowBorder { get { return isSelected ? UI.B("#3E587D") : Brushes.Transparent; } }
            public Visibility CheckVisibility { get { return isSelected ? Visibility.Visible : Visibility.Collapsed; } }
            public Visibility ChevronVisibility { get { return isSelected ? Visibility.Collapsed : Visibility.Visible; } }
            public event PropertyChangedEventHandler PropertyChanged;
            private void Notify(string prop)
            {
                var h = PropertyChanged;
                if (h != null) h(this, new PropertyChangedEventArgs(prop));
            }
        }

        private sealed class FilterChip
        {
            internal string Key;
            internal Button Btn;
            internal TextBlock Label;
        }

        private readonly TextBox search = new TextBox();
        private readonly ListBox listBox = new ListBox();
        private readonly TextBlock status = UI.T("正在读取开始菜单和已安装应用…", 12, UI.Sub);
        private readonly Border loadingTrack;
        private readonly Border loadingRunner;
        private readonly DispatcherTimer debounce;
        private readonly HashSet<string> existingTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<FilterChip> filterChips = new List<FilterChip>();
        private readonly Button refreshBtn;
        private string sourceFilter = "all";
        private List<FoundApp> all;
        private List<ScanItem> visibleItems = new List<ScanItem>();
        private ScanItem selectedItem;
        private string error;
        private bool closed;
        private bool scanning;
        internal FoundApp Selection;

        internal ScanSheet() : this(null) { }

        internal ScanSheet(Library lib) : base("扫描应用", 564, 616)
        {
            if (lib != null)
            {
                foreach (var entry in lib.Entries)
                {
                    if ((entry.Kind == "app" || entry.Kind == "file" || entry.Kind == "folder") && !String.IsNullOrWhiteSpace(entry.Target))
                        existingTargets.Add(NormalizeTargetKey(entry.Target));
                }
            }

            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            debounce.Tick += delegate { debounce.Stop(); Refresh(); };

            refreshBtn = UI.IconBtn("reset", "刷新", delegate { StartScan(true); }, 15);
            refreshBtn.Width = 36;
            refreshBtn.Height = 36;
            var searchRow = UI.Row(new double[] { -1, 0 }, UI.Search(search, "搜索应用名称"), UI.Margin(refreshBtn, 8, 0, 0, 0));

            var filterRow = UI.H();
            string[] fKeys = { "all", "menu", "uwp" };
            string[] fNames = { "全部", "开始菜单", "Windows 应用" };
            for (int i = 0; i < fKeys.Length; i++)
            {
                string fk = fKeys[i];
                var lbl = UI.T(fNames[i], 11.5, UI.Sub, true);
                var btn = UI.Btn(lbl, delegate { sourceFilter = fk; RefreshFilterChips(); Refresh(); }, "normal");
                btn.Height = 25;
                btn.Padding = new Thickness(10, 0, 10, 0);
                btn.Margin = new Thickness(0, 0, i == fKeys.Length - 1 ? 0 : 6, 0);
                filterChips.Add(new FilterChip { Key = fk, Btn = btn, Label = lbl });
                filterRow.Children.Add(btn);
            }
            RefreshFilterChips();

            loadingRunner = new Border {
                Width = 120, Height = 2, CornerRadius = new CornerRadius(1),
                Background = UI.Beam(UI.Gold), HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(-120, 0)
            };
            loadingTrack = new Border {
                Height = 2, CornerRadius = new CornerRadius(1), Background = UI.B("#1E242E"),
                ClipToBounds = true, Child = loadingRunner, Margin = new Thickness(0, 6, 0, 0)
            };

            ConfigureListBox();
            var listFrame = UI.Box(listBox, UI.Input, 8, UI.Line);

            Add(
                UI.Margin(searchRow, 0, 2, 0, 8),
                filterRow,
                UI.Margin(status, 2, 8, 0, 0),
                loadingTrack,
                UI.Margin(listFrame, 0, 6, 0, 0)
            );

            search.TextChanged += delegate {
                debounce.Stop();
                if (search.Text.Length == 0) Refresh();
                else debounce.Start();
            };
            Footer("下一步", delegate { if (Selection != null) Accept(); });
            confirm.IsEnabled = false;

            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Down || e.Key == Key.Up)
                {
                    if (visibleItems.Count == 0) return;
                    e.Handled = true;
                    int cur = selectedItem == null ? -1 : visibleItems.IndexOf(selectedItem);
                    int next = e.Key == Key.Down
                        ? Math.Min(visibleItems.Count - 1, cur < 0 ? 0 : cur + 1)
                        : Math.Max(0, cur < 0 ? visibleItems.Count - 1 : cur - 1);
                    SelectItem(visibleItems[next], true);
                    return;
                }
                if (e.Key == Key.Enter && Selection != null) { e.Handled = true; Accept(); }
            };
            Closed += delegate { closed = true; debounce.Stop(); };
            Loaded += delegate {
                search.Focus();
                StartScan(false);
            };
        }

        private static string NormalizeTargetKey(string target)
        {
            if (AppCatalog.Packaged(target)) return target.Trim();
            try { return Path.GetFullPath(target).TrimEnd('\\'); }
            catch (Exception) { return target.Trim().TrimEnd('\\'); }
        }

        private void RefreshFilterChips()
        {
            foreach (var chip in filterChips)
            {
                bool active = chip.Key == sourceFilter;
                chip.Btn.Background = UI.B(active ? "#182231" : "#1A1E24");
                chip.Btn.BorderBrush = UI.B(active ? "#3E587D" : UI.Line);
                chip.Label.Foreground = UI.B(active ? UI.GoldLight : UI.Sub);
            }
        }

        private void SetLoading(bool active)
        {
            scanning = active;
            refreshBtn.IsEnabled = !active;
            loadingTrack.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            var tt = (TranslateTransform)loadingRunner.RenderTransform;
            if (active)
            {
                var anim = new DoubleAnimation(-120, 520, TimeSpan.FromMilliseconds(1050)) { RepeatBehavior = RepeatBehavior.Forever };
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            else
            {
                tt.BeginAnimation(TranslateTransform.XProperty, null);
            }
        }

        private void StartScan(bool forceRefresh)
        {
            if (scanning) return;
            error = null;
            if (forceRefresh) { all = null; listBox.ItemsSource = null; visibleItems.Clear(); Selection = null; selectedItem = null; confirm.IsEnabled = false; }
            status.Text = "正在读取开始菜单和已安装应用…";
            SetLoading(true);
            var worker = new Thread(new ThreadStart(delegate {
                List<FoundApp> found = null;
                string err = null;
                try { found = AppCatalog.Scan(forceRefresh); }
                catch (Exception ex) { err = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (closed) return;
                    all = found;
                    error = err;
                    SetLoading(false);
                    Refresh();
                }));
            }));
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        private void ConfigureListBox()
        {
            listBox.Height = Height - 294;
            listBox.Background = Brushes.Transparent;
            listBox.BorderThickness = new Thickness(0);
            listBox.Padding = new Thickness(6);
            listBox.Focusable = false;
            listBox.IsTextSearchEnabled = false;
            VirtualizingStackPanel.SetIsVirtualizing(listBox, true);
            VirtualizingStackPanel.SetVirtualizationMode(listBox, VirtualizationMode.Standard);
            ScrollViewer.SetCanContentScroll(listBox, true);
            ScrollViewer.SetHorizontalScrollBarVisibility(listBox, ScrollBarVisibility.Disabled);

            const string itemContainerXaml =
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"ListBoxItem\">" +
                "<Setter Property=\"Focusable\" Value=\"False\"/>" +
                "<Setter Property=\"Padding\" Value=\"0\"/>" +
                "<Setter Property=\"Margin\" Value=\"0\"/>" +
                "<Setter Property=\"HorizontalContentAlignment\" Value=\"Stretch\"/>" +
                "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"ListBoxItem\">" +
                "<ContentPresenter HorizontalAlignment=\"Stretch\"/>" +
                "</ControlTemplate></Setter.Value></Setter></Style>";
            listBox.ItemContainerStyle = (Style)XamlReader.Parse(itemContainerXaml);

            const string templateXaml =
                "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
                "<Button ToolTip=\"{Binding Path}\" Background=\"{Binding RowBg}\" BorderBrush=\"{Binding RowBorder}\" " +
                "BorderThickness=\"1\" Height=\"42\" Padding=\"6,0,8,0\" Margin=\"0,1,0,1\" HorizontalContentAlignment=\"Stretch\" Tag=\"bare\">" +
                "<Grid><Grid.ColumnDefinitions>" +
                "<ColumnDefinition Width=\"8\"/><ColumnDefinition Width=\"30\"/><ColumnDefinition Width=\"*\"/>" +
                "<ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"22\"/>" +
                "</Grid.ColumnDefinitions>" +
                "<Border Grid.Column=\"0\" Width=\"3\" Height=\"18\" CornerRadius=\"1.5\" Background=\"{Binding BarBrush}\" VerticalAlignment=\"Center\"/>" +
                "<Border Grid.Column=\"1\" Width=\"26\" Height=\"26\" CornerRadius=\"6\" Background=\"{Binding BadgeBg}\" BorderBrush=\"{Binding BadgeBorder}\" BorderThickness=\"1\" VerticalAlignment=\"Center\">" +
                "<Grid>" +
                "<Image Source=\"{Binding Icon}\" Width=\"18\" Height=\"18\" Stretch=\"Uniform\" Visibility=\"{Binding IconVisibility}\"/>" +
                "<Viewbox Width=\"14\" Height=\"14\" Visibility=\"{Binding GlyphVisibility}\">" +
                "<Path Data=\"M3,4 H21 V20 H3 Z M3,9 H21 M7,6.5 H7.3\" Stroke=\"{Binding TintBrush}\" StrokeThickness=\"1.9\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox></Grid></Border>" +
                "<TextBlock Grid.Column=\"2\" Text=\"{Binding Name}\" FontSize=\"13\" Foreground=\"#ECEFF4\" Margin=\"8,0,8,0\" TextTrimming=\"CharacterEllipsis\" VerticalAlignment=\"Center\"/>" +
                "<Border Grid.Column=\"3\" Background=\"#182D26\" BorderBrush=\"#346B57\" BorderThickness=\"1\" CornerRadius=\"4\" Padding=\"6,1,6,1.5\" Margin=\"0,0,8,0\" VerticalAlignment=\"Center\" Visibility=\"{Binding AddedVisibility}\">" +
                "<TextBlock Text=\"已添加\" FontSize=\"10.5\" FontWeight=\"SemiBold\" Foreground=\"#56C296\" VerticalAlignment=\"Center\"/>" +
                "</Border>" +
                "<TextBlock Grid.Column=\"4\" Text=\"{Binding SourceLabel}\" FontSize=\"11\" Foreground=\"#828C9B\" Margin=\"0,0,10,0\" VerticalAlignment=\"Center\"/>" +
                "<Grid Grid.Column=\"5\" Width=\"22\" Height=\"22\" VerticalAlignment=\"Center\">" +
                "<Viewbox Width=\"14\" Height=\"14\" Visibility=\"{Binding ChevronVisibility}\">" +
                "<Path Data=\"M9,5 L16,12 9,19\" Stroke=\"#828C9B\" StrokeThickness=\"1.75\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox>" +
                "<Viewbox Width=\"15\" Height=\"15\" Visibility=\"{Binding CheckVisibility}\">" +
                "<Path Data=\"M4,12 L10,18 20,6\" Stroke=\"#56C296\" StrokeThickness=\"2.2\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox></Grid>" +
                "</Grid></Button></DataTemplate>";
            listBox.ItemTemplate = (DataTemplate)XamlReader.Parse(templateXaml);

            listBox.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) {
                var btn = e.OriginalSource as Button;
                if (btn == null) return;
                var item = btn.DataContext as ScanItem;
                if (item != null) SelectItem(item, false);
            }));
            listBox.AddHandler(Control.MouseDoubleClickEvent, new MouseButtonEventHandler(delegate(object sender, MouseButtonEventArgs e) {
                DependencyObject d = e.OriginalSource as DependencyObject;
                while (d != null && !(d is Button)) d = VisualTreeHelper.GetParent(d);
                var btn = d as Button;
                if (btn == null) return;
                var item = btn.DataContext as ScanItem;
                if (item != null) { SelectItem(item, false); Accept(); }
            }));
            listBox.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate {
                QueueVisibleIcons();
            }));
            listBox.ItemContainerGenerator.StatusChanged += delegate {
                if (listBox.ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated)
                    QueueVisibleIcons();
            };
        }

        private void QueueVisibleIcons()
        {
            if (closed) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate {
                if (closed) return;
                foreach (ScanItem item in visibleItems)
                {
                    if (item.IconTried) continue;
                    var container = listBox.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem;
                    if (container == null) continue;
                    QueueIconLoad(item);
                }
            }));
        }

        private void QueueIconLoad(ScanItem item)
        {
            item.IconTried = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate {
                if (closed || item.Icon != null) return;
                ImageSource img = null;
                try
                {
                    if (item.Packaged) img = AppCatalog.PackagedIcon(item.Path);
                    else if (File.Exists(item.Path))
                    {
                        string src = AppCatalog.IconSource(item.Path);
                        string ext = Path.GetExtension(src).ToLowerInvariant();
                        if (ext == ".exe" || ext == ".lnk" || ext == ".ico")
                        {
                            using (var ico = ext == ".ico" ? new System.Drawing.Icon(src, 32, 32) : System.Drawing.Icon.ExtractAssociatedIcon(src))
                                img = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        }
                    }
                    if (img != null) img.Freeze();
                }
                catch (Exception) { img = null; }
                if (!closed && img != null) item.Icon = img;
            }));
        }

        private void SelectItem(ScanItem item, bool scroll)
        {
            if (selectedItem != null && selectedItem != item) selectedItem.IsSelected = false;
            selectedItem = item;
            item.IsSelected = true;
            Selection = item.App;
            listBox.SelectedItem = item;
            confirm.IsEnabled = true;
            if (scroll) listBox.ScrollIntoView(item);
        }

        private void Refresh()
        {
            if (closed) return;
            if (error != null) { status.Text = "扫描失败，请使用浏览功能。"; message.Text = error; return; }
            if (all == null) return;

            confirm.IsEnabled = false;
            Selection = null;
            selectedItem = null;

            string query = search.Text.Trim();
            var filtered = all.Where(a => {
                bool packaged = AppCatalog.Packaged(a.Path);
                if (sourceFilter == "menu" && packaged) return false;
                if (sourceFilter == "uwp" && !packaged) return false;
                return query == "" || a.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
            }).ToList();

            visibleItems = filtered.Select(a => new ScanItem {
                App = a,
                Packaged = AppCatalog.Packaged(a.Path),
                AlreadyAdded = existingTargets.Contains(NormalizeTargetKey(a.Path))
            }).ToList();

            status.Text = visibleItems.Count == 0
                ? "未找到匹配应用，也可在添加战备时手动浏览。"
                : "找到 " + visibleItems.Count + " 个应用，选中后点击下一步或按回车继续。";

            listBox.ItemsSource = visibleItems;
            if (visibleItems.Count > 0) listBox.ScrollIntoView(visibleItems[0]);
            UI.SlideIn(listBox, 0, 4, 130, 0.72);
            QueueVisibleIcons();
        }
    }

    internal sealed class PracticeSheet : Sheet
    {
        private readonly Preferences prefs;
        private readonly List<Entry> pool = new List<Entry>();
        private readonly Random rng = new Random();
        private readonly Border diagDot = UI.Dot(UI.Mint, 7);
        private readonly TextBlock diagText = UI.T("", 12, UI.Sub, true);
        private readonly TextBlock info = UI.T("等待呼叫", 13, UI.Sub, true);
        private readonly Border infoDot = UI.Dot(UI.Muted, 7);
        private readonly Border tray = UI.Box(null, UI.Input, 8, UI.LineStrong);
        private readonly Border scoreBadge;
        private readonly TextBlock scoreText = UI.T("已匹配 0 次", 11.5, UI.Muted, true);
        private readonly Border targetBar;
        private readonly ContentControl targetIconHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock targetNameText = UI.T("", 13, UI.Text, true);
        private readonly ContentControl targetHintHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        private readonly Button hintToggleBtn;
        private readonly DispatcherTimer advanceTimer;
        private Entry currentTarget;
        private bool showHint;
        private bool windowActive = true;
        private ListeningState lastDiagState = ListeningState.Ready;
        private long lastDiagGap;
        private int hits;
        private string prevCode = "";

        internal PracticeSheet(Preferences p) : this(p, null) { }

        internal PracticeSheet(Preferences p, Library lib) : base("呼叫练习", 522, HasUsableEntries(lib) ? 512 : 446)
        {
            prefs = p;
            if (lib != null)
            {
                foreach (var entry in lib.Entries)
                {
                    Category g = lib.Groups.FirstOrDefault(c => c.Id == entry.Group);
                    if (g != null && lib.HasUsablePrefix(g)) pool.Add(entry);
                }
            }

            advanceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            advanceTimer.Tick += delegate { advanceTimer.Stop(); PickNextTarget(); };

            string hotkey = TriggerLabel(p);
            string how = Desktop.Mode(p) + " " + hotkey + "，用 WASD 选择分类，再输入展开列表中的方向。" +
                (p.Mode == "hold" ? "松开呼叫键完成。" : "") + "按其他键取消。";

            var guide = UI.Row(new double[] { 2, -1 },
                new Border { Background = UI.B(UI.Gold), CornerRadius = new CornerRadius(1) },
                UI.Margin(UI.V(
                    UI.Wrap(how, 13, UI.Text),
                    UI.Margin(UI.Wrap("这里仅显示匹配结果，不会打开程序或执行操作。", 12, UI.Muted), 0, 3)), 11, 0, 0, 0));

            var diagBar = UI.Box(
                UI.Margin(UI.H(diagDot, UI.Margin(diagText, 8)), 11, 6, 11, 6),
                "#121519", 6, UI.Line);
            SetDiagnostic(ListeningState.Ready, 0);

            if (pool.Count > 0)
            {
                hintToggleBtn = UI.Btn(UI.H(UI.Glyph("eye", 12.5, UI.Sub), UI.Margin(UI.T("显示提示", 11.5, UI.Sub), 4)), ToggleHint, "normal");
                hintToggleBtn.Height = 26;
                hintToggleBtn.Padding = new Thickness(8, 0, 8, 0);
                var nextBtn = UI.Btn(UI.T("换一个", 11.5, UI.Sub), delegate { advanceTimer.Stop(); PickNextTarget(); }, "normal");
                nextBtn.Height = 26;
                nextBtn.Padding = new Thickness(8, 0, 8, 0);
                var leftTarget = UI.Row(new double[] { 0, 0, 0, -1 },
                    UI.Glyph("target", 14, UI.Gold, 1.9),
                    UI.Margin(UI.T("目标：", 12, UI.Muted), 6, 0, 4),
                    targetIconHost,
                    UI.Margin(targetNameText, 6, 0, 8));
                var targetTop = UI.Row(new double[] { -1, 0, 0 }, leftTarget, UI.Margin(hintToggleBtn, 0, 0, 6), nextBtn);
                targetBar = UI.Box(UI.Margin(UI.V(targetTop, targetHintHost), 11, 8, 11, 8), "#12171F", 7, UI.LineStrong);
                PickNextTarget();
            }

            tray.Height = 128;
            tray.Child = IdlePrompt();

            info.TextTrimming = TextTrimming.CharacterEllipsis;
            info.HorizontalAlignment = HorizontalAlignment.Left;
            var statusRow = UI.Row(new double[] { 15, -1 }, infoDot, info);
            statusRow.HorizontalAlignment = HorizontalAlignment.Stretch;

            Add(UI.Margin(guide, 0, 2, 0, 12), UI.Margin(diagBar, 0, 0, 0, 10));
            if (targetBar != null) Add(UI.Margin(targetBar, 0, 0, 0, 10));
            Add(tray, UI.Margin(statusRow, 0, 12, 0, 2));

            scoreBadge = UI.Pill(UI.Margin(scoreText, 10, 3, 10, 3), UI.LineStrong, 60, 120, 10);
            scoreBadge.HorizontalAlignment = HorizontalAlignment.Left;
            Footer("结束练习", Accept, scoreBadge, false, false, false);

            Activated += delegate { windowActive = true; ApplyDiagnostic(); };
            Deactivated += delegate { windowActive = false; ApplyDiagnostic(); };
            Closed += delegate { advanceTimer.Stop(); };
        }

        private static bool HasUsableEntries(Library lib)
        {
            if (lib == null) return false;
            return lib.Entries.Any(e => {
                Category g = lib.Groups.FirstOrDefault(c => c.Id == e.Group);
                return g != null && lib.HasUsablePrefix(g);
            });
        }

        private void ToggleHint()
        {
            showHint = !showHint;
            hintToggleBtn.Content = UI.H(
                UI.Glyph(showHint ? "eye-off" : "eye", 12.5, showHint ? UI.GoldLight : UI.Sub),
                UI.Margin(UI.T(showHint ? "隐藏提示" : "显示提示", 11.5, showHint ? UI.GoldLight : UI.Sub), 4));
            RenderTargetHint();
        }

        private void PickNextTarget()
        {
            if (pool.Count == 0 || targetBar == null) return;
            Entry next = pool[rng.Next(pool.Count)];
            if (pool.Count > 1 && currentTarget != null)
            {
                for (int tries = 0; tries < 6 && next.Id == currentTarget.Id; tries++)
                    next = pool[rng.Next(pool.Count)];
            }
            currentTarget = next;
            targetIconHost.Content = UI.EntryIcon(currentTarget, 20);
            targetNameText.Text = currentTarget.Name;
            targetBar.BorderBrush = UI.B(UI.LineStrong);
            targetBar.Background = UI.B("#12171F");
            RenderTargetHint();
            UI.Pop(targetIconHost, 0.80, 130);
        }

        private void RenderTargetHint()
        {
            if (targetBar == null) return;
            if (!showHint || currentTarget == null)
            {
                targetHintHost.Content = null;
                targetHintHost.Visibility = Visibility.Collapsed;
                return;
            }
            var seq = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < currentTarget.Code.Length; i++)
                seq.Children.Add(UI.Margin(UI.Keycap(currentTarget.Code[i], KeycapState.Idle, 18), 0, 0, i == currentTarget.Code.Length - 1 ? 0 : 3));
            targetHintHost.Content = UI.Margin(UI.H(UI.T("指令提示", 11, UI.Muted), UI.Margin(seq, 8, 0, 0, 0)), 20, 7, 0, 0);
            targetHintHost.Visibility = Visibility.Visible;
        }

        private static string TriggerLabel(Preferences p)
        {
            return p.Trigger == 17 && p.Modifiers == 0 ? "任意 Ctrl" : Desktop.Hotkey(p);
        }

        private static UIElement IdlePrompt()
        {
            var top = UI.Center(KeyTile("W", 'W'));
            var bottom = UI.Center(UI.H(
                KeyTile("A", 'A'),
                UI.Margin(KeyTile("S", 'S'), 8),
                UI.Margin(KeyTile("D", 'D'), 8)));
            var dpad = UI.Center(UI.V(top, UI.Margin(bottom, 0, 6)));
            dpad.VerticalAlignment = VerticalAlignment.Center;
            return dpad;
        }

        private static Border KeyTile(string letter, char dir)
        {
            var content = UI.Row(new double[] { 0, 0 },
                UI.Mono(letter, 12, UI.Sub, true),
                UI.Margin(UI.SolidArrow(dir, 13, UI.Text), 6));
            var tile = new Border {
                Child = UI.Center(content),
                Width = 54,
                Height = 36,
                Background = UI.Grad("#22262C", "#171A1F"),
                BorderBrush = UI.B("#3E4650"),
                BorderThickness = new Thickness(1, 1, 1, 2),
                CornerRadius = new CornerRadius(5),
                SnapsToDevicePixels = true
            };
            return tile;
        }

        internal void SetDiagnostic(ListeningState state, long gapMs)
        {
            lastDiagState = state;
            lastDiagGap = gapMs;
            ApplyDiagnostic();
        }

        private void ApplyDiagnostic()
        {
            if (!windowActive)
            {
                diagDot.Background = UI.B(UI.Amber);
                diagText.Text = "练习窗口未激活 · 点击此窗口继续练习";
                diagText.Foreground = UI.B(UI.Amber);
                return;
            }
            ListeningState state = lastDiagState;
            long gapMs = lastDiagGap;
            string hotkey = TriggerLabel(prefs);
            string color = UI.Mint;
            string text;
            switch (state)
            {
                case ListeningState.WaitingDouble:
                    color = UI.Gold;
                    text = "已收到第 1 次按键，请在 500 ms 内再按一次";
                    break;
                case ListeningState.PausedManual:
                    color = UI.Amber;
                    text = "监听已手动暂停，请先恢复呼叫";
                    break;
                case ListeningState.PausedFullScreen:
                    color = UI.Amber;
                    text = "当前被全屏策略暂停 · 可在设置中关闭自动暂停";
                    break;
                case ListeningState.PausedModal:
                    color = UI.Muted;
                    text = "当前有其他弹窗打开，监听临时暂停";
                    break;
                case ListeningState.Practice:
                    color = UI.Gold;
                    text = gapMs > 0
                        ? "双击触发间隔：" + gapMs + " ms · 监听正常"
                        : "监听正常 · 正在接收 " + hotkey;
                    break;
                default:
                    color = UI.Mint;
                    text = gapMs > 0
                        ? "监听正常 · 上次双击间隔 " + gapMs + " ms"
                        : "监听正常 · 请按 " + hotkey;
                    break;
            }
            diagDot.Background = UI.B(color);
            diagText.Text = text;
            diagText.Foreground = UI.B(state == ListeningState.PausedModal ? UI.Muted : state == ListeningState.Ready ? UI.Sub : color);
        }

        internal void State(bool active, string code, bool wrong, Entry result, Category group)
        {
            bool hitTarget = result != null && currentTarget != null && result.Id == currentTarget.Id;
            if (result != null)
            {
                hits++;
                scoreText.Text = "已匹配 " + hits + " 次";
                scoreText.Foreground = UI.B(UI.Mint);
                scoreBadge.Background = UI.Alpha(UI.Mint, 22);
                scoreBadge.BorderBrush = UI.Alpha(UI.Mint, 68);
                UI.Pop(scoreBadge, 0.84, 145);
                if (hitTarget && targetBar != null)
                {
                    targetBar.BorderBrush = UI.B("#3B8B6C");
                    targetBar.Background = UI.B("#10211B");
                    advanceTimer.Stop();
                    advanceTimer.Start();
                }
            }
            info.Text = result != null ? (hitTarget ? "命中目标 · " : "匹配成功 · ") + result.Name
                : !active ? "已取消或指令不完整"
                : group == null ? (wrong ? "前缀不匹配，请重试" : "选择分类")
                : group.Name + (wrong ? " · 请重新输入后续方向" : " · 输入后续方向");
            string color = result != null ? UI.Mint : wrong ? UI.Red : active ? UI.Gold : UI.Sub;
            info.Foreground = UI.B(color);
            infoDot.Background = UI.B(color);

            tray.BorderBrush = UI.B(result != null ? "#3B8B6C" : wrong ? "#A35256" : active ? "#436088" : UI.LineStrong);
            tray.Background = UI.B(result != null ? "#10211B" : wrong ? "#201316" : UI.Input);

            if (result != null)
            {
                var icon = UI.EntryIcon(result, 32);
                var nameText = UI.T(result.Name, 14, UI.Text, true);
                nameText.ToolTip = result.Name;
                var badge = UI.Pill(UI.Margin(UI.H(UI.Glyph("check", 11.5, UI.InkDark, 2.5), UI.Margin(UI.T(hitTarget ? "命中目标" : "已确认", 11, UI.InkDark, true), 4)), 8, 2.5, 9, 2.5),
                    UI.Mint, 220, 255, 9);

                var topRow = UI.Row(new double[] { 32, -1, 0 },
                    icon,
                    UI.Margin(nameText, 10, 0, 10),
                    badge);
                topRow.HorizontalAlignment = HorizontalAlignment.Center;
                topRow.MaxWidth = 420;

                var caps = UI.Center(UI.Sequence(result.Code, result.Code.Length, 28, true, true, -1, true));
                var stage = UI.Margin(UI.V(topRow, UI.Margin(caps, 0, 12)), 16, 0, 16);
                stage.VerticalAlignment = VerticalAlignment.Center;
                tray.Child = stage;
                UI.Pop(tray, 1.03, 145);
                UI.Pop(icon, 0.76, 155);
                UI.Pop(badge, 0.76, 165);
            }
            else if (code.Length > 0)
            {
                int popIdx = !wrong && code.Length > prevCode.Length ? code.Length - 1 : -1;
                tray.Child = UI.Center(UI.Sequence(code, code.Length, 32, true, false, popIdx));
                if (wrong) UI.Shake(tray, 5.5, 135);
            }
            else
            {
                tray.Child = IdlePrompt();
                if (wrong) UI.Shake(tray, 5.5, 135);
            }
            prevCode = active ? code : "";
        }
    }
}
