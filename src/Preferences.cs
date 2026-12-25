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
using Microsoft.Win32;

namespace HD2Call
{
    internal sealed class SettingsSheet : Sheet
    {
        private readonly Preferences prefs;
        private readonly Library library;
        private readonly KeyCapture trigger;
        private readonly ComboBox mode, animation, monitorCombo;
        private readonly CheckBox pauseFullScreen = new CheckBox { Content = "全屏应用时自动暂停呼叫" };
        private readonly CheckBox toggleExisting = new CheckBox { Content = "前台重复呼叫时最小化窗口" };
        private readonly CheckBox startup = new CheckBox { Content = "登录 Windows 后在后台启动" };
        private readonly TextBlock help = UI.Wrap("", 11.5, UI.Palette.InkMuted);
        private readonly TextBlock configNotice = UI.T("", 11.5, UI.Palette.InkMint);
        private readonly StackPanel presetRow = UI.H();
        private readonly List<ChipItem> chips = new List<ChipItem>();
        private readonly List<PosChip> posChips = new List<PosChip>();
        private readonly List<SegmentItem> tabButtons = new List<SegmentItem>();
        private readonly List<SegmentItem> dirButtons = new List<SegmentItem>();
        private readonly List<GlassCard> glassCards = new List<GlassCard>();
        private readonly FrameworkElement[] tabPanels = new FrameworkElement[3];
        private readonly Border screenHudIndicator;
        private readonly TextBox procInput = new TextBox();
        private readonly StackPanel procListPanel = UI.V();
        private readonly List<string> pauseProcesses = new List<string>();
        private string selectedPos;
        private string selectedDirMode;
        private string selectedGlass;
        private int activeTab;
        private readonly string[] modes = { "hold", "tap", "double" }, animations = { "fade", "slide", "none" };

        internal Library ImportedLibrary { get; private set; }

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

        private sealed class SegmentItem
        {
            internal string Key;
            internal int Index;
            internal Button Btn;
            internal Border Pill;
            internal TextBlock Label;
        }

        private sealed class GlassCard
        {
            internal string Preset;
            internal Button Btn;
            internal Border Frame;
            internal TextBlock Label;
            internal FrameworkElement Check;
        }

        internal SettingsSheet(Preferences options) : this(options, null) { }

        internal SettingsSheet(Preferences options, Library ownerLibrary) : base("设置", 536, 648)
        {
            GlassPalette p = UI.Palette;
            prefs = options;
            library = ownerLibrary;
            selectedPos = Rules.NormalizeOverlayPosition(prefs.OverlayPosition);
            selectedDirMode = Rules.NormalizeDirectionKeys(prefs.DirectionKeys);
            selectedGlass = Rules.NormalizeGlassPreset(prefs.GlassPreset);
            if (prefs.PauseProcesses != null)
            {
                foreach (string raw in prefs.PauseProcesses)
                {
                    string norm = Rules.NormalizeProcessName(raw);
                    if (norm.Length > 0 && !pauseProcesses.Contains(norm, StringComparer.OrdinalIgnoreCase))
                        pauseProcesses.Add(norm);
                }
            }

            screenHudIndicator = new Border {
                Width = 32, Height = 18, CornerRadius = new CornerRadius(3),
                Background = UI.B(p.HudIndicatorBg), BorderBrush = UI.B(p.HudIndicatorBorder), BorderThickness = new Thickness(1)
            };

            trigger = new KeyCapture(true, delegate { return selectedDirMode; });
            mode = Options(new[] { "长按", "点按", "双击" }, Math.Max(0, Array.IndexOf(modes, prefs.Mode)));
            animation = Options(new[] { "快速淡入淡出", "边缘滑入", "无动画" }, Math.Max(0, Array.IndexOf(animations, prefs.Animation)));
            monitorCombo = Options(Rules.OverlayMonitorNames, Math.Max(0, Array.IndexOf(Rules.OverlayMonitors, Rules.NormalizeOverlayMonitor(prefs.OverlayMonitor))));
            trigger.Trigger = prefs.Trigger;
            trigger.Mask = prefs.Modifiers;
            trigger.Value = Keys.Chord(prefs.Modifiers, prefs.Trigger);
            trigger.RenderValue();
            pauseFullScreen.IsChecked = prefs.PauseInFullScreen;
            toggleExisting.IsChecked = prefs.ToggleExistingWindow;
            startup.IsChecked = prefs.AutoStart;

            mode.SelectionChanged += delegate { UpdateHelp(true); };
            trigger.Recorded += delegate { RefreshChips(); };

            BuildPresets();
            FrameworkElement posPicker = BuildPositionPicker();
            FrameworkElement dirPicker = BuildDirectionPicker();
            FrameworkElement glassPicker = BuildGlassPicker();
            FrameworkElement tabBar = BuildTabBar();

            // Tab 0: 触发与输入
            tabPanels[0] = UI.V(
                SectionTitle("呼叫方式与快捷键", 4, 2),
                Pair(Label("呼叫方式", mode, 4, 5), Label("呼叫快捷键", trigger, 4, 5)),
                UI.Margin(UI.Row(new double[] { 0, -1 },
                    UI.Margin(UI.T("快捷选择", 11.5, p.InkMuted), 0, 0, 10),
                    presetRow), 0, 12, 0, 0),
                UI.Margin(UI.Divider(p.BorderSoft), 0, 16, 0, 12),
                SectionTitle("方向键位", 0, 6),
                dirPicker,
                UI.Margin(UI.Divider(p.BorderSoft), 0, 16, 0, 12),
                SectionTitle("窗口行为", 0, 4),
                UI.Margin(toggleExisting, 0, 2, 0, 2),
                UI.Margin(help, 0, 14, 0, 0)
            );

            // Tab 1: 浮窗与外观
            tabPanels[1] = UI.V(
                SectionTitle("呼叫浮窗", 4, 2),
                Pair(Label("呼叫浮窗动画", animation, 4, 5), Label("多显示器显示", monitorCombo, 4, 5)),
                Label("呼叫浮窗位置", posPicker, 12, 4),
                UI.Margin(UI.Divider(p.BorderSoft), 0, 16, 0, 12),
                SectionTitle("外观与系统", 0, 6),
                glassPicker,
                UI.Margin(startup, 0, 14, 0, 2),
                UI.Margin(UI.Wrap("关闭主窗口后，HD2Call 会继续驻留在系统托盘。", 11.5, p.InkMuted), 0, 4, 0, 0)
            );

            // Tab 2: 防误触与配置
            var procHint = UI.T("如 mstsc.exe", 12, p.InkMuted);
            procHint.IsHitTestVisible = false;
            procHint.Margin = new Thickness(11, 0, 0, 0);
            procInput.TextChanged += delegate { procHint.Visibility = procInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            procInput.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    AddProcessFromInput();
                }
            };
            AutomationProperties.SetName(procInput, "进程名称");
            var procField = new Grid();
            procField.Children.Add(procInput);
            procField.Children.Add(procHint);

            var addProcBtn = UI.Btn("添加", AddProcessFromInput, "normal");
            addProcBtn.MinWidth = 60;
            var pickRunningBtn = UI.Btn("选择运行中程序", delegate { }, "normal");
            pickRunningBtn.Click += delegate { OpenRunningProcessMenu(pickRunningBtn); };
            var procAddRow = UI.Row(new double[] { -1, 0, 0 }, procField, UI.Margin(addProcBtn, 8, 0, 0, 0), UI.Margin(pickRunningBtn, 8, 0, 0, 0));

            var procScroll = new ScrollViewer {
                Content = UI.Margin(procListPanel, 6, 6, 6, 6),
                Height = 136,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var procFrame = UI.BoxBrush(procScroll, UI.B(p.SurfaceInput), 8, UI.B(p.BorderHairline));
            RefreshProcessList();

            var exportBtn = UI.ButtonIcon("down", "导出配置", ExportConfig, false);
            var importBtn = UI.ButtonIcon("up", "导入配置", ImportConfig, false);
            var configRow = UI.Row(new double[] { 0, 0, -1 }, exportBtn, UI.Margin(importBtn, 10, 0, 0, 0), UI.Margin(configNotice, 12, 0, 0, 0));

            tabPanels[2] = UI.V(
                SectionTitle("自动暂停", 4, 4),
                UI.Margin(pauseFullScreen, 0, 0, 0, 10),
                UI.Margin(UI.T("特定应用在前台时自动暂停", 12, p.InkSub, false), 0, 0, 0, 6),
                procAddRow,
                UI.Margin(procFrame, 0, 8, 0, 0),
                UI.Margin(UI.Divider(p.BorderSoft), 0, 16, 0, 12),
                SectionTitle("配置迁移与备份", 0, 4),
                UI.Margin(UI.Wrap("导出为 JSON 备份文件，或导入已有配置（自动保留 .bak 备份）。", 11.5, p.InkMuted), 0, 0, 0, 10),
                configRow
            );

            var tabHost = new Grid { MinHeight = 382 };
            for (int i = 0; i < 3; i++) tabHost.Children.Add(tabPanels[i]);

            Version ver = Assembly.GetExecutingAssembly().GetName().Version;
            string verText = ver != null ? ("v" + ver.Major + "." + ver.Minor + "." + ver.Build) : "v1.4.0";
            var version = UI.Margin(UI.Row(new double[] { -1, 0 },
                UI.T("HD2Call", 11.5, p.InkMuted),
                UI.T(verText, 11.5, p.InkDim)), 0, 8, 0, 0);

            Add(
                UI.Margin(tabBar, 0, 0, 0, 14),
                tabHost,
                UI.Margin(UI.Divider(p.BorderSoft), 0, 10, 0, 0),
                version
            );

            SelectTab(0);
            UpdateHelp(false);

            var reset = UI.Btn(UI.H(UI.Glyph("reset", 12.5, p.InkSub, 1.55), UI.Margin(UI.T("恢复默认", 12, p.InkSub), 6)), delegate {
                selectedDirMode = "wasd";
                RefreshDirectionPicker();
                ApplyTrigger(165, 0);
                mode.SelectedIndex = 0;
                animation.SelectedIndex = 0;
                monitorCombo.SelectedIndex = 0;
                selectedPos = "top-left";
                RefreshPositionPicker(true);
                selectedGlass = "smoke";
                RefreshGlassPicker(true);
                toggleExisting.IsChecked = true;
                pauseFullScreen.IsChecked = true;
                UpdateHelp(true);
            }, "bare");
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            Footer("保存设置", Save, reset);
        }

        private FrameworkElement BuildTabBar()
        {
            GlassPalette p = UI.Palette;
            string[] names = { "触发与输入", "浮窗与外观", "防误触与配置" };
            var grid = new Grid();
            tabButtons.Clear();
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var lbl = UI.Center(UI.T(names[i], 12.5, p.InkSub, false));
                var pill = new Border {
                    Child = lbl,
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent,
                    SnapsToDevicePixels = true
                };
                var btn = UI.Btn(pill, delegate { SelectTab(idx); }, "bare");
                btn.Height = 28;
                btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                btn.VerticalContentAlignment = VerticalAlignment.Stretch;
                btn.Margin = new Thickness(i == 0 ? 0 : 2, 0, i == names.Length - 1 ? 0 : 2, 0);
                AutomationProperties.SetName(btn, names[i]);
                Grid.SetColumn(btn, i);
                grid.Children.Add(btn);
                tabButtons.Add(new SegmentItem { Index = i, Btn = btn, Pill = pill, Label = lbl });
            }
            return UI.BoxBrush(UI.Margin(grid, 3, 3, 3, 3), UI.B(p.SurfaceTabTrack), 8, UI.B(p.BorderHairline));
        }

        internal void SelectTab(int index)
        {
            GlassPalette p = UI.Palette;
            activeTab = Math.Max(0, Math.Min(2, index));
            for (int i = 0; i < tabPanels.Length; i++)
                tabPanels[i].Visibility = i == activeTab ? Visibility.Visible : Visibility.Collapsed;
            foreach (var seg in tabButtons)
            {
                bool active = seg.Index == activeTab;
                seg.Pill.Background = active ? UI.B(p.SurfaceTabActive) : Brushes.Transparent;
                seg.Pill.BorderBrush = active ? UI.B(p.BorderTabActive) : Brushes.Transparent;
                seg.Label.Foreground = UI.B(active ? p.InkText : p.InkSub);
                seg.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
            ScrollBodyToTop();
        }

        private FrameworkElement BuildDirectionPicker()
        {
            GlassPalette p = UI.Palette;
            var grid = new Grid();
            dirButtons.Clear();
            for (int i = 0; i < Rules.DirectionKeyModes.Length; i++)
            {
                string key = Rules.DirectionKeyModes[i];
                string label = Rules.DirectionKeyModeNames[i];
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var lbl = UI.Center(UI.T(label, 12, p.InkSub, false));
                var pill = new Border {
                    Child = lbl,
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent,
                    SnapsToDevicePixels = true
                };
                var btn = UI.Btn(pill, delegate {
                    selectedDirMode = key;
                    RefreshDirectionPicker();
                    UpdateHelp(true);
                }, "bare");
                btn.Height = 29;
                btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                btn.VerticalContentAlignment = VerticalAlignment.Stretch;
                btn.Margin = new Thickness(i == 0 ? 0 : 2, 0, i == Rules.DirectionKeyModes.Length - 1 ? 0 : 2, 0);
                AutomationProperties.SetName(btn, "方向键位 " + label);
                Grid.SetColumn(btn, i);
                grid.Children.Add(btn);
                dirButtons.Add(new SegmentItem { Key = key, Index = i, Btn = btn, Pill = pill, Label = lbl });
            }
            RefreshDirectionPicker();
            return UI.BoxBrush(UI.Margin(grid, 3, 3, 3, 3), UI.B(p.SurfaceTabTrack), 8, UI.B(p.BorderHairline));
        }

        private void RefreshDirectionPicker()
        {
            GlassPalette p = UI.Palette;
            foreach (var seg in dirButtons)
            {
                bool active = seg.Key == selectedDirMode;
                seg.Pill.Background = active ? UI.B(p.SurfaceTabActive) : Brushes.Transparent;
                seg.Pill.BorderBrush = active ? UI.B(p.BorderTabActive) : Brushes.Transparent;
                seg.Label.Foreground = UI.B(active ? p.InkText : p.InkSub);
                seg.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private FrameworkElement BuildGlassPicker()
        {
            var grid = new Grid();
            glassCards.Clear();
            string[] hints = { "深邃沉稳", "轻盈通透", "明亮浅霜" };
            for (int i = 0; i < Rules.GlassPresets.Length; i++)
            {
                string preset = Rules.GlassPresets[i];
                string label = Rules.GlassPresetNames[i];
                GlassPalette previewPal = UI.PaletteFor(preset);
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                // Mini frosted-glass swatch preview over subtle ambient tint so the 3 glass densities read at a glance
                string swatchTop = preset == "frost" ? "#D8E5F7" : preset == "clear" ? "#344A68" : "#1D222B";
                string swatchBot = preset == "frost" ? "#E8DFEE" : preset == "clear" ? "#5A3F58" : "#111318";
                string miniGlassBg = preset == "frost" ? "#BAFFFFFF" : preset == "clear" ? "#2EFFFFFF" : "#16FFFFFF";
                string miniGlassEdge = preset == "frost" ? "#24000000" : preset == "clear" ? "#46FFFFFF" : "#22FFFFFF";
                var bar1 = new Border { Width = 34, Height = 4, CornerRadius = new CornerRadius(2), Background = UI.Alpha(previewPal.InkText, 210), HorizontalAlignment = HorizontalAlignment.Left };
                var bar2 = new Border { Width = 54, Height = 3, CornerRadius = new CornerRadius(1.5), Background = UI.Alpha(previewPal.InkMuted, 190), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0) };
                var miniKey1 = new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(2.5), Background = UI.B(previewPal.KeyIdleBg), BorderBrush = UI.B(previewPal.KeyIdleBorder), BorderThickness = new Thickness(0.8) };
                var miniKey2 = new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(2.5), Background = UI.B(previewPal.KeyTypedBg), Margin = new Thickness(3, 0, 0, 0) };
                var miniCard = UI.BoxBrush(UI.Margin(UI.V(bar1, bar2, UI.Margin(UI.H(miniKey1, miniKey2), 0, 7, 0, 0)), 8, 7, 8, 7),
                    UI.B(miniGlassBg), 5, UI.B(miniGlassEdge));
                var swatchCanvas = new Grid();
                swatchCanvas.Children.Add(miniCard);
                var swatch = new Border {
                    Child = UI.Margin(swatchCanvas, 7, 6, 7, 6),
                    Height = 52,
                    CornerRadius = new CornerRadius(6),
                    Background = UI.Grad(swatchTop, swatchBot, 135),
                    BorderBrush = UI.B(previewPal.BorderOverlay),
                    BorderThickness = new Thickness(1),
                    SnapsToDevicePixels = true
                };

                var check = UI.Glyph("check", 12, UI.Palette.InkText, 2.1);
                var nameLabel = UI.T(label, 12.5, UI.Palette.InkText, false);
                var subLabel = UI.T(hints[i], 10.5, UI.Palette.InkMuted, false);
                var labelRow = UI.Row(new double[] { -1, 0 }, UI.H(nameLabel, UI.Margin(subLabel, 6, 1, 0, 0)), check);

                var frame = new Border {
                    Child = UI.Margin(UI.V(swatch, UI.Margin(labelRow, 2, 7, 2, 0)), 7, 7, 7, 7),
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(1.2),
                    Background = UI.B(UI.Palette.SurfaceSubtle),
                    BorderBrush = UI.B(UI.Palette.BorderHairline),
                    SnapsToDevicePixels = true
                };
                var btn = UI.Btn(frame, delegate { selectedGlass = preset; RefreshGlassPicker(true); }, "bare");
                btn.Height = Double.NaN;
                btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                btn.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == Rules.GlassPresets.Length - 1 ? 0 : 4, 0);
                AutomationProperties.SetName(btn, "毛玻璃质感 " + label);
                Grid.SetColumn(btn, i);
                grid.Children.Add(btn);
                glassCards.Add(new GlassCard { Preset = preset, Btn = btn, Frame = frame, Label = nameLabel, Check = check });
            }
            RefreshGlassPicker(false);
            return Label("毛玻璃质感", grid, 0, 2);
        }

        private void RefreshGlassPicker(bool animate)
        {
            GlassPalette p = UI.Palette;
            foreach (var card in glassCards)
            {
                bool active = card.Preset == selectedGlass;
                card.Frame.Background = UI.B(active ? p.SurfaceCardHover : p.SurfaceSubtle);
                card.Frame.BorderBrush = UI.B(active ? p.BorderFocus : p.BorderHairline);
                card.Label.Foreground = UI.B(active ? p.InkText : p.InkSub);
                card.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                card.Check.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                if (active && animate) UI.Pop(card.Frame, 0.96, 115);
            }
        }

        private FrameworkElement BuildPositionPicker()
        {
            GlassPalette p = UI.Palette;
            var screenCanvas = new Grid { Margin = new Thickness(7) };
            screenCanvas.Children.Add(screenHudIndicator);
            var screenBox = UI.BoxBrush(screenCanvas, UI.B(p.ScreenBoxBg), 6, UI.B(p.BorderOverlay));
            screenBox.Width = 142;
            screenBox.Height = 72;
            var stand = new Border { Width = 40, Height = 2.5, CornerRadius = new CornerRadius(1.25), Background = UI.B(p.ScreenStandBg), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            var monitor = UI.V(screenBox, stand);

            var topRow = UI.H();
            var botRow = UI.H();
            posChips.Clear();
            for (int i = 0; i < Rules.OverlayPositions.Length; i++)
            {
                string pos = Rules.OverlayPositions[i];
                string label = Rules.OverlayPositionNames[i];
                var lbl = UI.T(label, 11.5, p.InkSub, false);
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
            GlassPalette p = UI.Palette;
            foreach (var chip in posChips)
            {
                bool active = chip.Pos == selectedPos;
                chip.Btn.Background = UI.B(active ? p.SurfaceChipActive : p.SurfaceSubtle);
                chip.Btn.BorderBrush = UI.B(active ? p.BorderChipActive : p.BorderHairline);
                chip.Label.Foreground = UI.B(active ? p.InkText : p.InkSub);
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
            GlassPalette p = UI.Palette;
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
                var lbl = UI.T(def.Name, 11.5, p.InkSub, false);
                var btn = UI.Btn(lbl, null, "normal");
                btn.Height = 25;
                btn.Padding = new Thickness(9, 0, 9, 0);
                btn.Margin = new Thickness(0, 0, i == items.Length - 1 ? 0 : 6, 0);
                btn.Click += delegate { ApplyTrigger(def.Key, def.Mask); };
                AutomationProperties.SetName(btn, def.Name);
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
            GlassPalette p = UI.Palette;
            foreach (var chip in chips)
            {
                bool active = trigger.Trigger == chip.Key && trigger.Mask == chip.Mask;
                chip.Btn.Background = UI.B(active ? p.SurfaceChipActive : p.SurfaceSubtle);
                chip.Btn.BorderBrush = UI.B(active ? p.BorderChipActive : p.BorderHairline);
                chip.Label.Foreground = UI.B(active ? p.InkText : p.InkSub);
                chip.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private void AddProcessFromInput()
        {
            string norm = Rules.NormalizeProcessName(procInput.Text);
            if (norm.Length == 0) { Warn("请输入有效的进程名（如 mstsc.exe）。"); return; }
            if (!pauseProcesses.Contains(norm, StringComparer.OrdinalIgnoreCase))
            {
                pauseProcesses.Add(norm);
                pauseProcesses.Sort(StringComparer.OrdinalIgnoreCase);
                RefreshProcessList();
            }
            procInput.Clear();
            message.Text = "";
        }

        private void OpenRunningProcessMenu(Button anchor)
        {
            var running = Desktop.RunningProcessNames()
                .Where(n => !pauseProcesses.Contains(Rules.NormalizeProcessName(n), StringComparer.OrdinalIgnoreCase))
                .ToList();
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            if (running.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = "没有可添加的其他运行中程序", IsEnabled = false });
            }
            else
            {
                foreach (string name in running)
                {
                    string proc = name;
                    var mi = new MenuItem { Header = proc };
                    mi.Click += delegate {
                        string norm = Rules.NormalizeProcessName(proc);
                        if (norm.Length > 0 && !pauseProcesses.Contains(norm, StringComparer.OrdinalIgnoreCase))
                        {
                            pauseProcesses.Add(norm);
                            pauseProcesses.Sort(StringComparer.OrdinalIgnoreCase);
                            RefreshProcessList();
                        }
                    };
                    menu.Items.Add(mi);
                }
            }
            menu.IsOpen = true;
        }

        private void RefreshProcessList()
        {
            GlassPalette p = UI.Palette;
            procListPanel.Children.Clear();
            if (pauseProcesses.Count == 0)
            {
                procListPanel.Children.Add(UI.Margin(
                    UI.Center(UI.T("添加后，对应程序在前台时自动暂停呼叫", 11.5, p.InkMuted)), 0, 50, 0, 50));
                return;
            }
            for (int i = 0; i < pauseProcesses.Count; i++)
            {
                string proc = pauseProcesses[i];
                var removeBtn = UI.IconBtn("close", "移除 " + proc, delegate {
                    pauseProcesses.RemoveAll(x => String.Equals(x, proc, StringComparison.OrdinalIgnoreCase));
                    RefreshProcessList();
                }, 11, p.InkMuted);
                removeBtn.Width = 22;
                removeBtn.Height = 22;
                var row = UI.Row(new double[] { -1, 0 },
                    UI.Mono(proc, 12, p.InkText, false),
                    removeBtn);
                var box = UI.BoxBrush(UI.Margin(row, 10, 4, 6, 4), UI.B(p.SurfaceCard), 6, UI.B(p.BorderSoft));
                if (i > 0) box.Margin = new Thickness(0, 4, 0, 0);
                procListPanel.Children.Add(box);
            }
        }

        private void ExportConfig()
        {
            Library source = library;
            if (source == null) { Warn("当前无可导出的配置。"); return; }
            var dialog = new SaveFileDialog {
                Filter = "JSON 配置文件|*.json",
                FileName = "HD2Call-config.json",
                DefaultExt = ".json"
            };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                Store.Export(source, dialog.FileName);
                configNotice.Foreground = UI.B(UI.Palette.InkMint);
                configNotice.Text = "已导出：" + Path.GetFileName(dialog.FileName);
                message.Text = "";
            }
            catch (Exception ex) { Warn("导出失败：" + ex.Message); }
        }

        private void ImportConfig()
        {
            var dialog = new OpenFileDialog {
                Filter = "JSON 配置文件|*.json",
                DereferenceLinks = false
            };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                Library imported = Store.Import(dialog.FileName);
                var confirmImport = new ConfirmSheet("导入配置",
                    "将使用「" + Path.GetFileName(dialog.FileName) + "」替换当前配置（" +
                    imported.Groups.Count + " 个分类、" + imported.Entries.Count + " 项战备）。原配置会自动备份为 .bak。",
                    "确认导入", 232) { Owner = this };
                if (confirmImport.ShowDialog() != true) return;
                ImportedLibrary = imported;
                Accept();
            }
            catch (Exception ex) { Warn("导入失败：" + ex.Message); }
        }

        private void UpdateHelp(bool animate)
        {
            string dirLabel = selectedDirMode == "arrows" ? "方向键" : selectedDirMode == "both" ? "WASD 或方向键" : "WASD";
            help.Text = (mode.SelectedIndex == 0 ? "按住呼叫键" : mode.SelectedIndex == 1 ? "点按呼叫键" : "500 毫秒内连按两次呼叫键") +
                "，用 " + dirLabel + " 输入分类前缀，展开后输入剩余方向。" +
                (mode.SelectedIndex == 0 ? "松开呼叫键执行。" : "匹配后立即执行。") + "按其他任意键取消。";
            if (animate) UI.SlideIn(help, 0, 3, 120, 0.55);
        }

        private void Save()
        {
            if (!Keys.ValidTrigger(trigger.Trigger, selectedDirMode))
            {
                Warn(selectedDirMode == "arrows" ? "呼叫键不能与方向键冲突。"
                    : selectedDirMode == "both" ? "呼叫键不能与 WASD 或方向键冲突。"
                    : "这个按键无法作为呼叫键。");
                return;
            }
            prefs.Mode = modes[mode.SelectedIndex];
            prefs.Animation = animations[animation.SelectedIndex];
            prefs.OverlayPosition = selectedPos;
            prefs.OverlayMonitor = Rules.OverlayMonitors[Math.Max(0, monitorCombo.SelectedIndex)];
            prefs.DirectionKeys = selectedDirMode;
            prefs.GlassPreset = selectedGlass;
            prefs.ToggleExistingWindow = toggleExisting.IsChecked == true;
            prefs.PauseInFullScreen = pauseFullScreen.IsChecked == true;
            prefs.PauseProcesses = new List<string>(pauseProcesses);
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
            private bool isChecked;
            private ImageSource icon;
            internal int IconTriedGen;
            public FoundApp App { get; set; }
            public string Name { get { return App.Name; } }
            public string Path { get { return App.Path; } }
            public bool Packaged { get; set; }
            public bool AlreadyAdded { get; set; }
            public string SourceLabel { get { return Packaged ? "Windows 应用" : "开始菜单"; } }
            public string CheckA11y { get { return "选择 " + Name; } }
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
            public bool IsChecked
            {
                get { return isChecked; }
                set
                {
                    if (isChecked == value) return;
                    isChecked = value;
                    Notify("IsChecked");
                    Notify("BatchBoxBg");
                    Notify("BatchBoxBorder");
                    Notify("BatchTickVisibility");
                }
            }
            public Brush RowBg { get { return isSelected ? UI.B(UI.Palette.SurfaceNavActive) : Brushes.Transparent; } }
            public Brush BatchBoxBg { get { return isChecked ? UI.B(UI.Palette.PrimaryBg) : UI.B(UI.Palette.SurfaceSubtle); } }
            public Brush BatchBoxBorder { get { return isChecked ? UI.B(UI.Palette.PrimaryBg) : UI.B(UI.Palette.BorderHover); } }
            public Brush BatchTickFg { get { return UI.B(UI.Palette.PrimaryFg); } }
            public Visibility BatchTickVisibility { get { return isChecked ? Visibility.Visible : Visibility.Collapsed; } }
            public Brush NameFg { get { return UI.B(UI.Palette.InkText); } }
            public Brush SourceFg { get { return UI.B(UI.Palette.InkMuted); } }
            public Brush MintFg { get { return UI.B(UI.Palette.InkMint); } }
            public Brush GlyphFg { get { return UI.B(UI.Palette.InkMuted); } }
            public Brush ChevronFg { get { return UI.B(UI.Palette.InkDim); } }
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

        private readonly Library lib;
        private readonly TextBox search = new TextBox();
        private readonly ListBox listBox = new ListBox();
        private readonly TextBlock status = UI.T("正在读取开始菜单和已安装应用…", 11.5, UI.Palette.InkMuted);
        private readonly Border loadingTrack;
        private readonly Border loadingRunner;
        private readonly DispatcherTimer debounce;
        private readonly HashSet<string> existingTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<ScanItem> checkedItems = new HashSet<ScanItem>();
        private readonly List<FilterChip> filterChips = new List<FilterChip>();
        private readonly Button refreshBtn;
        private readonly Button hideAddedBtn;
        private readonly TextBlock hideAddedLabel;
        private readonly FrameworkElement hideAddedIcon;
        private readonly Border batchBar;
        private readonly TextBlock batchCountText = UI.T("", 12, UI.Palette.InkText, true);
        private readonly ComboBox batchGroupCombo;
        private readonly Button batchAddBtn;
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
        internal List<FoundApp> BatchSelection;
        internal string BatchGroupId;

        internal ScanSheet() : this(null) { }

        internal ScanSheet(Library lib) : base("扫描应用", 556, 608)
        {
            GlassPalette p = UI.Palette;
            this.lib = lib;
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

            refreshBtn = UI.IconBtn("reset", "刷新", delegate { StartScan(true); }, 14, p.InkMuted);
            refreshBtn.Width = 34;
            refreshBtn.Height = 34;
            var searchRow = UI.Row(new double[] { -1, 0 }, UI.Search(search, "搜索应用名称"), UI.Margin(refreshBtn, 8, 0, 0, 0));

            var chipPanel = UI.H();
            string[] fKeys = { "all", "menu", "uwp" };
            string[] fNames = { "全部", "开始菜单", "Windows 应用" };
            for (int i = 0; i < fKeys.Length; i++)
            {
                string fk = fKeys[i];
                var lbl = UI.T(fNames[i], 11.5, p.InkSub, false);
                var btn = UI.Btn(lbl, delegate { sourceFilter = fk; RefreshFilterChips(); Refresh(); }, "normal");
                btn.Height = 25;
                btn.Padding = new Thickness(9, 0, 9, 0);
                btn.Margin = new Thickness(0, 0, i == fKeys.Length - 1 ? 0 : 6, 0);
                filterChips.Add(new FilterChip { Key = fk, BaseName = fNames[i], Btn = btn, Label = lbl });
                chipPanel.Children.Add(btn);
            }
            hideAddedIcon = UI.Glyph("eye-off", 11.5, p.InkSub, 1.6);
            hideAddedLabel = UI.T("隐藏已添加", 11.5, p.InkSub, false);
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
                Background = UI.Alpha(p.InkText, 165), HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(-110, 0)
            };
            loadingTrack = new Border {
                Height = 1.5, CornerRadius = new CornerRadius(1), Background = UI.B(p.BorderSoft),
                ClipToBounds = true, Child = loadingRunner, Margin = new Thickness(0, 6, 0, 0)
            };

            ConfigureListBox();
            var listFrame = UI.BoxBrush(listBox, UI.B(p.SurfaceInput), 8, UI.B(p.BorderHairline));
            listFrame.ClipToBounds = true;

            // Batch add bar (shown unobtrusively when >= 1 checkbox is ticked)
            batchGroupCombo = new ComboBox {
                Height = 28, MinWidth = 108, FontSize = 12,
                ItemsSource = lib != null ? lib.Groups.Select(g => g.Name).ToArray() : new string[0],
                SelectedIndex = (lib != null && lib.Groups.Count > 0) ? 0 : -1
            };
            var clearBatchBtn = UI.Btn(UI.T("清空", 11.5, p.InkSub), delegate {
                foreach (var it in checkedItems.ToList()) it.IsChecked = false;
                checkedItems.Clear();
                RefreshBatchBar();
            }, "bare");
            clearBatchBtn.Height = 26;
            clearBatchBtn.Padding = new Thickness(6, 0, 6, 0);
            batchAddBtn = UI.Btn("批量添加", AcceptBatch, "primary");
            batchAddBtn.Height = 28;
            batchAddBtn.Padding = new Thickness(12, 0, 12, 0);
            batchAddBtn.FontSize = 12;
            var batchInner = UI.Row(new double[] { 0, 0, -1, 0, 0, 0 },
                batchCountText,
                UI.Margin(clearBatchBtn, 8, 0, 0, 0),
                null,
                UI.Margin(UI.T("加入分类", 11.5, p.InkMuted), 0, 0, 6),
                batchGroupCombo,
                UI.Margin(batchAddBtn, 8, 0, 0, 0));
            batchBar = UI.BoxBrush(UI.Margin(batchInner, 10, 6, 8, 6), UI.B(p.SurfaceSubtle), 8, UI.B(p.BorderHairline));
            batchBar.Margin = new Thickness(0, 8, 0, 0);
            batchBar.Visibility = Visibility.Collapsed;

            Add(
                UI.Margin(searchRow, 0, 0, 0, 8),
                filterRow,
                UI.Margin(status, 2, 8, 0, 0),
                loadingTrack,
                UI.Margin(listFrame, 0, 6, 0, 0),
                batchBar
            );

            search.TextChanged += delegate {
                debounce.Stop();
                if (search.Text.Length == 0) Refresh();
                else debounce.Start();
            };
            Footer("下一步", delegate { if (Selection != null) { BatchSelection = null; Accept(); } });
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
                if (e.Key == Key.Enter && Selection != null) { e.Handled = true; BatchSelection = null; Accept(); }
            };
            Closed += delegate { closed = true; debounce.Stop(); };
            Loaded += delegate {
                search.Focus();
                StartScan(false);
            };
        }

        private void AcceptBatch()
        {
            if (checkedItems.Count == 0) return;
            if (lib == null || lib.Groups.Count == 0) { Warn("当前没有可用分类。"); return; }
            int gi = batchGroupCombo.SelectedIndex;
            if (gi < 0 || gi >= lib.Groups.Count) { Warn("请选择要加入的分类。"); return; }
            BatchSelection = checkedItems.Select(i => i.App).ToList();
            BatchGroupId = lib.Groups[gi].Id;
            Accept();
        }

        private void ToggleBatchItem(ScanItem item)
        {
            item.IsChecked = !item.IsChecked;
            if (item.IsChecked) checkedItems.Add(item);
            else checkedItems.Remove(item);
            RefreshBatchBar();
        }

        private void RefreshBatchBar()
        {
            int n = checkedItems.Count;
            bool show = n > 0 && lib != null && lib.Groups.Count > 0;
            batchBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            batchCountText.Text = "已选 " + n + " 项";
            batchAddBtn.Content = "批量添加 (" + n + ")";
            listBox.Height = show ? (Height - 332) : (Height - 282);
        }

        private static string NormalizeTargetKey(string target)
        {
            if (AppCatalog.Packaged(target)) return target.Trim();
            try { return Path.GetFullPath(target).TrimEnd('\\'); }
            catch (Exception) { return target.Trim().TrimEnd('\\'); }
        }

        private void RefreshFilterChips()
        {
            GlassPalette p = UI.Palette;
            foreach (var chip in filterChips)
            {
                bool active = chip.Key == sourceFilter;
                chip.Btn.Background = UI.B(active ? p.SurfaceChipActive : p.SurfaceSubtle);
                chip.Btn.BorderBrush = UI.B(active ? p.BorderChipActive : p.BorderHairline);
                chip.Label.Foreground = UI.B(active ? p.InkText : p.InkSub);
                chip.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private void RefreshHideAddedVisual()
        {
            GlassPalette p = UI.Palette;
            hideAddedBtn.Background = hideAdded ? UI.Alpha(p.InkMint, p.MintRowAlpha) : UI.B(p.SurfaceSubtle);
            hideAddedBtn.BorderBrush = hideAdded ? UI.Alpha(p.InkMint, p.MintBorderAlpha) : UI.B(p.BorderHairline);
            hideAddedLabel.Foreground = UI.B(hideAdded ? p.InkMint : p.InkSub);
            UI.SetGlyphColor(hideAddedIcon, hideAdded ? p.InkMint : p.InkSub);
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
                checkedItems.Clear();
                RefreshBatchBar();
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

            const string templateXaml =
                "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
                "<Grid Margin=\"0,1,6,1\" Height=\"38\">" +
                "<Grid.ColumnDefinitions><ColumnDefinition Width=\"28\"/><ColumnDefinition Width=\"*\"/></Grid.ColumnDefinitions>" +
                "<Button Grid.Column=\"0\" Tag=\"batch-check\" AutomationProperties.Name=\"{Binding CheckA11y}\" ToolTip=\"勾选用于批量添加\" " +
                "Background=\"Transparent\" BorderThickness=\"0\" Padding=\"0\" Width=\"26\" Height=\"26\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\">" +
                "<Border Width=\"16\" Height=\"16\" CornerRadius=\"4\" Background=\"{Binding BatchBoxBg}\" BorderBrush=\"{Binding BatchBoxBorder}\" BorderThickness=\"1\" SnapsToDevicePixels=\"True\">" +
                "<Viewbox Width=\"10\" Height=\"10\" Visibility=\"{Binding BatchTickVisibility}\">" +
                "<Path Data=\"M5,12.5 L10,17.5 19,6.5\" Stroke=\"{Binding BatchTickFg}\" StrokeThickness=\"2.6\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox></Border></Button>" +
                "<Button Grid.Column=\"1\" ToolTip=\"{Binding Path}\" Background=\"{Binding RowBg}\" BorderBrush=\"Transparent\" " +
                "BorderThickness=\"0\" Height=\"38\" Padding=\"8,0,9,0\" HorizontalContentAlignment=\"Stretch\" Tag=\"bare\">" +
                "<Grid><Grid.ColumnDefinitions>" +
                "<ColumnDefinition Width=\"26\"/><ColumnDefinition Width=\"*\"/>" +
                "<ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"20\"/>" +
                "</Grid.ColumnDefinitions>" +
                "<Border Grid.Column=\"0\" Width=\"24\" Height=\"24\" CornerRadius=\"6\" Background=\"Transparent\" VerticalAlignment=\"Center\">" +
                "<Grid>" +
                "<Image Source=\"{Binding Icon}\" Width=\"20\" Height=\"20\" Stretch=\"Uniform\" Visibility=\"{Binding IconVisibility}\"/>" +
                "<Viewbox Width=\"14\" Height=\"14\" Visibility=\"{Binding GlyphVisibility}\">" +
                "<Path Data=\"M3.5,4.5 H20.5 V19.5 H3.5 Z M3.5,9.5 H20.5\" Stroke=\"{Binding GlyphFg}\" StrokeThickness=\"1.55\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox></Grid></Border>" +
                "<TextBlock Grid.Column=\"1\" Text=\"{Binding Name}\" FontSize=\"13\" Foreground=\"{Binding NameFg}\" Margin=\"9,0,8,0\" TextTrimming=\"CharacterEllipsis\" VerticalAlignment=\"Center\"/>" +
                "<TextBlock Grid.Column=\"2\" Text=\"已添加\" FontSize=\"10.5\" Foreground=\"{Binding MintFg}\" Margin=\"0,0,10,0\" VerticalAlignment=\"Center\" Visibility=\"{Binding AddedVisibility}\"/>" +
                "<TextBlock Grid.Column=\"3\" Text=\"{Binding SourceLabel}\" FontSize=\"11\" Foreground=\"{Binding SourceFg}\" Margin=\"0,0,8,0\" VerticalAlignment=\"Center\"/>" +
                "<Grid Grid.Column=\"4\" Width=\"18\" Height=\"18\" VerticalAlignment=\"Center\">" +
                "<Viewbox Width=\"12\" Height=\"12\" Visibility=\"{Binding ChevronVisibility}\">" +
                "<Path Data=\"M9.5,6 L15.5,12 9.5,18\" Stroke=\"{Binding ChevronFg}\" StrokeThickness=\"1.6\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox>" +
                "<Viewbox Width=\"13\" Height=\"13\" Visibility=\"{Binding CheckVisibility}\">" +
                "<Path Data=\"M5,12.5 L10,17.5 19,6.5\" Stroke=\"{Binding MintFg}\" StrokeThickness=\"2.1\" StrokeLineJoin=\"Round\" StrokeStartLineCap=\"Round\" StrokeEndLineCap=\"Round\" Width=\"24\" Height=\"24\"/>" +
                "</Viewbox></Grid>" +
                "</Grid></Button></Grid></DataTemplate>";
            listBox.ItemTemplate = (DataTemplate)XamlReader.Parse(templateXaml);

            listBox.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) {
                var btn = e.OriginalSource as Button;
                if (btn == null) return;
                var item = btn.DataContext as ScanItem;
                if (item == null) return;
                if (Equals(btn.Tag, "batch-check"))
                {
                    e.Handled = true;
                    ToggleBatchItem(item);
                    return;
                }
                SelectItem(item, false);
            }));
            listBox.AddHandler(Control.MouseDoubleClickEvent, new MouseButtonEventHandler(delegate(object sender, MouseButtonEventArgs e) {
                DependencyObject d = e.OriginalSource as DependencyObject;
                while (d != null && !(d is Button)) d = VisualTreeHelper.GetParent(d);
                var btn = d as Button;
                if (btn == null || Equals(btn.Tag, "batch-check")) return;
                var item = btn.DataContext as ScanItem;
                if (item != null) { SelectItem(item, false); BatchSelection = null; Accept(); }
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
                : "找到 " + visibleItems.Count + " 个应用，单击下一步，或勾选左侧批量添加。";

            listBox.ItemsSource = visibleItems;
            if (visibleItems.Count > 0) listBox.ScrollIntoView(visibleItems[0]);
            UI.SlideIn(listBox, 0, 4, 125, 0.72);
            QueueVisibleIcons();
        }
    }

    internal sealed class PracticeSheet : Sheet
    {
        private readonly Preferences prefs;
        private readonly string directionMode;
        private readonly List<Entry> pool = new List<Entry>();
        private readonly Random rng = new Random();
        private readonly Border diagDot = UI.Dot(UI.Palette.InkMint, 5.5);
        private readonly TextBlock diagText = UI.T("", 11.5, UI.Palette.InkSub, false);
        private readonly TextBlock info = UI.T("等待呼叫", 12.5, UI.Palette.InkSub, false);
        private readonly Border infoDot = UI.Dot(UI.Palette.InkMuted, 5.5);
        private readonly Border tray = UI.BoxBrush(null, UI.B(UI.Palette.SurfaceInput), 8, UI.B(UI.Palette.BorderHairline));
        private readonly TextBlock scoreText = UI.T("已匹配 0 次", 11.5, UI.Palette.InkMuted, false);
        private readonly Border streakBadge;
        private readonly TextBlock streakText = UI.T("", 11, UI.Palette.InkMint, true);
        private readonly Border targetBar;
        private readonly ContentControl targetIconHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock targetNameText = UI.T("", 13, UI.Palette.InkText, true);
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

        internal PracticeSheet(Preferences p, Library lib) : base("呼叫练习", 508, HasUsableEntries(lib) ? 494 : 430)
        {
            GlassPalette pal = UI.Palette;
            prefs = p;
            directionMode = Rules.NormalizeDirectionKeys(p.DirectionKeys);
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
            string dirDesc = directionMode == "arrows" ? "方向键" : directionMode == "both" ? "WASD 或方向键" : "WASD";
            string how = Desktop.Mode(p) + " " + hotkey + "，用 " + dirDesc + " 选择分类，再输入展开列表中的方向。" +
                (p.Mode == "hold" ? "松开呼叫键完成。" : "") + "按其他键取消。";

            var guide = UI.V(
                UI.Wrap(how, 12.5, pal.InkText),
                UI.Margin(UI.Wrap("仅显示匹配结果，不会执行操作。", 11.5, pal.InkMuted), 0, 2));

            var diagRow = UI.H(diagDot, UI.Margin(diagText, 7));
            SetDiagnostic(ListeningState.Ready, 0);

            if (pool.Count > 0)
            {
                hintToggleBtn = UI.Btn(UI.H(UI.Glyph("eye", 12, pal.InkSub, 1.55), UI.Margin(UI.T("显示提示", 11.5, pal.InkSub), 4)), ToggleHint, "normal");
                hintToggleBtn.Height = 25;
                hintToggleBtn.Padding = new Thickness(8, 0, 8, 0);
                var nextBtn = UI.Btn(UI.T("换一个", 11.5, pal.InkSub), delegate { advanceTimer.Stop(); PickNextTarget(); }, "normal");
                nextBtn.Height = 25;
                nextBtn.Padding = new Thickness(8, 0, 8, 0);
                var leftTarget = UI.Row(new double[] { 0, 0, 0, -1 },
                    UI.Glyph("target", 13.5, pal.InkSub, 1.6),
                    UI.Margin(UI.T("目标：", 12, pal.InkMuted), 6, 0, 4),
                    targetIconHost,
                    UI.Margin(targetNameText, 6, 0, 8));
                var targetTop = UI.Row(new double[] { -1, 0, 0 }, leftTarget, UI.Margin(hintToggleBtn, 0, 0, 6), nextBtn);
                targetBar = UI.BoxBrush(UI.Margin(UI.V(targetTop, targetHintHost), 12, 9, 10, 9), UI.B(pal.SurfaceSubtle), 8, UI.B(pal.BorderHairline));
                PickNextTarget();
            }

            tray.Height = directionMode == "both" ? 132 : 122;
            tray.Child = IdlePrompt(directionMode);

            info.TextTrimming = TextTrimming.CharacterEllipsis;
            info.HorizontalAlignment = HorizontalAlignment.Left;
            var statusRow = UI.Row(new double[] { 14, -1 }, infoDot, info);
            statusRow.HorizontalAlignment = HorizontalAlignment.Stretch;

            Add(UI.Margin(guide, 0, 0, 0, 10), UI.Margin(diagRow, 0, 0, 0, 12));
            if (targetBar != null) Add(UI.Margin(targetBar, 0, 0, 0, 10));
            Add(tray, UI.Margin(statusRow, 0, 11, 0, 2));

            streakBadge = UI.BoxBrush(UI.Margin(streakText, 8, 2, 8, 2), UI.Alpha(pal.InkMint, pal.MintRowAlpha), 6, UI.Alpha(pal.InkMint, pal.MintBorderAlpha));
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
            GlassPalette pal = UI.Palette;
            showHint = !showHint;
            hintToggleBtn.Content = UI.H(
                UI.Glyph(showHint ? "eye-off" : "eye", 12, showHint ? pal.InkText : pal.InkSub, 1.55),
                UI.Margin(UI.T(showHint ? "隐藏提示" : "显示提示", 11.5, showHint ? pal.InkText : pal.InkSub), 4));
            RenderTargetHint();
        }

        private void PickNextTarget()
        {
            if (pool.Count == 0 || targetBar == null) return;
            GlassPalette pal = UI.Palette;
            Entry next = pool[rng.Next(pool.Count)];
            if (pool.Count > 1 && currentTarget != null)
            {
                for (int tries = 0; tries < 6 && next.Id == currentTarget.Id; tries++)
                    next = pool[rng.Next(pool.Count)];
            }
            currentTarget = next;
            targetIconHost.Content = UI.EntryIcon(currentTarget, 20);
            targetNameText.Text = currentTarget.Name;
            targetBar.BorderBrush = UI.B(pal.BorderHairline);
            targetBar.Background = UI.B(pal.SurfaceSubtle);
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
            targetHintHost.Content = UI.Margin(UI.H(UI.T("指令提示", 11, UI.Palette.InkMuted), UI.Margin(seq, 8, 0, 0, 0)), 19, 7, 0, 0);
            targetHintHost.Visibility = Visibility.Visible;
        }

        private static string TriggerLabel(Preferences p)
        {
            return p.Trigger == 17 && p.Modifiers == 0 ? "任意 Ctrl" : Desktop.Hotkey(p);
        }

        private static UIElement IdlePrompt(string mode)
        {
            bool arrowOnly = mode == "arrows";
            var top = UI.Center(KeyTile(arrowOnly ? null : "W", 'W'));
            var bottom = UI.Center(UI.H(
                KeyTile(arrowOnly ? null : "A", 'A'),
                UI.Margin(KeyTile(arrowOnly ? null : "S", 'S'), 7),
                UI.Margin(KeyTile(arrowOnly ? null : "D", 'D'), 7)));
            var pad = UI.V(top, UI.Margin(bottom, 0, 6));
            if (mode == "both")
                pad.Children.Add(UI.Margin(UI.Center(UI.T("同时支持 ↑ ← ↓ → 方向键", 10.5, UI.Palette.InkMuted)), 0, 9, 0, 0));
            var dpad = UI.Center(pad);
            dpad.VerticalAlignment = VerticalAlignment.Center;
            return dpad;
        }

        private static Border KeyTile(string letter, char dir)
        {
            GlassPalette pal = UI.Palette;
            FrameworkElement content;
            if (letter == null)
            {
                content = UI.SolidArrow(dir, 13, pal.InkText);
            }
            else
            {
                content = UI.Row(new double[] { 0, 0 },
                    UI.T(letter, 11.5, pal.InkMuted, false),
                    UI.Margin(UI.SolidArrow(dir, 11.5, pal.InkText), 6));
            }
            return new Border {
                Child = UI.Center(content),
                Width = letter == null ? 42 : 50,
                Height = 32,
                Background = UI.B(pal.SurfaceChip),
                BorderBrush = UI.B(pal.BorderHover),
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
            GlassPalette pal = UI.Palette;
            if (!windowActive)
            {
                diagDot.Background = UI.B(pal.InkAmber);
                diagText.Text = "练习窗口未激活 · 点击此窗口继续练习";
                diagText.Foreground = UI.B(pal.InkAmber);
                return;
            }
            ListeningState state = lastDiagState;
            long gapMs = lastDiagGap;
            string hotkey = TriggerLabel(prefs);
            string color = pal.InkMint;
            string text;
            switch (state)
            {
                case ListeningState.WaitingDouble:
                    color = pal.InkAccentDot;
                    text = "已收到第 1 次按键，请在 500 ms 内再按一次";
                    break;
                case ListeningState.PausedManual:
                    color = pal.InkAmber;
                    text = "监听已手动暂停，请先恢复呼叫";
                    break;
                case ListeningState.PausedFullScreen:
                    color = pal.InkAmber;
                    text = "当前被全屏策略暂停 · 可在设置中关闭自动暂停";
                    break;
                case ListeningState.PausedProcess:
                    color = pal.InkAmber;
                    text = "当前应用在自动暂停列表中 · 可在设置中管理";
                    break;
                case ListeningState.PausedModal:
                    color = pal.InkMuted;
                    text = "当前有其他弹窗打开，监听临时暂停";
                    break;
                case ListeningState.Practice:
                    color = pal.InkAccentDot;
                    text = gapMs > 0
                        ? "双击触发间隔：" + gapMs + " ms · 监听正常"
                        : "监听正常 · 正在接收 " + hotkey;
                    break;
                default:
                    color = pal.InkMint;
                    text = gapMs > 0
                        ? "监听正常 · 上次双击间隔 " + gapMs + " ms"
                        : "监听正常 · 请按 " + hotkey;
                    break;
            }
            diagDot.Background = UI.B(color);
            diagText.Text = text;
            diagText.Foreground = UI.B(state == ListeningState.PausedModal ? pal.InkMuted : state == ListeningState.Ready ? pal.InkSub : color);
        }

        internal void State(bool active, string code, bool wrong, Entry result, Category group)
        {
            GlassPalette pal = UI.Palette;
            bool hitTarget = result != null && currentTarget != null && result.Id == currentTarget.Id;
            if (result != null)
            {
                hits++;
                scoreText.Text = "已匹配 " + hits + " 次";
                scoreText.Foreground = UI.B(pal.InkMint);
                if (hitTarget)
                {
                    streak++;
                    if (targetBar != null)
                    {
                        targetBar.BorderBrush = UI.Alpha(pal.InkMint, pal.MintBorderAlpha);
                        targetBar.Background = UI.Alpha(pal.InkMint, pal.MintRowAlpha);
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
            string color = result != null ? pal.InkMint : wrong ? pal.InkRed : active ? pal.InkText : pal.InkSub;
            info.Foreground = UI.B(color);
            infoDot.Background = UI.B(result != null ? pal.InkMint : wrong ? pal.InkRed : active ? pal.InkAccentDot : pal.InkMuted);

            tray.BorderBrush = result != null ? UI.Alpha(pal.InkMint, pal.MintBorderAlpha) : wrong ? UI.Alpha(pal.InkRed, pal.RedBorderAlpha) : UI.B(active ? pal.BorderHover : pal.BorderHairline);
            tray.Background = result != null ? UI.Alpha(pal.InkMint, pal.MintRowAlpha) : wrong ? UI.Alpha(pal.InkRed, pal.RedRowAlpha) : UI.B(pal.SurfaceInput);

            if (result != null)
            {
                var icon = UI.EntryIcon(result, 28);
                var nameText = UI.T(result.Name, 13.5, pal.InkText, true);
                nameText.ToolTip = result.Name;
                var badge = UI.BoxBrush(
                    UI.Margin(UI.H(UI.Glyph("check", 11, pal.InkMint, 2.2), UI.Margin(UI.T(hitTarget ? "命中目标" : "已确认", 10.5, pal.InkMint, true), 4)), 7, 2, 8, 2),
                    UI.Alpha(pal.InkMint, pal.MintRowAlpha), 6, UI.Alpha(pal.InkMint, pal.MintBorderAlpha));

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
                tray.Child = IdlePrompt(directionMode);
                if (wrong) UI.Shake(tray, 4.5, 125);
            }
            prevCode = active ? code : "";
        }
    }
}
