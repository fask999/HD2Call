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
        private readonly TextBlock help = UI.Wrap("", 11.5, UI.Muted);
        private readonly StackPanel presetRow = UI.H();
        private readonly List<ChipItem> chips = new List<ChipItem>();
        private readonly List<PosChip> posChips = new List<PosChip>();
        private readonly Border screenHudIndicator = new Border {
            Width = 32, Height = 18, CornerRadius = new CornerRadius(3),
            Background = UI.B("#48FFFFFF"), BorderBrush = UI.B("#D8FFFFFF"), BorderThickness = new Thickness(1)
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

        internal SettingsSheet(Preferences options) : base("设置", 508, 678)
        {
            prefs = options;
            selectedPos = Rules.NormalizeOverlayPosition(prefs.OverlayPosition);
            mode = Options(new[] { "长按", "点按", "双击" }, Array.IndexOf(modes, prefs.Mode));
            animation = Options(new[] { "快速淡入淡出", "边缘滑入", "无动画" }, Array.IndexOf(animations, prefs.Animation));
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

            Version ver = Assembly.GetExecutingAssembly().GetName().Version;
            string verText = ver != null ? ("v" + ver.Major + "." + ver.Minor + "." + ver.Build) : "v1.3.4";
            var version = UI.Margin(UI.Row(new double[] { -1, 0 },
                UI.T("HD2Call", 11.5, UI.Muted),
                UI.T(verText, 11.5, UI.Dim)), 0, 4, 0, 0);

            Add(
                SectionTitle("触发与快捷键", 0, 2),
                Pair(Label("呼叫方式", mode, 4, 5), Label("呼叫快捷键", trigger, 4, 5)),
                UI.Margin(UI.Row(new double[] { 0, -1 },
                    UI.Margin(UI.T("快捷选择", 11.5, UI.Muted), 0, 0, 10),
                    presetRow), 0, 10, 0, 0),
                UI.Margin(help, 0, 10, 0, 2),
                UI.Margin(UI.Divider("#10FFFFFF"), 0, 14, 0, 12),
                SectionTitle("浮窗与系统", 0, 2),
                Label("呼叫浮窗动画", animation, 4, 5),
                Label("呼叫浮窗位置", posPicker, 10, 4),
                UI.Margin(pauseFullScreen, 0, 12, 0, 4),
                UI.Margin(startup, 0, 2, 0, 2),
                UI.Margin(UI.Wrap("关闭主窗口后，HD2Call 会继续驻留在系统托盘。", 11.5, UI.Muted), 0, 6, 0, 0),
                UI.Margin(UI.Divider("#10FFFFFF"), 0, 12, 0, 8),
                version
            );

            var reset = UI.Btn(UI.H(UI.Glyph("reset", 12.5, UI.Sub, 1.55), UI.Margin(UI.T("恢复默认", 12, UI.Sub), 6)), delegate {
                ApplyTrigger(165, 0);
                mode.SelectedIndex = 0;
            }, "bare");
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            Footer("保存设置", Save, reset);
        }

        private FrameworkElement BuildPositionPicker()
        {
            var screenCanvas = new Grid { Margin = new Thickness(7) };
            screenCanvas.Children.Add(screenHudIndicator);
            var screenBox = UI.BoxBrush(screenCanvas, UI.B("#3A000000"), 6, UI.B("#1CFFFFFF"));
            screenBox.Width = 142;
            screenBox.Height = 72;
            var stand = new Border { Width = 40, Height = 2.5, CornerRadius = new CornerRadius(1.25), Background = UI.B("#24FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            var monitor = UI.V(screenBox, stand);

            var topRow = UI.H();
            var botRow = UI.H();
            posChips.Clear();
            for (int i = 0; i < Rules.OverlayPositions.Length; i++)
            {
                string pos = Rules.OverlayPositions[i];
                string label = Rules.OverlayPositionNames[i];
                var lbl = UI.T(label, 11.5, UI.Sub, false);
                var btn = UI.Btn(lbl, null, "normal");
                btn.Height = 27;
                btn.Padding = new Thickness(10, 0, 10, 0);
                btn.Margin = new Thickness(0, 0, (i == 2 || i == 4) ? 0 : 6, 0);
                btn.Click += delegate { selectedPos = pos; RefreshPositionPicker(true); };
                AutomationProperties.SetName(btn, "浮窗位置 " + label);
                posChips.Add(new PosChip { Pos = pos, Btn = btn, Label = lbl });
                if (i < 3) topRow.Children.Add(btn);
                else botRow.Children.Add(btn);
            }

            var buttonsCol = UI.V(topRow, UI.Margin(botRow, 0, 6, 0, 0));
            buttonsCol.VerticalAlignment = VerticalAlignment.Center;
            RefreshPositionPicker(false);
            return UI.Row(new double[] { 142, -1 }, monitor, UI.Margin(buttonsCol, 16, 0, 0, 0));
        }

        private void RefreshPositionPicker(bool animate)
        {
            foreach (var chip in posChips)
            {
                bool active = chip.Pos == selectedPos;
                chip.Btn.Background = UI.B(active ? "#1DFFFFFF" : "#0AFFFFFF");
                chip.Btn.BorderBrush = UI.B(active ? "#42FFFFFF" : "#14FFFFFF");
                chip.Label.Foreground = UI.B(active ? UI.Text : UI.Sub);
                chip.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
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
            if (animate) UI.Pop(screenHudIndicator, 0.82, 120);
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
                var lbl = UI.T(def.Name, 11.5, UI.Sub, false);
                var btn = UI.Btn(lbl, null, "normal");
                btn.Height = 25;
                btn.Padding = new Thickness(9, 0, 9, 0);
                btn.Margin = new Thickness(0, 0, i == items.Length - 1 ? 0 : 6, 0);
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
            UI.Pop(trigger, 0.97, 115);
        }

        private void RefreshChips()
        {
            foreach (var chip in chips)
            {
                bool active = trigger.Trigger == chip.Key && trigger.Mask == chip.Mask;
                chip.Btn.Background = UI.B(active ? "#1DFFFFFF" : "#0AFFFFFF");
                chip.Btn.BorderBrush = UI.B(active ? "#42FFFFFF" : "#14FFFFFF");
                chip.Label.Foreground = UI.B(active ? UI.Text : UI.Sub);
                chip.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private void UpdateHelp(bool animate)
        {
            help.Text = (mode.SelectedIndex == 0 ? "按住呼叫键" : mode.SelectedIndex == 1 ? "点按呼叫键" : "500 毫秒内连按两次呼叫键") +
                "，用 WASD 输入分类前缀，展开后输入剩余方向。" +
                (mode.SelectedIndex == 0 ? "松开呼叫键执行。" : "匹配后立即执行。") + "按其他任意键取消。";
            if (animate) UI.SlideIn(help, 0, 3, 120, 0.55);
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
            internal int IconTriedGen;
            public FoundApp App { get; set; }
            public string Name { get { return App.Name; } }
            public string Path { get { return App.Path; } }
            public bool Packaged { get; set; }
            public bool AlreadyAdded { get; set; }
            public string SourceLabel { get { return Packaged ? "Windows 应用" : "开始菜单"; } }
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
                    Notify("RowBg");
                    Notify("CheckVisibility");
                    Notify("ChevronVisibility");
                }
            }
            public Brush RowBg { get { return isSelected ? UI.B("#16FFFFFF") : Brushes.Transparent; } }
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
            internal string BaseName;
            internal Button Btn;
            internal TextBlock Label;
        }

        private readonly TextBox search = new TextBox();
        private readonly ListBox listBox = new ListBox();
        private readonly TextBlock status = UI.T("正在读取开始菜单和已安装应用…", 11.5, UI.Muted);
        private readonly Border loadingTrack;
        private readonly Border loadingRunner;
        private readonly DispatcherTimer debounce;
        private readonly HashSet<string> existingTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<FilterChip> filterChips = new List<FilterChip>();
        private readonly Button refreshBtn;
        private readonly Button hideAddedBtn;
        private readonly TextBlock hideAddedLabel;
        private readonly FrameworkElement hideAddedIcon;
        private string sourceFilter = "all";
        private bool hideAdded;
        private List<ScanItem> allItems;
        private List<ScanItem> visibleItems = new List<ScanItem>();
        private ScanItem selectedItem;
        private string error;
        private volatile bool closed;
        private bool scanning;
        private int scanGen;
        private volatile int iconGen;
        internal FoundApp Selection;

        internal ScanSheet() : this(null) { }

        internal ScanSheet(Library lib) : base("扫描应用", 548, 598)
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

            refreshBtn = UI.IconBtn("reset", "刷新", delegate { StartScan(true); }, 14, UI.Muted);
            refreshBtn.Width = 34;
            refreshBtn.Height = 34;
            var searchRow = UI.Row(new double[] { -1, 0 }, UI.Search(search, "搜索应用名称"), UI.Margin(refreshBtn, 8, 0, 0, 0));

            var chipPanel = UI.H();
            string[] fKeys = { "all", "menu", "uwp" };
            string[] fNames = { "全部", "开始菜单", "Windows 应用" };
            for (int i = 0; i < fKeys.Length; i++)
            {
                string fk = fKeys[i];
                var lbl = UI.T(fNames[i], 11.5, UI.Sub, false);
                var btn = UI.Btn(lbl, delegate { sourceFilter = fk; RefreshFilterChips(); Refresh(); }, "normal");
                btn.Height = 25;
                btn.Padding = new Thickness(9, 0, 9, 0);
                btn.Margin = new Thickness(0, 0, i == fKeys.Length - 1 ? 0 : 6, 0);
                filterChips.Add(new FilterChip { Key = fk, BaseName = fNames[i], Btn = btn, Label = lbl });
                chipPanel.Children.Add(btn);
            }
            hideAddedIcon = UI.Glyph("eye-off", 11.5, UI.Sub, 1.6);
            hideAddedLabel = UI.T("隐藏已添加", 11.5, UI.Sub, false);
            hideAddedBtn = UI.Btn(UI.H(hideAddedIcon, UI.Margin(hideAddedLabel, 5, 0, 0, 0)), delegate {
                hideAdded = !hideAdded;
                RefreshHideAddedVisual();
                UpdateFilterCounts();
                Refresh();
            }, "normal");
            hideAddedBtn.Height = 25;
            hideAddedBtn.Padding = new Thickness(9, 0, 9, 0);
            hideAddedBtn.ToolTip = "仅显示尚未加入战备列表的应用";
            AutomationProperties.SetName(hideAddedBtn, "隐藏已添加");
            var filterRow = UI.Row(new double[] { -1, 0 }, chipPanel, hideAddedBtn);
            RefreshFilterChips();
            RefreshHideAddedVisual();

            loadingRunner = new Border {
                Width = 110, Height = 1.5, CornerRadius = new CornerRadius(1),
                Background = UI.B("#80FFFFFF"), HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(-110, 0)
            };
            loadingTrack = new Border {
                Height = 1.5, CornerRadius = new CornerRadius(1), Background = UI.B("#12FFFFFF"),
                ClipToBounds = true, Child = loadingRunner, Margin = new Thickness(0, 6, 0, 0)
            };

            ConfigureListBox();
            var listFrame = UI.BoxBrush(listBox, UI.B("#32000000"), 8, UI.B("#16FFFFFF"));
            listFrame.ClipToBounds = true;

            Add(
                UI.Margin(searchRow, 0, 0, 0, 8),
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
                chip.Btn.Background = UI.B(active ? "#1DFFFFFF" : "#0AFFFFFF");
                chip.Btn.BorderBrush = UI.B(active ? "#3CFFFFFF" : "#14FFFFFF");
                chip.Label.Foreground = UI.B(active ? UI.Text : UI.Sub);
                chip.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private void RefreshHideAddedVisual()
        {
            hideAddedBtn.Background = UI.B(hideAdded ? "#246BD1A8" : "#0AFFFFFF");
            hideAddedBtn.BorderBrush = UI.B(hideAdded ? "#666BD1A8" : "#14FFFFFF");
            hideAddedLabel.Foreground = UI.B(hideAdded ? UI.Mint : UI.Sub);
            UI.SetGlyphColor(hideAddedIcon, hideAdded ? UI.Mint : UI.Sub);
        }

        private void UpdateFilterCounts()
        {
            if (allItems == null)
            {
                foreach (var chip in filterChips) chip.Label.Text = chip.BaseName;
                return;
            }
            int cAll = 0, cMenu = 0, cUwp = 0;
            foreach (var item in allItems)
            {
                if (hideAdded && item.AlreadyAdded) continue;
                cAll++;
                if (item.Packaged) cUwp++;
                else cMenu++;
            }
            foreach (var chip in filterChips)
            {
                int n = chip.Key == "menu" ? cMenu : chip.Key == "uwp" ? cUwp : cAll;
                chip.Label.Text = chip.BaseName + " (" + n + ")";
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
                var anim = new DoubleAnimation(-110, 500, TimeSpan.FromMilliseconds(1000)) { RepeatBehavior = RepeatBehavior.Forever };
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
            int gen = ++scanGen;
            error = null;
            if (forceRefresh)
            {
                allItems = null;
                iconGen++;
                listBox.ItemsSource = null;
                visibleItems.Clear();
                Selection = null;
                selectedItem = null;
                confirm.IsEnabled = false;
                UpdateFilterCounts();
            }
            status.Text = "正在读取开始菜单和已安装应用…";
            SetLoading(true);
            var worker = new Thread(new ThreadStart(delegate {
                List<FoundApp> found = null;
                string err = null;
                try { found = AppCatalog.Scan(forceRefresh); }
                catch (Exception ex) { err = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (closed || gen != scanGen) return;
                    allItems = found == null ? null : found.Select(a => new ScanItem {
                        App = a,
                        Packaged = AppCatalog.Packaged(a.Path),
                        AlreadyAdded = existingTargets.Contains(NormalizeTargetKey(a.Path))
                    }).ToList();
                    error = err;
                    SetLoading(false);
                    UpdateFilterCounts();
                    Refresh();
                }));
            }));
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        private void ConfigureListBox()
        {
            listBox.Height = Height - 282;
            listBox.Background = Brushes.Transparent;
            listBox.BorderThickness = new Thickness(0);
            listBox.Padding = new Thickness(5);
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

            // Clean unboxed list rows — no vertical colored stripe, no bordered icon boxes
            const string templateXaml =
                "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
                "<Button ToolTip=\"{Binding Path}\" Background=\"{Binding RowBg}\" BorderBrush=\"Transparent\" " +
                "BorderThickness=\"0\" Height=\"38\" Padding=\"9,0,9,0\" Margin=\"0,1,6,1\" HorizontalContentAlignment=\"Stretch\" Tag=\"bare\">" +
                "<Grid><Grid.ColumnDefinitions>" +
                "<ColumnDefinition Width=\"26\"/><ColumnDefinition Width=\"*\"/>" +
                "<ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"20\"/>" +
                "</Grid.ColumnDefinitions>" +
                "<Border Grid.Column=\"0\" Width=\"24\" Height=\"24\" CornerRadius=\"6\" Background=\"Transparent\" VerticalAlignment=\"Center\">" +
                "<Grid>" +
                "<Image Source=\"{Binding Icon}\" Width=\"20\" Height=\"20\" Stretch=\"Uniform\" Visibility=\"{Binding IconVisibility}\"/>" +
                "<Viewbox Width=\"14\" Height=\"14\" Visibility=\"{Binding GlyphVisibility}\">" +
                "<Path Data=\"M3.5,4.5 H20.5 V19.5 H3.5 Z M3.5,9.5 H20.5\" Stroke=\"#8E96A4\" StrokeThickness=\"1.55\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox></Grid></Border>" +
                "<TextBlock Grid.Column=\"1\" Text=\"{Binding Name}\" FontSize=\"13\" Foreground=\"#ECEFF4\" Margin=\"9,0,8,0\" TextTrimming=\"CharacterEllipsis\" VerticalAlignment=\"Center\"/>" +
                "<TextBlock Grid.Column=\"2\" Text=\"已添加\" FontSize=\"10.5\" Foreground=\"#6BD1A8\" Margin=\"0,0,10,0\" VerticalAlignment=\"Center\" Visibility=\"{Binding AddedVisibility}\"/>" +
                "<TextBlock Grid.Column=\"3\" Text=\"{Binding SourceLabel}\" FontSize=\"11\" Foreground=\"#848D9C\" Margin=\"0,0,8,0\" VerticalAlignment=\"Center\"/>" +
                "<Grid Grid.Column=\"4\" Width=\"18\" Height=\"18\" VerticalAlignment=\"Center\">" +
                "<Viewbox Width=\"12\" Height=\"12\" Visibility=\"{Binding ChevronVisibility}\">" +
                "<Path Data=\"M9.5,6 L15.5,12 9.5,18\" Stroke=\"#6A7382\" StrokeThickness=\"1.6\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox>" +
                "<Viewbox Width=\"13\" Height=\"13\" Visibility=\"{Binding CheckVisibility}\">" +
                "<Path Data=\"M5,12.5 L10,17.5 19,6.5\" Stroke=\"#6BD1A8\" StrokeThickness=\"2.1\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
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
            int gen = iconGen;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate {
                if (closed || gen != iconGen) return;
                foreach (ScanItem item in visibleItems)
                {
                    if (item.Icon != null || item.IconTriedGen == gen) continue;
                    var container = listBox.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem;
                    if (container == null) continue;
                    QueueIconLoad(item, gen);
                }
            }));
        }

        private void QueueIconLoad(ScanItem item, int gen)
        {
            item.IconTriedGen = gen;
            bool packaged = item.Packaged;
            string path = item.Path;
            ThreadPool.QueueUserWorkItem(delegate {
                if (closed || gen != iconGen || item.Icon != null) return;
                ImageSource img = null;
                try
                {
                    if (packaged) img = AppCatalog.PackagedIcon(path);
                    else if (File.Exists(path))
                    {
                        string src = AppCatalog.IconSource(path);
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
                if (closed || gen != iconGen || img == null) return;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate {
                    if (!closed && gen == iconGen && item.Icon == null) item.Icon = img;
                }));
            });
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
            if (allItems == null) return;

            iconGen++;
            confirm.IsEnabled = false;
            Selection = null;
            selectedItem = null;

            string query = search.Text.Trim();
            visibleItems = allItems.Where(item => {
                if (sourceFilter == "menu" && item.Packaged) return false;
                if (sourceFilter == "uwp" && !item.Packaged) return false;
                if (hideAdded && item.AlreadyAdded) return false;
                return query == "" || item.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
            }).ToList();

            status.Text = visibleItems.Count == 0
                ? (hideAdded ? "没有未添加的匹配应用，可关闭「隐藏已添加」或手动浏览。" : "未找到匹配应用，也可在添加战备时手动浏览。")
                : "找到 " + visibleItems.Count + " 个应用，选中后点击下一步或按回车继续。";

            listBox.ItemsSource = visibleItems;
            if (visibleItems.Count > 0) listBox.ScrollIntoView(visibleItems[0]);
            UI.SlideIn(listBox, 0, 4, 125, 0.72);
            QueueVisibleIcons();
        }
    }

    internal sealed class PracticeSheet : Sheet
    {
        private readonly Preferences prefs;
        private readonly List<Entry> pool = new List<Entry>();
        private readonly Random rng = new Random();
        private readonly Border diagDot = UI.Dot(UI.Mint, 5.5);
        private readonly TextBlock diagText = UI.T("", 11.5, UI.Sub, false);
        private readonly TextBlock info = UI.T("等待呼叫", 12.5, UI.Sub, false);
        private readonly Border infoDot = UI.Dot(UI.Muted, 5.5);
        private readonly Border tray = UI.BoxBrush(null, UI.B("#3A000000"), 8, UI.B("#18FFFFFF"));
        private readonly TextBlock scoreText = UI.T("已匹配 0 次", 11.5, UI.Muted, false);
        private readonly Border streakBadge;
        private readonly TextBlock streakText = UI.T("", 11, UI.Mint, true);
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
        private int streak;
        private string prevCode = "";

        internal PracticeSheet(Preferences p) : this(p, null) { }

        internal PracticeSheet(Preferences p, Library lib) : base("呼叫练习", 508, HasUsableEntries(lib) ? 488 : 424)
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

            var guide = UI.V(
                UI.Wrap(how, 12.5, UI.Text),
                UI.Margin(UI.Wrap("仅显示匹配结果，不会执行操作。", 11.5, UI.Muted), 0, 2));

            var diagRow = UI.H(diagDot, UI.Margin(diagText, 7));
            SetDiagnostic(ListeningState.Ready, 0);

            if (pool.Count > 0)
            {
                hintToggleBtn = UI.Btn(UI.H(UI.Glyph("eye", 12, UI.Sub, 1.55), UI.Margin(UI.T("显示提示", 11.5, UI.Sub), 4)), ToggleHint, "normal");
                hintToggleBtn.Height = 25;
                hintToggleBtn.Padding = new Thickness(8, 0, 8, 0);
                var nextBtn = UI.Btn(UI.T("换一个", 11.5, UI.Sub), delegate { advanceTimer.Stop(); PickNextTarget(); }, "normal");
                nextBtn.Height = 25;
                nextBtn.Padding = new Thickness(8, 0, 8, 0);
                var leftTarget = UI.Row(new double[] { 0, 0, 0, -1 },
                    UI.Glyph("target", 13.5, UI.Sub, 1.6),
                    UI.Margin(UI.T("目标：", 12, UI.Muted), 6, 0, 4),
                    targetIconHost,
                    UI.Margin(targetNameText, 6, 0, 8));
                var targetTop = UI.Row(new double[] { -1, 0, 0 }, leftTarget, UI.Margin(hintToggleBtn, 0, 0, 6), nextBtn);
                targetBar = UI.BoxBrush(UI.Margin(UI.V(targetTop, targetHintHost), 12, 9, 10, 9), UI.B("#0AFFFFFF"), 8, UI.B("#16FFFFFF"));
                PickNextTarget();
            }

            tray.Height = 122;
            tray.Child = IdlePrompt();

            info.TextTrimming = TextTrimming.CharacterEllipsis;
            info.HorizontalAlignment = HorizontalAlignment.Left;
            var statusRow = UI.Row(new double[] { 14, -1 }, infoDot, info);
            statusRow.HorizontalAlignment = HorizontalAlignment.Stretch;

            Add(UI.Margin(guide, 0, 0, 0, 10), UI.Margin(diagRow, 0, 0, 0, 12));
            if (targetBar != null) Add(UI.Margin(targetBar, 0, 0, 0, 10));
            Add(tray, UI.Margin(statusRow, 0, 11, 0, 2));

            streakBadge = UI.BoxBrush(UI.Margin(streakText, 8, 2, 8, 2), UI.Alpha(UI.Mint, 28), 6, UI.Alpha(UI.Mint, 78));
            streakBadge.HorizontalAlignment = HorizontalAlignment.Left;
            streakBadge.Visibility = Visibility.Collapsed;
            var leftFooter = UI.H(scoreText, UI.Margin(streakBadge, 10, 0, 0, 0));
            leftFooter.HorizontalAlignment = HorizontalAlignment.Left;
            Footer("结束练习", Accept, leftFooter, false, false, false);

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
                UI.Glyph(showHint ? "eye-off" : "eye", 12, showHint ? UI.Text : UI.Sub, 1.55),
                UI.Margin(UI.T(showHint ? "隐藏提示" : "显示提示", 11.5, showHint ? UI.Text : UI.Sub), 4));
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
            targetBar.BorderBrush = UI.B("#16FFFFFF");
            targetBar.Background = UI.B("#0AFFFFFF");
            RenderTargetHint();
            UI.Pop(targetIconHost, 0.86, 120);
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
            targetHintHost.Content = UI.Margin(UI.H(UI.T("指令提示", 11, UI.Muted), UI.Margin(seq, 8, 0, 0, 0)), 19, 7, 0, 0);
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
                UI.Margin(KeyTile("S", 'S'), 7),
                UI.Margin(KeyTile("D", 'D'), 7)));
            var dpad = UI.Center(UI.V(top, UI.Margin(bottom, 0, 6)));
            dpad.VerticalAlignment = VerticalAlignment.Center;
            return dpad;
        }

        private static Border KeyTile(string letter, char dir)
        {
            // Minimalist flat glass WASD key tile — no 3D plastic lip
            var content = UI.Row(new double[] { 0, 0 },
                UI.T(letter, 11.5, UI.Muted, false),
                UI.Margin(UI.SolidArrow(dir, 11.5, UI.Text), 6));
            return new Border {
                Child = UI.Center(content),
                Width = 50,
                Height = 32,
                Background = UI.B("#0DFFFFFF"),
                BorderBrush = UI.B("#1CFFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                SnapsToDevicePixels = true
            };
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
                    color = UI.GoldLight;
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
                    color = UI.GoldLight;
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
                if (hitTarget)
                {
                    streak++;
                    if (targetBar != null)
                    {
                        targetBar.BorderBrush = UI.Alpha(UI.Mint, 92);
                        targetBar.Background = UI.Alpha(UI.Mint, 24);
                        advanceTimer.Stop();
                        advanceTimer.Start();
                    }
                }
                else
                {
                    streak = 0;
                }
            }
            else if (wrong || !active)
            {
                streak = 0;
            }
            if (streak >= 2)
            {
                streakText.Text = "连击 x" + streak;
                streakBadge.Visibility = Visibility.Visible;
                if (hitTarget) UI.Pop(streakBadge, 0.84, 130);
            }
            else
            {
                streakBadge.Visibility = Visibility.Collapsed;
            }
            info.Text = result != null ? (hitTarget ? "命中目标 · " : "匹配成功 · ") + result.Name
                : !active ? "已取消或指令不完整"
                : group == null ? (wrong ? "前缀不匹配，请重试" : "选择分类")
                : group.Name + (wrong ? " · 请重新输入后续方向" : " · 输入后续方向");
            string color = result != null ? UI.Mint : wrong ? UI.Red : active ? UI.Text : UI.Sub;
            info.Foreground = UI.B(color);
            infoDot.Background = UI.B(result != null ? UI.Mint : wrong ? UI.Red : active ? UI.GoldLight : UI.Muted);

            tray.BorderBrush = result != null ? UI.Alpha(UI.Mint, 100) : wrong ? UI.Alpha(UI.Red, 100) : UI.B(active ? "#32FFFFFF" : "#18FFFFFF");
            tray.Background = result != null ? UI.Alpha(UI.Mint, 26) : wrong ? UI.Alpha(UI.Red, 22) : UI.B("#3A000000");

            if (result != null)
            {
                var icon = UI.EntryIcon(result, 28);
                var nameText = UI.T(result.Name, 13.5, UI.Text, true);
                nameText.ToolTip = result.Name;
                var badge = UI.BoxBrush(
                    UI.Margin(UI.H(UI.Glyph("check", 11, UI.Mint, 2.2), UI.Margin(UI.T(hitTarget ? "命中目标" : "已确认", 10.5, UI.Mint, true), 4)), 7, 2, 8, 2),
                    UI.Alpha(UI.Mint, 30), 6, UI.Alpha(UI.Mint, 88));

                var topRow = UI.Row(new double[] { 28, -1, 0 },
                    icon,
                    UI.Margin(nameText, 9, 0, 10),
                    badge);
                topRow.HorizontalAlignment = HorizontalAlignment.Center;
                topRow.MaxWidth = 400;

                var caps = UI.Center(UI.Sequence(result.Code, result.Code.Length, 25, true, true, -1, true));
                var stage = UI.Margin(UI.V(topRow, UI.Margin(caps, 0, 12)), 16, 0, 16);
                stage.VerticalAlignment = VerticalAlignment.Center;
                tray.Child = stage;
                UI.Pop(tray, 1.02, 130);
            }
            else if (code.Length > 0)
            {
                int popIdx = !wrong && code.Length > prevCode.Length ? code.Length - 1 : -1;
                tray.Child = UI.Center(UI.Sequence(code, code.Length, 28, true, false, popIdx));
                if (wrong) UI.Shake(tray, 4.5, 125);
            }
            else
            {
                tray.Child = IdlePrompt();
                if (wrong) UI.Shake(tray, 4.5, 125);
            }
            prevCode = active ? code : "";
        }
    }
}
