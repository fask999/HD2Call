using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using IOPath = System.IO.Path;

namespace HD2Call
{
    internal class Sheet : Window
    {
        protected TextBlock message = UI.Wrap("", 12, UI.Palette.InkRed);
        protected Button confirm;
        private readonly StackPanel content = UI.V();
        private readonly Grid buttons = new Grid();
        private readonly Border rootFrame;
        private readonly ScrollViewer bodyScroll;
        internal Sheet(string title, double width, double height, string _unused = null)
        {
            GlassPalette p = UI.Palette;
            UI.WindowBase(this, title, width, height, false, ApplyBackdropState);
            ShowInTaskbar = false;

            var closeBtn = UI.IconBtn("close", "关闭", Close, 12.5, p.InkMuted);
            closeBtn.Tag = "close";
            closeBtn.Width = 30;
            closeBtn.Height = 28;

            var titleRow = UI.Margin(UI.Row(new double[] { -1, 0 }, UI.T(title, 15, p.InkText, true), closeBtn), 22, 0, 12);
            var headerGrid = new Grid { Background = Brushes.Transparent };
            headerGrid.Children.Add(titleRow);
            UI.Drag(headerGrid, this);

            var msgStyle = new Style(typeof(TextBlock));
            msgStyle.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, 0, 10)));
            var emptyTrigger = new Trigger { Property = TextBlock.TextProperty, Value = "" };
            emptyTrigger.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
            msgStyle.Triggers.Add(emptyTrigger);
            message.Style = msgStyle;

            var footerInner = UI.Rows(new double[] { 0, 0 }, message, buttons);
            var footerBar = UI.Margin(footerInner, 22, 13, 22, 15);

            bodyScroll = UI.Scroll(UI.Margin(content, 22, 14, 22, 14));
            var layout = UI.Rows(new double[] { 48, 1, -1, 1, 0 },
                headerGrid,
                UI.Divider(p.BorderDivider),
                bodyScroll,
                UI.Divider(p.BorderDivider),
                footerBar);

            var layer = new Grid();
            layer.Children.Add(UI.SpecularTopLine(14, p));
            layer.Children.Add(layout);

            rootFrame = new Border {
                Child = layer,
                Background = UI.B(p.GlassSheet),
                BorderBrush = UI.B(p.BorderSheet),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(UI.WindowCornerRadius),
                SnapsToDevicePixels = true
            };
            Content = rootFrame;

            UI.RevealOnRender(this, content, 5, 145);
            KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        }
        protected void ScrollBodyToTop() { bodyScroll.ScrollToTop(); }
        private void ApplyBackdropState(bool active)
        {
            GlassPalette p = UI.Palette;
            rootFrame.Background = UI.B(active ? p.GlassSheet : p.SurfaceWindow);
        }
        protected void Warn(string text)
        {
            message.Text = text ?? "";
            if (!String.IsNullOrEmpty(text)) UI.Shake(message, 4, 130);
        }
        protected void Add(params UIElement[] items) { foreach (var item in items) content.Children.Add(item); }
        protected void Footer(string save, Action click, FrameworkElement left = null, bool danger = false, bool showCancel = true, bool primary = true)
        {
            string style = danger ? "danger" : primary ? "primary" : "normal";
            confirm = UI.Btn(save, click, style);
            confirm.MinWidth = 88;
            confirm.IsDefault = !danger;
            AutomationProperties.SetName(confirm, save);
            if (showCancel)
            {
                var cancel = UI.Btn("取消", Close, "normal");
                cancel.MinWidth = 72;
                AutomationProperties.SetName(cancel, "取消");
                buttons.Children.Add(UI.Row(new double[] { -1, 0, 0 }, left, UI.Margin(cancel, 0, 0, 8), confirm));
            }
            else
            {
                buttons.Children.Add(UI.Row(new double[] { -1, 0 }, left, confirm));
            }
        }
        protected void Accept() { DialogResult = true; }
        protected static TextBlock SectionTitle(string text, double top = 0, double bottom = 7)
        {
            return UI.Margin(UI.T(text, 11.5, UI.Palette.InkMuted, true), 0, top, 0, bottom);
        }
        protected static FrameworkElement Label(string text, FrameworkElement child, double top = 8, double bottom = 5)
        {
            AutomationProperties.SetName(child, text);
            var seq = child as SequenceBox;
            if (seq != null) seq.SetAccessibleName(text);
            return UI.V(UI.Margin(UI.T(text, 12, UI.Palette.InkSub, false), 0, top, 0, bottom), child);
        }
        protected static ComboBox Options(string[] choices, int index)
        {
            return new ComboBox { ItemsSource = choices, SelectedIndex = index };
        }
        protected static Grid Pair(FrameworkElement left, FrameworkElement right)
        {
            return UI.Row(new double[] { -1, -1 }, UI.Margin(left, 0, 0, 8), UI.Margin(right, 8));
        }
    }

    internal sealed class ConfirmSheet : Sheet
    {
        internal ConfirmSheet(string title, string body, string action, double height = 212) : base(title, 424, height)
        {
            GlassPalette p = UI.Palette;
            Add(UI.Margin(UI.Row(new double[] { 0, -1 },
                UI.Margin(UI.Glyph("warn", 17, p.InkRed, 1.65), 0, 2, 12, 0),
                UI.Wrap(body, 13, p.InkText)), 0, 8));
            Footer(action, Accept, null, true);
        }
    }

    internal sealed class NoticeSheet : Sheet
    {
        internal NoticeSheet(string title, string body, string action = "知道了", bool warning = true)
            : base(title, 424, 216)
        {
            GlassPalette p = UI.Palette;
            string tone = warning ? p.InkAmber : p.InkSub;
            Add(UI.Margin(UI.Row(new double[] { 0, -1 },
                UI.Margin(UI.Glyph(warning ? "warn" : "info", 17, tone, 1.65), 0, 2, 12, 0),
                UI.Wrap(body, 13, p.InkText)), 0, 8));
            Footer(action, Accept, null, false, false, true);
        }
    }

    internal sealed class SequenceBox : Grid
    {
        private readonly Border ring, pad;
        private readonly StackPanel slots = UI.H();
        private readonly TextBlock prompt = UI.T("", 11.5, UI.Palette.InkMuted);
        private readonly TextBlock count = UI.T("", 11, UI.Palette.InkMuted, false);
        private readonly int max;
        private readonly bool prefixStyle;
        private readonly string directionMode;
        internal string Prefix = "";
        internal string Suffix = "";
        internal event Action Changed;
        internal string Code { get { return Prefix + Suffix; } }
        internal void SetAccessibleName(string name) { AutomationProperties.SetName(pad, name); }
        internal SequenceBox(int limit, bool prefixStyle = false, string directionMode = "wasd")
        {
            GlassPalette p = UI.Palette;
            max = limit;
            this.prefixStyle = prefixStyle;
            this.directionMode = Rules.NormalizeDirectionKeys(directionMode);
            pad = new Border {
                Background = UI.B(p.SurfaceInput),
                BorderBrush = UI.B(p.BorderHairline),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Focusable = true,
                Height = 44,
                Cursor = Cursors.IBeam,
                SnapsToDevicePixels = true
            };

            ring = new Border {
                BorderBrush = UI.B(p.BorderRing),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(8.5),
                Margin = new Thickness(-1.5),
                Opacity = 0,
                IsHitTestVisible = false
            };

            prompt.Margin = new Thickness(8, 0, 8, 0);
            prompt.HorizontalAlignment = HorizontalAlignment.Right;

            var slotsView = new Viewbox {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = slots
            };

            pad.Child = UI.Margin(UI.Row(new double[] { -1, 0, 0 }, slotsView, prompt, UI.Margin(count, 8, 0, 2)), 10, 0, 10);

            var padHost = new Grid();
            padHost.Children.Add(ring);
            padHost.Children.Add(pad);

            pad.MouseLeftButtonDown += delegate { pad.Focus(); };
            pad.MouseEnter += delegate { if (!pad.IsKeyboardFocused && Code.Length <= max) pad.BorderBrush = UI.B(UI.Palette.BorderHover); };
            pad.MouseLeave += delegate { if (!pad.IsKeyboardFocused && Code.Length <= max) pad.BorderBrush = UI.B(UI.Palette.BorderHairline); };
            pad.GotKeyboardFocus += delegate {
                GlassPalette cur = UI.Palette;
                pad.BorderBrush = UI.B(Code.Length > max ? cur.InkRed : cur.BorderFocus);
                pad.Background = UI.B(cur.SurfaceInputFocus);
                UI.FadeTo(ring, 0.55, 120);
                Update();
            };
            pad.LostKeyboardFocus += delegate {
                GlassPalette cur = UI.Palette;
                pad.BorderBrush = UI.B(Code.Length > max ? cur.InkRed : cur.BorderHairline);
                pad.Background = UI.B(cur.SurfaceInput);
                UI.FadeTo(ring, 0, 120);
                Update();
            };

            InputMethod.SetIsInputMethodEnabled(pad, false);
            pad.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                if (k == Key.Tab || k == Key.Enter) return;
                if (k == Key.Escape)
                {
                    e.Handled = true;
                    Keyboard.ClearFocus();
                    return;
                }
                e.Handled = true;
                if (e.IsRepeat) return;
                if (k == Key.Delete)
                {
                    if (Suffix.Length > 0) { Suffix = ""; Update(); }
                    else UI.Shake(pad, 3, 100);
                    return;
                }
                if (k == Key.Back)
                {
                    if (Suffix.Length > 0) { Suffix = Suffix.Substring(0, Suffix.Length - 1); Update(); }
                    else UI.Shake(pad, 3, 100);
                    return;
                }
                if (k == Key.LeftShift || k == Key.RightShift || k == Key.LeftCtrl || k == Key.RightCtrl ||
                    k == Key.LeftAlt || k == Key.RightAlt || k == Key.LWin || k == Key.RWin ||
                    k == Key.Capital || k == Key.NumLock || k == Key.Scroll)
                    return;
                char dir = Keys.Direction(KeyInterop.VirtualKeyFromKey(k), this.directionMode);
                if (dir != '\0')
                {
                    if (Code.Length < max) { Suffix += dir; Update(true); }
                    else UI.Shake(pad, 3.5, 110);
                    return;
                }
                UI.Shake(pad, 3, 100);
            };

            var clear = UI.IconBtn("reset", "清空录入", null, 14, p.InkMuted);
            clear.Click += delegate { UI.Pop(clear, 0.86, 110); Suffix = ""; pad.Focus(); Update(); };
            clear.Width = 32;
            clear.Height = 32;

            Children.Add(UI.Row(new double[] { -1, 0 }, padHost, UI.Margin(clear, 6)));
            Update();
        }
        internal void Update(bool animateLast = false)
        {
            GlassPalette p = UI.Palette;
            bool focused = pad.IsKeyboardFocused;
            string current = Code;
            bool overflow = current.Length > max;
            slots.Children.Clear();

            const double capSize = 24;
            const double gap = 4;

            for (int i = 0; i < Prefix.Length; i++)
            {
                var cap = UI.Keycap(Prefix[i], KeycapState.Prefix, capSize, p);
                bool hasNext = i < Prefix.Length - 1 || Suffix.Length > 0 || Prefix.Length < max;
                slots.Children.Add(UI.Margin(cap, 0, 0, hasNext ? gap : 0));
            }

            if (Prefix.Length > 0)
            {
                var sep = new Border {
                    Width = 1,
                    Height = 16,
                    Background = UI.B(p.BorderDivider),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(1, 0, gap + 1, 0)
                };
                slots.Children.Add(sep);
            }

            for (int i = 0; i < Suffix.Length; i++)
            {
                var cap = UI.Keycap(Suffix[i], prefixStyle ? KeycapState.Prefix : KeycapState.Idle, capSize, p);
                if (animateLast && i == Suffix.Length - 1) UI.Pop(cap, 0.84, 110);
                bool hasNext = Prefix.Length + i < current.Length - 1 || Prefix.Length + i < max - 1;
                slots.Children.Add(UI.Margin(cap, 0, 0, hasNext ? gap : 0));
            }

            for (int i = current.Length; i < max; i++)
            {
                bool isCursor = focused && i == current.Length;
                FrameworkElement slotEl;
                if (isCursor)
                {
                    slotEl = new Border {
                        Width = capSize,
                        Height = capSize,
                        CornerRadius = new CornerRadius(5),
                        BorderBrush = UI.B(p.CursorBorder),
                        BorderThickness = new Thickness(1),
                        Background = UI.B(p.CursorBg),
                        VerticalAlignment = VerticalAlignment.Center,
                        SnapsToDevicePixels = true,
                        Child = new Border {
                            Width = 10,
                            Height = 1.5,
                            CornerRadius = new CornerRadius(1),
                            Background = UI.B(p.CursorBar),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Bottom,
                            Margin = new Thickness(0, 0, 0, 4)
                        }
                    };
                }
                else
                {
                    slotEl = new Rectangle {
                        Width = capSize,
                        Height = capSize,
                        RadiusX = 5,
                        RadiusY = 5,
                        Stroke = UI.B(focused ? p.BorderHover : p.EmptyKeyBorder),
                        StrokeThickness = 1,
                        StrokeDashArray = new DoubleCollection { 2.5, 2.5 },
                        Fill = UI.B(p.EmptyKeyBg),
                        VerticalAlignment = VerticalAlignment.Center,
                        SnapsToDevicePixels = true
                    };
                }
                slots.Children.Add(UI.Margin(slotEl, 0, 0, i < max - 1 ? gap : 0));
            }

            if (Suffix == "")
            {
                string keyPrompt = directionMode == "arrows" ? "方向键" : directionMode == "both" ? "WASD / 方向键" : "WASD";
                prompt.Text = focused ? (max >= 8 ? "按 " + keyPrompt + " 录入 · 退格撤回" : "按 " + keyPrompt) : "点击录入";
                prompt.Foreground = UI.B(focused ? p.InkSub : p.InkMuted);
                prompt.Visibility = Visibility.Visible;
            }
            else
            {
                prompt.Text = "";
                prompt.Visibility = Visibility.Collapsed;
            }

            count.Text = current.Length + " / " + max;
            if (overflow)
            {
                count.Foreground = UI.B(p.InkRed);
                pad.BorderBrush = UI.B(p.InkRed);
            }
            else
            {
                count.Foreground = UI.B(focused && current.Length > 0 ? p.InkSub : p.InkMuted);
                pad.BorderBrush = UI.B(focused ? p.BorderFocus : (pad.IsMouseOver ? p.BorderHover : p.BorderHairline));
            }

            if (Changed != null) Changed();
        }
    }

    internal sealed class KeyCapture : TextBox
    {
        internal string Value = "";
        internal int Trigger, Mask;
        internal event Action Recorded;
        private readonly bool triggerMode;
        private readonly Func<string> directionModeProvider;
        private int waiting;
        internal KeyCapture(bool trigger, Func<string> directionModeProvider = null)
        {
            SetResourceReference(StyleProperty, typeof(TextBox));
            triggerMode = trigger;
            this.directionModeProvider = directionModeProvider;
            IsReadOnly = true;
            IsReadOnlyCaretVisible = false;
            InputMethod.SetIsInputMethodEnabled(this, false);
            GotKeyboardFocus += delegate { Text = "请按下按键或组合键…"; waiting = 0; };
            LostKeyboardFocus += delegate { waiting = 0; RenderValue(); };
            PreviewKeyDown += OnDown;
            PreviewKeyUp += OnUp;
        }
        private string CurrentDirectionMode()
        {
            return directionModeProvider != null ? Rules.NormalizeDirectionKeys(directionModeProvider()) : "wasd";
        }
        private static int Vk(KeyEventArgs e) { return KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key); }
        private void OnDown(object sender, KeyEventArgs e)
        {
            int key = Vk(e);
            if (key == Keys.Esc)
            {
                e.Handled = true;
                waiting = 0;
                RenderValue();
                Keyboard.ClearFocus();
                return;
            }
            if (key == 9 && Keyboard.Modifiers == ModifierKeys.None) return;
            e.Handled = true;
            if (e.IsRepeat) return;
            if (Keys.Modifier(key) != 0)
            {
                waiting = key;
                Text = Desktop.KeyName(key) + " …";
                return;
            }
            waiting = 0;
            string dirMode = CurrentDirectionMode();
            if (triggerMode && !Keys.ValidTrigger(key, dirMode))
            {
                Trigger = 0; Value = "";
                Text = dirMode == "arrows" ? "请避开方向键和 Esc"
                    : dirMode == "both" ? "请避开 W、A、S、D、方向键和 Esc"
                    : "请避开 W、A、S、D 和 Esc";
                return;
            }
            if (key < 8 || key >= 255) return;
            Set(key, Desktop.Modifiers());
        }
        private void OnUp(object sender, KeyEventArgs e)
        {
            int key = Vk(e);
            if (triggerMode && waiting == key && Keys.ValidTrigger(key, CurrentDirectionMode()))
            {
                waiting = 0; Set(key, 0); e.Handled = true;
            }
        }
        private void Set(int key, int mods)
        {
            Trigger = key; Mask = mods; Value = Keys.Chord(mods, key);
            RenderValue();
            if (Recorded != null) Recorded();
        }
        internal void RenderValue()
        {
            if (Value == "") Text = "点击后按下快捷键";
            else if (triggerMode && Trigger == 17 && Mask == 0) Text = "任意 Ctrl";
            else Text = Desktop.ChordName(Value);
        }
    }

    internal sealed class Editor : Sheet
    {
        private sealed class EntryOption
        {
            internal Entry Entry;
            internal string GroupName;
            public override string ToString()
            {
                string kindName = Rules.KindNames[Array.IndexOf(Rules.Kinds, Entry.Kind)];
                return Entry.Name + "  ·  " + (String.IsNullOrEmpty(GroupName) ? kindName : GroupName);
            }
        }

        private readonly Library lib;
        private readonly Entry item;
        private readonly TextBox name = new TextBox { MaxLength = 48 }, note = new TextBox { MaxLength = 160 }, target = new TextBox(), icon = new TextBox();
        private readonly TextBox argsBox = new TextBox();
        private readonly TextBox workDirBox = new TextBox();
        private readonly CheckBox newInstanceBox = new CheckBox { Content = "每次启动新实例" };
        private readonly CheckBox folderNewInstanceBox = new CheckBox { Content = "每次打开新窗口" };
        private readonly CheckBox silentBox = new CheckBox { Content = "静默后台运行（不显示终端窗口）" };
        private readonly ComboBox shellCombo;
        private readonly ComboBox comboPicker = new ComboBox();
        private readonly StackPanel comboListPanel = UI.V();
        private readonly TextBlock comboHint = UI.T("", 11.5, UI.Palette.InkMuted);
        private readonly List<string> comboSteps = new List<string>();
        private readonly SequenceBox seq;
        private readonly ComboBox kind, category, system;
        private readonly KeyCapture capture = new KeyCapture(false);
        private readonly StackPanel targetSlot = UI.V();
        private readonly TextBlock targetLabel = UI.T("", 12, UI.Palette.InkSub, false);
        private readonly Border hintDot = UI.Dot(UI.Palette.InkMuted, 5.5);
        private readonly TextBlock hint = UI.T("", 11.5, UI.Palette.InkMuted);
        private readonly ContentControl iconPreview = new ContentControl { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly WrapPanel suggestItems = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock suggestStatus = UI.Wrap("", 11.5, UI.Palette.InkSub);
        private readonly TextBlock suggestPage = UI.T("", 11, UI.Palette.InkMuted, false);
        private readonly Border suggestPanel;
        private readonly Button suggestToggle, suggestMore;
        private readonly Dictionary<string, string> targetDrafts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly FrameworkElement workDirRow;
        private readonly StackPanel appAdvPanel = UI.V();
        private readonly Button appAdvToggle;
        private TextBlock appAdvLabel;
        private FrameworkElement appAdvChevron;
        private bool appAdvOpen;
        private string activeKind;
        private TextBlock suggestToggleLabel;
        private FrameworkElement suggestToggleChevron;
        private List<string> suggestions = new List<string>();
        private int suggestOffset;
        private string suggestedForCode;
        private bool suggestOpen, applyingSuggestion;
        private bool changedName, updatingName, ready;
        private bool syncingNewInst;
        private const double BaseHeight = 612;
        internal Entry Result { get { return item; } }
        private Category Selected { get { return lib.Groups[category.SelectedIndex]; } }
        private string Type { get { return Rules.Kinds[kind.SelectedIndex]; } }
        internal Editor(Library library, string group, Entry existing = null, FoundApp found = null) :
            base(existing == null ? "添加战备" : "编辑战备", 564, BaseHeight)
        {
            GlassPalette p = UI.Palette;
            lib = library;
            item = existing ?? new Entry { Group = group ?? lib.Groups[0].Id };
            if (found != null)
            {
                item.Name = found.Name;
                item.Target = found.Path;
                if (!String.IsNullOrEmpty(found.Kind) && Rules.Kinds.Contains(found.Kind))
                    item.Kind = found.Kind;
            }
            seq = new SequenceBox(8, false, lib.Settings != null ? lib.Settings.DirectionKeys : "wasd");
            name.Text = item.Name; note.Text = item.Note; icon.Text = item.IconPath;
            argsBox.Text = item.Arguments ?? "";
            workDirBox.Text = item.WorkingDir ?? "";
            newInstanceBox.IsChecked = item.NewInstance;
            folderNewInstanceBox.IsChecked = item.NewInstance;
            silentBox.IsChecked = item.Silent;
            shellCombo = Options(Rules.ScriptShellNames, Math.Max(0, Array.IndexOf(Rules.ScriptShells, Rules.NormalizeScriptShell(item.ScriptShell))));
            appAdvOpen = !String.IsNullOrWhiteSpace(item.Arguments) || !String.IsNullOrWhiteSpace(item.WorkingDir) || item.NewInstance;

            newInstanceBox.Checked += delegate { if (!syncingNewInst) { syncingNewInst = true; folderNewInstanceBox.IsChecked = true; syncingNewInst = false; } };
            newInstanceBox.Unchecked += delegate { if (!syncingNewInst) { syncingNewInst = true; folderNewInstanceBox.IsChecked = false; syncingNewInst = false; } };
            folderNewInstanceBox.Checked += delegate { if (!syncingNewInst) { syncingNewInst = true; newInstanceBox.IsChecked = true; syncingNewInst = false; } };
            folderNewInstanceBox.Unchecked += delegate { if (!syncingNewInst) { syncingNewInst = true; newInstanceBox.IsChecked = false; syncingNewInst = false; } };

            if (item.Kind == "combo")
                comboSteps.AddRange(Rules.ParseComboSteps(item.Target));

            category = Options(lib.Groups.Select(g => g.Name).ToArray(), lib.Groups.FindIndex(g => g.Id == item.Group));
            kind = Options(Rules.KindNames, Array.IndexOf(Rules.Kinds, item.Kind));
            activeKind = item.Kind;
            int sysIndex = item.Kind == "system" ? Array.IndexOf(Rules.Commands, item.Target) : 0;
            if (sysIndex < 0) sysIndex = 0;
            changedName = existing != null
                ? !(item.Kind == "system" && item.Name == Rules.CommandNames[sysIndex])
                : found != null;
            system = Options(Rules.CommandNames, sysIndex);

            if (item.Kind == "keys") { capture.Value = item.Target; capture.RenderValue(); }
            else if (item.Kind != "system" && item.Kind != "combo")
            {
                target.Text = item.Target;
                targetDrafts[item.Kind] = item.Target;
            }

            name.TextChanged += delegate { if (!updatingName) changedName = name.Text.Trim().Length > 0; };
            category.SelectionChanged += delegate { SetPrefix(); };
            kind.SelectionChanged += delegate {
                if (IsTextTargetKind(activeKind)) targetDrafts[activeKind] = target.Text;
                activeKind = Type;
                if (IsTextTargetKind(activeKind))
                {
                    string draft;
                    target.Text = targetDrafts.TryGetValue(activeKind, out draft) ? draft : "";
                }
                RefreshType();
                RefreshIcon();
                AdjustEditorHeight();
            };
            system.SelectionChanged += delegate { Suggest(Rules.CommandNames[system.SelectedIndex]); RefreshIcon(); };
            capture.Recorded += delegate { Suggest(Desktop.ChordName(capture.Value)); RefreshIcon(); };
            target.TextChanged += delegate { if (IsTextTargetKind(activeKind)) targetDrafts[activeKind] = target.Text; RefreshIcon(); };
            icon.TextChanged += delegate { RefreshIcon(); };
            shellCombo.SelectionChanged += delegate {
                if (Type == "script")
                    targetLabel.Text = "命令或脚本内容（" + (shellCombo.SelectedIndex == 1 ? "CMD" : "PowerShell") + "）";
            };

            workDirRow = UI.Row(new double[] { -1, 0 }, workDirBox, UI.Margin(UI.Btn("浏览", BrowseWorkDir), 8));
            appAdvToggle = BuildAppAdvToggle();
            var advBody = UI.BoxBrush(
                UI.Margin(UI.V(
                    Pair(Label("启动参数（可选）", argsBox, 0, 4), Label("工作目录（可选）", workDirRow, 0, 4)),
                    UI.Margin(newInstanceBox, 0, 8, 0, 0)), 11, 9, 11, 9),
                UI.B(p.SurfaceSubtle), 7, UI.B(p.BorderHairline));
            appAdvPanel.Children.Add(UI.Margin(advBody, 0, 6, 0, 0));
            appAdvPanel.Visibility = appAdvOpen ? Visibility.Visible : Visibility.Collapsed;

            seq.Prefix = Selected.Prefix;
            seq.Suffix = item.Code.Length >= seq.Prefix.Length ? item.Code.Substring(seq.Prefix.Length) : "";
            seq.Changed += Check;

            var iconBtn = UI.Btn(iconPreview, BrowseIcon, "bare");
            iconBtn.Width = 42;
            iconBtn.Height = 42;
            iconBtn.VerticalAlignment = VerticalAlignment.Bottom;
            iconBtn.ToolTip = "点击更换自定义图标（也可拖入图片或程序）";
            AutomationProperties.SetName(iconBtn, "更换自定义图标");

            AllowDrop = true;
            target.AllowDrop = true;
            icon.AllowDrop = true;
            iconBtn.AllowDrop = true;
            AttachIconDrop(icon);
            AttachIconDrop(iconBtn);
            AttachTargetDrop(target);
            AttachTargetDrop(this);

            var identityRow = UI.Row(new double[] { 42, -1 },
                iconBtn,
                UI.Margin(Pair(Label("战备名称", name, 0, 5), Label("所属分类", category, 0, 5)), 12));

            suggestToggle = BuildSuggestToggle();
            var seqHeader = UI.Margin(UI.Row(new double[] { -1, 0 }, SectionTitle("方向指令", 0, 0), suggestToggle), 0, 0, 0, 7);
            hint.TextWrapping = TextWrapping.Wrap;
            hintDot.VerticalAlignment = VerticalAlignment.Top;
            hintDot.Margin = new Thickness(0, 5, 0, 0);
            var hintRow = UI.Margin(UI.Row(new double[] { 12, -1 }, hintDot, hint), 2, 7, 0, 0);
            suggestPanel = BuildSuggestPanel(out suggestMore);

            var reset = UI.IconBtn("reset", "使用默认图标", delegate { icon.Clear(); }, 14, p.InkMuted);
            var iconRow = UI.Row(new double[] { -1, 0, 0 }, icon, UI.Margin(UI.Btn("浏览", BrowseIcon), 8), UI.Margin(reset, 4));

            Add(
                identityRow,
                UI.Margin(UI.Divider(p.BorderSoft), 0, 8, 0, 6),
                seqHeader,
                seq,
                hintRow,
                suggestPanel,
                UI.Margin(UI.Divider(p.BorderSoft), 0, 8, 0, 6),
                SectionTitle("目标配置", 0, 1),
                Label("操作类型", kind, 3, 3),
                UI.Margin(targetLabel, 0, 5, 0, 3),
                targetSlot,
                UI.Margin(UI.Divider(p.BorderSoft), 0, 8, 0, 6),
                SectionTitle("可选信息", 0, 1),
                Label("描述（可选）", note, 3, 3),
                Label("自定义图标（可选）", iconRow, 5, 0)
            );

            Footer("保存战备", Save);
            Loaded += delegate {
                AdjustEditorHeight();
                ClampTopToWorkArea();
            };
            RefreshType();
            RefreshIcon();
            AdjustEditorHeight();
            seq.Update();
            ready = true;
        }
        private static bool IsTextTargetKind(string k)
        {
            return k == "app" || k == "file" || k == "folder" || k == "web" || k == "script";
        }
        private static void Detach(UIElement el)
        {
            if (el == null) return;
            FrameworkElement fe = el as FrameworkElement;
            if (fe == null) return;
            Panel panel = fe.Parent as Panel;
            if (panel != null) panel.Children.Remove(fe);
        }
        private static string FirstDroppedPath(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0 || String.IsNullOrWhiteSpace(paths[0])) return null;
            return paths[0];
        }
        private void AttachIconDrop(FrameworkElement el)
        {
            string[] iconExts = { ".ico", ".png", ".jpg", ".jpeg", ".exe", ".lnk" };
            el.DragOver += delegate(object sender, DragEventArgs e) {
                string p = FirstDroppedPath(e);
                string ext = p == null ? "" : IOPath.GetExtension(p).ToLowerInvariant();
                e.Effects = (p != null && File.Exists(p) && iconExts.Contains(ext)) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            el.Drop += delegate(object sender, DragEventArgs e) {
                string p = FirstDroppedPath(e);
                string ext = p == null ? "" : IOPath.GetExtension(p).ToLowerInvariant();
                if (p != null && File.Exists(p) && iconExts.Contains(ext))
                {
                    icon.Text = p;
                    e.Handled = true;
                }
            };
        }
        private void AttachTargetDrop(FrameworkElement el)
        {
            el.DragOver += delegate(object sender, DragEventArgs e) {
                string p = FirstDroppedPath(e);
                e.Effects = (p != null && (File.Exists(p) || Directory.Exists(p))) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            el.Drop += delegate(object sender, DragEventArgs e) {
                string p = FirstDroppedPath(e);
                if (p == null || (!File.Exists(p) && !Directory.Exists(p))) return;
                string newKind = Directory.Exists(p) ? "folder"
                    : new[] { ".exe", ".lnk" }.Contains(IOPath.GetExtension(p), StringComparer.OrdinalIgnoreCase) ? "app"
                    : "file";
                targetDrafts[newKind] = p;
                int idx = Array.IndexOf(Rules.Kinds, newKind);
                if (kind.SelectedIndex != idx) kind.SelectedIndex = idx;
                else target.Text = p;
                string suggested = newKind == "folder" ? new DirectoryInfo(p).Name : IOPath.GetFileNameWithoutExtension(p);
                Suggest(suggested);
                e.Handled = true;
            };
        }
        private void RefreshIcon()
        {
            var preview = new Entry {
                Kind = Type,
                Target = Type == "system" ? Rules.Commands[system.SelectedIndex]
                    : Type == "keys" ? capture.Value
                    : Type == "combo" ? Rules.FormatComboSteps(comboSteps)
                    : target.Text.Trim().Trim('"'),
                IconPath = icon.Text.Trim().Trim('"')
            };
            var visual = UI.EntryIcon(preview, 42);
            iconPreview.Content = visual;
            if (ready) UI.Pop(visual, 0.88, 120);
        }
        private Button BuildAppAdvToggle()
        {
            GlassPalette p = UI.Palette;
            appAdvLabel = UI.T("高级选项（启动参数 · 工作目录 · 新实例）", 11.5, p.InkSub, false);
            appAdvChevron = UI.Glyph("chevron", 10, p.InkMuted, 1.8);
            appAdvChevron.RenderTransformOrigin = new Point(0.5, 0.5);
            appAdvChevron.RenderTransform = new RotateTransform(appAdvOpen ? -90 : 90);
            var btn = UI.Btn(UI.H(appAdvLabel, UI.Margin(appAdvChevron, 6, 0, 0, 0)), delegate {
                appAdvOpen = !appAdvOpen;
                appAdvPanel.Visibility = appAdvOpen ? Visibility.Visible : Visibility.Collapsed;
                appAdvChevron.RenderTransform = new RotateTransform(appAdvOpen ? -90 : 90);
                AdjustEditorHeight();
            }, "bare");
            btn.Height = 24;
            btn.HorizontalAlignment = HorizontalAlignment.Left;
            btn.Margin = new Thickness(0, 5, 0, 0);
            btn.MouseEnter += delegate { appAdvLabel.Foreground = UI.B(UI.Palette.InkText); };
            btn.MouseLeave += delegate { appAdvLabel.Foreground = UI.B(UI.Palette.InkSub); };
            AutomationProperties.SetName(btn, "高级选项");
            return btn;
        }
        private Button BuildSuggestToggle()
        {
            GlassPalette p = UI.Palette;
            suggestToggleLabel = UI.T("推荐指令", 11.5, p.InkSub, false);
            suggestToggleChevron = UI.Glyph("chevron", 10, p.InkMuted, 1.8);
            suggestToggleChevron.RenderTransformOrigin = new Point(0.5, 0.5);
            suggestToggleChevron.RenderTransform = new RotateTransform(90);
            var btn = UI.Btn(UI.H(suggestToggleLabel, UI.Margin(suggestToggleChevron, 5, 0, 0, 0)), ToggleSuggestions, "suggest-toggle");
            btn.Height = 24;
            btn.Padding = new Thickness(9, 0, 7, 0);
            btn.ToolTip = "按需展开当前分类的可用后缀推荐";
            AutomationProperties.SetName(btn, "推荐指令");
            btn.MouseEnter += delegate { UpdateSuggestToggleVisual(btn, true); };
            btn.MouseLeave += delegate { UpdateSuggestToggleVisual(btn, false); };
            UpdateSuggestToggleVisual(btn, false);
            return btn;
        }
        private void UpdateSuggestToggleVisual(Button btn, bool hovered)
        {
            GlassPalette p = UI.Palette;
            if (suggestOpen)
            {
                btn.Background = UI.B(hovered ? p.SurfaceCardHover : p.SurfaceChipActive);
                btn.BorderBrush = UI.B(hovered ? p.BorderHover : p.BorderChipActive);
                suggestToggleLabel.Foreground = UI.B(p.InkText);
                suggestToggleChevron.RenderTransform = new RotateTransform(-90);
            }
            else
            {
                btn.Background = UI.B(hovered ? p.SurfaceCardHover : p.SurfaceChip);
                btn.BorderBrush = UI.B(hovered ? p.BorderHover : p.BorderHairline);
                suggestToggleLabel.Foreground = UI.B(hovered ? p.InkText : p.InkSub);
                suggestToggleChevron.RenderTransform = new RotateTransform(90);
            }
        }
        private static Button BuildSuggestAction(string text, bool muted, bool bordered, Action click)
        {
            GlassPalette p = UI.Palette;
            string color = muted ? p.InkMuted : p.InkSub;
            var label = UI.T(text, 11, color, false);
            var btn = UI.Btn(label, click, "suggest-action");
            btn.Height = 22;
            btn.Padding = new Thickness(8, 0, 8, 0);
            btn.Background = Brushes.Transparent;
            btn.BorderBrush = bordered ? UI.B(p.BorderHairline) : Brushes.Transparent;
            btn.MouseEnter += delegate {
                GlassPalette cur = UI.Palette;
                btn.Background = UI.B(cur.SurfaceCardHover);
                btn.BorderBrush = bordered ? UI.B(cur.BorderHover) : Brushes.Transparent;
                label.Foreground = UI.B(cur.InkText);
            };
            btn.MouseLeave += delegate {
                GlassPalette cur = UI.Palette;
                btn.Background = Brushes.Transparent;
                btn.BorderBrush = bordered ? UI.B(cur.BorderHairline) : Brushes.Transparent;
                label.Foreground = UI.B(muted ? cur.InkMuted : cur.InkSub);
            };
            AutomationProperties.SetName(btn, text);
            return btn;
        }
        private Border BuildSuggestPanel(out Button moreButton)
        {
            GlassPalette p = UI.Palette;
            suggestStatus.LineHeight = 17;
            moreButton = BuildSuggestAction("换一组", false, true, NextSuggestionPage);
            var closeButton = BuildSuggestAction("收起", true, false, CloseSuggestions);
            var header = UI.Row(new double[] { 0, 0, -1, 0, 0 },
                UI.T("推荐后缀", 11, p.InkMuted, false),
                UI.Margin(suggestPage, 7, 0, 0, 0),
                null,
                UI.Margin(moreButton, 0, 0, 6, 0),
                closeButton);
            var body = UI.V(header, UI.Margin(suggestItems, 0, 6, 0, 0), UI.Margin(suggestStatus, 0, 5, 0, 0));
            var panel = UI.BoxBrush(UI.Margin(body, 11, 7, 11, 7), UI.B(p.SurfaceSubtle), 7, UI.B(p.BorderHairline));
            panel.Margin = new Thickness(0, 8, 0, 0);
            panel.Visibility = Visibility.Collapsed;
            return panel;
        }
        private Button BuildSuggestionChip(string suffix)
        {
            GlassPalette p = UI.Palette;
            var caps = UI.H();
            for (int i = 0; i < suffix.Length; i++)
                caps.Children.Add(UI.Margin(UI.Keycap(suffix[i], KeycapState.Idle, 17, p), 0, 0, i == suffix.Length - 1 ? 0 : 2.5));
            var btn = UI.Btn(caps, delegate { ApplySuggestion(suffix); }, "suggestion");
            btn.PreviewMouseDoubleClick += delegate(object sender, MouseButtonEventArgs e) {
                if (e.ChangedButton == MouseButton.Left) e.Handled = true;
            };
            btn.Height = 28;
            btn.MinWidth = 42;
            btn.Padding = new Thickness(8, 0, 8, 0);
            btn.Margin = new Thickness(0, 0, 7, 6);
            btn.Background = UI.B(p.SurfaceChip);
            btn.BorderBrush = UI.B(p.BorderHairline);
            string arrows = Keys.Arrows(suffix);
            btn.ToolTip = arrows + "  ·  " + suffix + "\n点击填入后续方向";
            AutomationProperties.SetName(btn, "推荐后缀 " + arrows + " " + suffix);
            btn.MouseEnter += delegate { btn.Background = UI.B(UI.Palette.SurfaceCardHover); btn.BorderBrush = UI.B(UI.Palette.BorderHover); };
            btn.MouseLeave += delegate { btn.Background = UI.B(UI.Palette.SurfaceChip); if (!btn.IsKeyboardFocused) btn.BorderBrush = UI.B(UI.Palette.BorderHairline); };
            return btn;
        }
        private void ToggleSuggestions()
        {
            if (suggestOpen) CloseSuggestions();
            else
            {
                suggestOpen = true;
                suggestOffset = 0;
                suggestPanel.Visibility = Visibility.Visible;
                UpdateSuggestToggleVisual(suggestToggle, suggestToggle.IsMouseOver);
                RefreshSuggestions(true);
                AdjustEditorHeight();
            }
        }
        private void CloseSuggestions()
        {
            suggestOpen = false;
            suggestOffset = 0;
            suggestPanel.Visibility = Visibility.Collapsed;
            UpdateSuggestToggleVisual(suggestToggle, suggestToggle.IsMouseOver);
            AdjustEditorHeight();
        }
        private void AdjustEditorHeight()
        {
            double extra = 0;
            if (suggestOpen) extra += 80;
            string t = Type;
            if (t == "app") extra += appAdvOpen ? 160 : 28;
            else if (t == "folder") extra += 34;
            else if (t == "script") extra += 192;
            else if (t == "combo") extra += Math.Min(248, 184 + Math.Max(0, comboSteps.Count - 1) * 28);
            double maxH = SystemParameters.WorkArea.Height - 24;
            Height = Math.Min(BaseHeight + extra, maxH);
            ClampTopToWorkArea();
        }
        private void ClampTopToWorkArea()
        {
            if (Double.IsNaN(Top) || Double.IsNaN(Left)) return;
            Rect work = SystemParameters.WorkArea;
            double w = ActualWidth > 0 ? ActualWidth : Width;
            Rect current = new Rect(Left, Top, w, Height);
            if (!current.IntersectsWith(work)) return;
            if (Top + Height > work.Bottom) Top = Math.Max(work.Top, work.Bottom - Height);
            if (Top < work.Top) Top = work.Top;
        }
        private void NextSuggestionPage()
        {
            if (suggestions.Count <= 3) return;
            suggestOffset += 3;
            if (suggestOffset >= suggestions.Count) suggestOffset = 0;
            RenderSuggestions();
        }
        private void ApplySuggestion(string suffix)
        {
            applyingSuggestion = true;
            try
            {
                seq.Suffix = suffix;
                seq.Update(true);
            }
            finally
            {
                applyingSuggestion = false;
            }
        }
        private void RefreshSuggestions(bool resetPage)
        {
            if (resetPage) suggestOffset = 0;
            suggestedForCode = seq.Code;
            suggestions = Rules.SuggestSuffixes(lib, Selected, item.Id, seq.Code);
            if (suggestOffset >= suggestions.Count) suggestOffset = 0;
            RenderSuggestions();
        }
        private void RenderSuggestions()
        {
            GlassPalette p = UI.Palette;
            suggestItems.Children.Clear();
            var inner = (FrameworkElement)suggestPanel.Child;
            if (!lib.HasUsablePrefix(Selected))
            {
                string reason = Rules.CheckPrefix(lib.Groups, Selected.Id, Selected.Prefix);
                suggestItems.Visibility = Visibility.Collapsed;
                suggestMore.Visibility = Visibility.Collapsed;
                suggestPage.Visibility = Visibility.Collapsed;
                suggestStatus.Visibility = Visibility.Visible;
                suggestStatus.Text = String.IsNullOrEmpty(reason)
                    ? "当前分类前缀不可用，请先在分类设置中修正。"
                    : "当前分类前缀不可用：" + reason + " 请先在分类设置中修正。";
                suggestStatus.Foreground = UI.B(p.InkAmber);
                inner.Margin = new Thickness(11, 7, 11, 7);
                return;
            }
            if (suggestions.Count == 0)
            {
                bool prefixBlocked = lib.Entries.Any(e => e.Id != item.Id && Selected.Prefix.StartsWith(e.Code, StringComparison.Ordinal));
                suggestItems.Visibility = Visibility.Collapsed;
                suggestMore.Visibility = Visibility.Collapsed;
                suggestPage.Visibility = Visibility.Collapsed;
                suggestStatus.Visibility = Visibility.Visible;
                suggestStatus.Text = prefixBlocked
                    ? "当前分类前缀已被现有指令占用，暂无其他可用组合。"
                    : "当前分类没有其他可用组合。";
                suggestStatus.Foreground = UI.B(p.InkSub);
                inner.Margin = new Thickness(11, 7, 11, 7);
                return;
            }

            suggestStatus.Visibility = Visibility.Collapsed;
            suggestItems.Visibility = Visibility.Visible;
            bool paged = suggestions.Count > 3;
            suggestMore.Visibility = paged ? Visibility.Visible : Visibility.Collapsed;
            suggestPage.Visibility = paged ? Visibility.Visible : Visibility.Collapsed;
            if (paged)
                suggestPage.Text = (suggestOffset / 3 + 1) + " / " + ((suggestions.Count + 2) / 3);
            foreach (string suffix in suggestions.Skip(suggestOffset).Take(3))
                suggestItems.Children.Add(BuildSuggestionChip(suffix));
            inner.Margin = new Thickness(11, 7, 11, 1);
        }
        private void SetPrefix()
        {
            suggestedForCode = null;
            suggestOffset = 0;
            seq.Prefix = Selected.Prefix;
            seq.Update();
        }
        private void Check()
        {
            GlassPalette p = UI.Palette;
            string problem = Rules.CheckCode(lib.Entries, item.Id, seq.Code, seq.Prefix);
            string color = seq.Suffix == "" ? p.InkMuted : problem == null ? p.InkMint : p.InkRed;
            hint.Text = seq.Suffix == ""
                ? (seq.Prefix != "" ? "浅灰键为固定分类前缀，只需录入后续方向。" : "请先为这个分类设置前缀。")
                : problem ?? "指令可用";
            hint.Foreground = UI.B(color);
            hintDot.Background = UI.B(color);
            message.Text = "";
            if (ready && suggestOpen && seq.Code != suggestedForCode) RefreshSuggestions(!applyingSuggestion);
        }
        private void Suggest(string text)
        {
            if (!changedName)
            {
                updatingName = true;
                try { name.Text = text; }
                finally { updatingName = false; }
                changedName = false;
            }
        }
        private void ResetTargetTextBoxStyle(bool scriptMode)
        {
            if (scriptMode)
            {
                target.FontFamily = UI.MonoFont;
                target.FontSize = 12.5;
                target.Height = 56;
                target.TextWrapping = TextWrapping.Wrap;
                target.VerticalContentAlignment = VerticalAlignment.Top;
                target.Padding = new Thickness(10, 8, 10, 8);
                target.ToolTip = "PowerShell 示例：Get-Date  |  CMD 示例：echo hello";
            }
            else
            {
                target.FontFamily = UI.Font;
                target.FontSize = 13;
                target.Height = 34;
                target.TextWrapping = TextWrapping.NoWrap;
                target.VerticalContentAlignment = VerticalAlignment.Center;
                target.Padding = new Thickness(11, 0, 11, 0);
                target.ToolTip = null;
            }
        }
        private void RefreshComboUI()
        {
            GlassPalette p = UI.Palette;
            comboListPanel.Children.Clear();
            if (comboSteps.Count == 0)
            {
                comboListPanel.Children.Add(UI.Margin(
                    UI.Center(UI.T("尚未添加步骤，请从下方选择要串联的战备", 11.5, p.InkMuted)), 0, 20, 0, 20));
            }
            else
            {
                for (int i = 0; i < comboSteps.Count; i++)
                {
                    int idx = i;
                    string stepId = comboSteps[i];
                    Entry stepEntry = lib.Entries.FirstOrDefault(e => e.Id == stepId);
                    FrameworkElement iconEl = stepEntry != null
                        ? UI.EntryIcon(stepEntry, 20, p)
                        : UI.Glyph("warn", 14, p.InkRed, 1.6);
                    string titleText = stepEntry != null ? stepEntry.Name : "已失效的战备引用";
                    string kindHint = stepEntry != null
                        ? Rules.KindNames[Array.IndexOf(Rules.Kinds, stepEntry.Kind)]
                        : "缺失";
                    var upBtn = UI.IconBtn("up", "上移步骤", delegate {
                        string tmp = comboSteps[idx];
                        comboSteps[idx] = comboSteps[idx - 1];
                        comboSteps[idx - 1] = tmp;
                        RefreshComboUI();
                    }, 11.5, idx > 0 ? p.InkSub : p.InkDim);
                    upBtn.Width = upBtn.Height = 24;
                    upBtn.IsEnabled = idx > 0;
                    var downBtn = UI.IconBtn("down", "下移步骤", delegate {
                        string tmp = comboSteps[idx];
                        comboSteps[idx] = comboSteps[idx + 1];
                        comboSteps[idx + 1] = tmp;
                        RefreshComboUI();
                    }, 11.5, idx < comboSteps.Count - 1 ? p.InkSub : p.InkDim);
                    downBtn.Width = downBtn.Height = 24;
                    downBtn.IsEnabled = idx < comboSteps.Count - 1;
                    var delBtn = UI.IconBtn("close", "移除步骤", delegate {
                        comboSteps.RemoveAt(idx);
                        RefreshComboUI();
                    }, 11.5, p.InkMuted);
                    delBtn.Width = delBtn.Height = 24;

                    var rowGrid = UI.Row(new double[] { 20, 24, -1, 0, 0, 0, 0 },
                        UI.T((idx + 1).ToString(), 11, p.InkMuted, true),
                        iconEl,
                        UI.Margin(UI.T(titleText, 12.5, stepEntry != null ? p.InkText : p.InkRed, false), 6, 0, 6),
                        UI.Margin(UI.T(kindHint, 10.5, p.InkDim), 0, 0, 8),
                        upBtn,
                        downBtn,
                        delBtn);
                    var rowBox = UI.BoxBrush(UI.Margin(rowGrid, 9, 4, 6, 4), UI.B(p.SurfaceCard), 6, UI.B(p.BorderSoft));
                    if (i > 0) rowBox.Margin = new Thickness(0, 4, 0, 0);
                    comboListPanel.Children.Add(rowBox);
                }
            }

            // Build eligible entries excluding self and any entry that would introduce a cycle.
            var options = new List<EntryOption>();
            foreach (Entry candidate in lib.Entries)
            {
                if (candidate.Id == item.Id) continue;
                var proposed = new List<string>(comboSteps);
                proposed.Add(candidate.Id);
                if (Rules.ValidateCombo(lib.Entries, item.Id, Rules.FormatComboSteps(proposed)) != null) continue;
                Category cg = lib.Groups.FirstOrDefault(g => g.Id == candidate.Group);
                options.Add(new EntryOption { Entry = candidate, GroupName = cg != null ? cg.Name : "" });
            }
            comboPicker.ItemsSource = options;
            comboPicker.SelectedIndex = options.Count > 0 ? 0 : -1;

            string validation = Rules.ValidateCombo(lib.Entries, item.Id, Rules.FormatComboSteps(comboSteps));
            comboHint.Text = validation ?? ("共 " + comboSteps.Count + " 个步骤，按顺序依次执行");
            comboHint.Foreground = UI.B(validation != null ? (comboSteps.Count == 0 ? p.InkMuted : p.InkRed) : p.InkMint);
            RefreshIcon();
        }
        private void RefreshType()
        {
            GlassPalette p = UI.Palette;
            Detach(system);
            Detach(capture);
            Detach(target);
            Detach(shellCombo);
            Detach(silentBox);
            Detach(workDirRow);
            Detach(appAdvToggle);
            Detach(appAdvPanel);
            Detach(folderNewInstanceBox);
            Detach(comboPicker);
            Detach(comboListPanel);
            Detach(comboHint);
            targetSlot.Children.Clear();

            string type = Type;
            ResetTargetTextBoxStyle(type == "script");

            if (type == "system")
            {
                targetLabel.Text = "系统操作";
                targetSlot.Children.Add(system);
                Suggest(Rules.CommandNames[system.SelectedIndex]);
            }
            else if (type == "keys")
            {
                targetLabel.Text = "要发送的快捷键";
                capture.RenderValue();
                targetSlot.Children.Add(capture);
            }
            else if (type == "app")
            {
                targetLabel.Text = "应用路径或快捷方式";
                targetSlot.Children.Add(UI.Row(new double[] { -1, 0 }, target, UI.Margin(UI.Btn("浏览", BrowseTarget), 8)));
                targetSlot.Children.Add(appAdvToggle);
                appAdvPanel.Visibility = appAdvOpen ? Visibility.Visible : Visibility.Collapsed;
                targetSlot.Children.Add(appAdvPanel);
            }
            else if (type == "folder")
            {
                targetLabel.Text = "目标文件夹路径";
                targetSlot.Children.Add(UI.Row(new double[] { -1, 0 }, target, UI.Margin(UI.Btn("浏览", BrowseTarget), 8)));
                targetSlot.Children.Add(UI.Margin(folderNewInstanceBox, 0, 6, 0, 0));
            }
            else if (type == "script")
            {
                targetLabel.Text = "命令或脚本内容（" + (shellCombo.SelectedIndex == 1 ? "CMD" : "PowerShell") + "）";
                var topOpts = UI.Row(new double[] { 196, -1 },
                    shellCombo,
                    UI.Margin(silentBox, 12, 0, 0, 0));
                targetSlot.Children.Add(UI.Margin(topOpts, 0, 0, 0, 8));
                targetSlot.Children.Add(target);
                targetSlot.Children.Add(Label("工作目录（可选）", workDirRow, 8, 4));
            }
            else if (type == "combo")
            {
                targetLabel.Text = "组合步骤列表（按顺序执行）";
                var scroll = new ScrollViewer {
                    Content = UI.Margin(comboListPanel, 6, 6, 6, 6),
                    MaxHeight = 128,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                };
                var frame = UI.BoxBrush(scroll, UI.B(p.SurfaceInput), 7, UI.B(p.BorderHairline));
                frame.MinHeight = 62;
                var addBtn = UI.Btn("+ 添加", delegate {
                    EntryOption opt = comboPicker.SelectedItem as EntryOption;
                    if (opt == null) return;
                    comboSteps.Add(opt.Entry.Id);
                    RefreshComboUI();
                }, "normal");
                addBtn.MinWidth = 72;
                var addRow = UI.Margin(UI.Row(new double[] { -1, 0 }, comboPicker, UI.Margin(addBtn, 8)), 0, 8, 0, 0);
                targetSlot.Children.Add(frame);
                targetSlot.Children.Add(addRow);
                targetSlot.Children.Add(UI.Margin(comboHint, 2, 6, 0, 0));
                RefreshComboUI();
            }
            else
            {
                targetLabel.Text = type == "web" ? "网址（https:// 或 http://）" : "目标路径";
                if (type == "web") targetSlot.Children.Add(target);
                else targetSlot.Children.Add(UI.Row(new double[] { -1, 0 }, target, UI.Margin(UI.Btn("浏览", BrowseTarget), 8)));
            }
        }
        private void BrowseTarget()
        {
            if (Type == "folder")
            {
                using (var d = new Forms.FolderBrowserDialog { Description = "选择要打开的文件夹", ShowNewFolderButton = false })
                    if (d.ShowDialog(new FormsOwner(this)) == Forms.DialogResult.OK) { target.Text = d.SelectedPath; Suggest(new DirectoryInfo(target.Text).Name); }
                return;
            }
            var pick = new OpenFileDialog { Filter = Type == "app" ? "应用和快捷方式|*.exe;*.lnk" : "所有文件|*.*", DereferenceLinks = false };
            if (pick.ShowDialog(this) == true) { target.Text = pick.FileName; Suggest(IOPath.GetFileNameWithoutExtension(target.Text)); }
        }
        private void BrowseWorkDir()
        {
            using (var d = new Forms.FolderBrowserDialog { Description = "选择工作目录", ShowNewFolderButton = false })
                if (d.ShowDialog(new FormsOwner(this)) == Forms.DialogResult.OK) workDirBox.Text = d.SelectedPath;
        }
        private void BrowseIcon()
        {
            var pick = new OpenFileDialog { Filter = "图标、图片或应用|*.ico;*.png;*.jpg;*.jpeg;*.exe;*.lnk", DereferenceLinks = false };
            if (pick.ShowDialog(this) == true) icon.Text = pick.FileName;
        }
        private void Save()
        {
            if (!lib.HasUsablePrefix(Selected)) { Warn("请先在分类设置中录入唯一的分类前缀。"); return; }
            string error = Rules.CheckCode(lib.Entries, item.Id, seq.Code, seq.Prefix);
            if (name.Text.Trim() == "") { Warn("请填写战备名称。"); return; }
            if (error != null) { Warn(error); return; }
            item.Group = Selected.Id; item.Name = name.Text.Trim();
            item.Kind = Type; item.Code = seq.Code; item.Note = note.Text.Trim(); item.IconPath = icon.Text.Trim().Trim('"');
            if (Type == "system") item.Target = Rules.Commands[system.SelectedIndex];
            else if (Type == "keys") item.Target = capture.Value;
            else if (Type == "combo") item.Target = Rules.FormatComboSteps(comboSteps);
            else item.Target = target.Text.Trim().Trim('"');

            item.Arguments = Type == "app" ? argsBox.Text.Trim() : "";
            item.WorkingDir = (Type == "app" || Type == "script") ? workDirBox.Text.Trim().Trim('"') : "";
            item.NewInstance = Type == "app" ? newInstanceBox.IsChecked == true : Type == "folder" && folderNewInstanceBox.IsChecked == true;
            item.ScriptShell = Type == "script" ? Rules.ScriptShells[Math.Max(0, shellCombo.SelectedIndex)] : "powershell";
            item.Silent = Type == "script" ? silentBox.IsChecked == true : true;

            error = Actions.ValidateTarget(item, lib);
            if (error != null) { Warn(error); return; }
            if (item.IconPath != "" && !File.Exists(item.IconPath)) { Warn("找不到这个图标文件。"); return; }
            if (!lib.Entries.Contains(item)) lib.Entries.Add(item);
            Accept();
        }
        private sealed class FormsOwner : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public FormsOwner(Window window) { Handle = new System.Windows.Interop.WindowInteropHelper(window).Handle; }
        }
    }

    internal sealed class GroupEditor : Sheet
    {
        private readonly Library lib;
        internal readonly Category Group;
        private readonly TextBox name = new TextBox { MaxLength = 22 };
        private readonly SequenceBox seq;
        private readonly StackPanel palette = UI.H();
        private readonly ContentControl preview = new ContentControl();
        private string color;
        internal GroupEditor(Library library, Category group) : base(group == null ? "添加分类" : "编辑分类", 464, 492)
        {
            GlassPalette p = UI.Palette;
            lib = library;
            Group = group ?? new Category { Color = UI.CategoryPalette[library.Groups.Count % UI.CategoryPalette.Length] };
            string dirMode = lib.Settings != null ? Rules.NormalizeDirectionKeys(lib.Settings.DirectionKeys) : "wasd";
            seq = new SequenceBox(7, true, dirMode);
            name.Text = Group.Name;
            color = Group.Color;
            seq.Suffix = Group.Prefix;
            name.TextChanged += delegate { UpdatePreview(); };
            seq.Changed += delegate {
                message.Text = seq.Code == "" ? "" : Rules.CheckPrefix(lib.Groups, Group.Id, seq.Code) ?? "";
                UpdatePreview();
            };
            seq.Update();
            Paint();
            UpdatePreview();

            string keyName = dirMode == "arrows" ? "方向键" : dirMode == "both" ? "WASD 或方向键" : "WASD";
            Add(
                UI.Margin(preview, 0, 2, 0, 4),
                UI.Margin(UI.Divider(p.BorderSoft), 0, 12, 0, 6),
                Label("分类名称", name),
                Label("分类颜色", palette, 12, 6),
                Label("固定分类前缀（必填）", seq, 12, 6),
                UI.Margin(UI.Wrap("输入前缀后自动展开此分类，用 " + keyName + " 录入 1～7 个方向。修改前缀会同步更新本组指令。", 11.5, p.InkMuted), 0, 12)
            );

            Button del = null;
            if (group != null)
            {
                del = UI.Btn(UI.H(UI.Glyph("trash", 13, p.InkRed, 1.6), UI.Margin(UI.T("删除分类", 12.5, p.InkRed), 6)), delegate {
                    if (lib.Groups.Count == 1) { Warn("至少保留一个分类。"); return; }
                    if (lib.Entries.Any(e => e.Group == group.Id)) { Warn("请先将此分类下的战备移至其他分类或删除。"); return; }
                    var prompt = new ConfirmSheet("删除分类", "确定删除「" + Group.Name + "」吗？", "删除") { Owner = this };
                    if (prompt.ShowDialog() == true) { lib.Groups.Remove(group); Accept(); }
                }, "bare");
                del.HorizontalAlignment = HorizontalAlignment.Left;
            }
            Footer("保存分类", Save, del);
        }
        private void UpdatePreview(bool pulse = false)
        {
            GlassPalette p = UI.Palette;
            string display = String.IsNullOrWhiteSpace(name.Text) ? "新分类预览" : name.Text.Trim();
            var dot = UI.Dot(color, 7);
            FrameworkElement keys = seq.Code.Length > 0
                ? (FrameworkElement)new Viewbox { Child = UI.Sequence(seq.Code, seq.Code.Length, 20), MaxWidth = 148, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Center }
                : UI.T("未录入前缀", 11.5, p.InkMuted);
            var line = UI.Row(new double[] { 0, -1, 0 }, dot, UI.Margin(UI.T(display, 13.5, p.InkText, true), 10, 0, 8), keys);
            var card = UI.BoxBrush(UI.Margin(line, 14, 11, 12, 11), UI.B(p.SurfaceSubtle), 8, UI.B(p.BorderHairline));
            preview.Content = card;
            if (pulse) UI.Pop(dot, 0.72, 120);
        }
        private void Paint(bool animateActive = false)
        {
            GlassPalette p = UI.Palette;
            palette.Children.Clear();
            foreach (string hex in UI.CategoryPalette)
            {
                bool active = String.Equals(color, hex, StringComparison.OrdinalIgnoreCase);
                var inner = UI.Box(null, hex, 10);
                inner.Width = inner.Height = 18;
                var ring = UI.BoxBrush(inner, Brushes.Transparent, 14, active ? UI.B(p.BorderFocus) : Brushes.Transparent);
                ring.BorderThickness = new Thickness(active ? 1.5 : 0);
                ring.Padding = new Thickness(3);
                ring.Width = ring.Height = 28;
                if (active && animateActive) UI.Pop(ring, 0.84, 130);
                var picked = hex;
                var b = UI.Btn(ring, delegate { color = picked; Paint(true); UpdatePreview(true); }, "bare");
                b.Width = 30;
                b.Height = 30;
                palette.Children.Add(UI.Margin(b, 0, 0, 7));
            }
        }
        private void Save()
        {
            string next = name.Text.Trim();
            if (next == "" || lib.Groups.Any(g => g.Id != Group.Id && String.Equals(g.Name, next, StringComparison.CurrentCultureIgnoreCase)))
                { Warn("请填写未使用的分类名称。"); return; }
            string problem = Rules.CheckPrefix(lib.Groups, Group.Id, seq.Code);
            if (problem != null) { Warn(problem); return; }
            if (!lib.Groups.Contains(Group)) lib.Groups.Add(Group);
            string error = lib.ChangePrefix(Group.Id, seq.Code);
            if (error != null) { Warn(error); return; }
            Group.Name = next; Group.Color = color; Accept();
        }
    }
}
