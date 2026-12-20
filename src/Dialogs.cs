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
        protected TextBlock message = UI.Wrap("", 12, UI.Red);
        protected Button confirm;
        private readonly StackPanel content = UI.V();
        private readonly Grid buttons = new Grid();
        internal Sheet(string title, double width, double height, string beamColor = UI.Gold)
        {
            UI.WindowBase(this, title, width, height, false);
            ShowInTaskbar = false;

            var beam = new Border {
                Height = 2,
                Background = UI.Beam(beamColor),
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };

            var closeBtn = UI.IconBtn("close", "关闭", Close, 15, UI.Sub);
            closeBtn.Tag = "close";
            closeBtn.Width = 34;
            closeBtn.Height = 32;

            var titleRow = UI.Margin(UI.Row(new double[] { -1, 0 }, UI.T(title, 17, UI.Text, true), closeBtn), 24, 0, 14);
            var headerGrid = new Grid { Background = UI.B(UI.Sidebar) };
            headerGrid.Children.Add(titleRow);
            headerGrid.Children.Add(beam);
            UI.Drag(headerGrid, this);

            var msgStyle = new Style(typeof(TextBlock));
            msgStyle.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, 0, 10)));
            var emptyTrigger = new Trigger { Property = TextBlock.TextProperty, Value = "" };
            emptyTrigger.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
            msgStyle.Triggers.Add(emptyTrigger);
            message.Style = msgStyle;

            var footerInner = UI.Rows(new double[] { 0, 0 }, message, buttons);
            var footerBar = UI.Box(UI.Margin(footerInner, 24, 13, 24, 15), UI.Base, 0);

            Content = UI.Box(UI.Rows(new double[] { 54, 1, -1, 1, 0 },
                headerGrid,
                UI.Divider(UI.Line),
                UI.Scroll(UI.Margin(content, 24, 12, 24, 12)),
                UI.Divider(UI.Line),
                footerBar), UI.Panel, 0, UI.LineStrong);

            UI.RevealOnRender(this, content, 6, 155);
            KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        }
        protected void Warn(string text)
        {
            message.Text = text ?? "";
            if (!String.IsNullOrEmpty(text)) UI.Shake(message, 4.5, 140);
        }
        protected void Add(params UIElement[] items) { foreach (var item in items) content.Children.Add(item); }
        protected void Footer(string save, Action click, FrameworkElement left = null, bool danger = false, bool showCancel = true, bool primary = true)
        {
            string style = danger ? "danger" : primary ? "primary" : "normal";
            confirm = UI.Btn(save, click, style);
            confirm.MinWidth = 96;
            confirm.IsDefault = !danger;
            if (showCancel)
            {
                var cancel = UI.Btn("取消", Close, "normal");
                cancel.MinWidth = 76;
                buttons.Children.Add(UI.Row(new double[] { -1, 0, 0 }, left, UI.Margin(cancel, 0, 0, 10), confirm));
            }
            else
            {
                buttons.Children.Add(UI.Row(new double[] { -1, 0 }, left, confirm));
            }
        }
        protected void Accept() { DialogResult = true; }
        protected static TextBlock SectionTitle(string text, double top = 0, double bottom = 8)
        {
            return UI.Margin(UI.T(text, 12, UI.Gold, true), 0, top, 0, bottom);
        }
        protected static FrameworkElement Label(string text, FrameworkElement child, double top = 8, double bottom = 5)
        {
            AutomationProperties.SetName(child, text);
            var seq = child as SequenceBox;
            if (seq != null) seq.SetAccessibleName(text);
            return UI.V(UI.Margin(UI.T(text, 12, UI.Sub, true), 0, top, 0, bottom), child);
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
        internal ConfirmSheet(string title, string body, string action) : base(title, 424, 232, UI.Red)
        {
            var badge = UI.BoxBrush(UI.Glyph("warn", 20, UI.Red, 1.9), UI.Alpha(UI.Red, 28), 20, UI.Alpha(UI.Red, 76));
            badge.Width = badge.Height = 40;
            badge.VerticalAlignment = VerticalAlignment.Top;
            Add(UI.Margin(UI.Row(new double[] { 40, -1 }, badge, UI.Margin(UI.Wrap(body, 13.5, UI.Text), 14, 2, 0, 0)), 0, 12));
            Footer(action, Accept, null, true);
        }
    }

    internal sealed class NoticeSheet : Sheet
    {
        internal NoticeSheet(string title, string body, string action = "知道了", bool warning = true)
            : base(title, 440, 236, warning ? UI.Amber : UI.Gold)
        {
            string tone = warning ? UI.Amber : UI.Gold;
            var badge = UI.BoxBrush(UI.Glyph(warning ? "warn" : "info", 20, tone, 1.9), UI.Alpha(tone, 28), 20, UI.Alpha(tone, 76));
            badge.Width = badge.Height = 40;
            badge.VerticalAlignment = VerticalAlignment.Top;
            Add(UI.Margin(UI.Row(new double[] { 40, -1 }, badge, UI.Margin(UI.Wrap(body, 13.5, UI.Text), 14, 2, 0, 0)), 0, 12));
            Footer(action, Accept, null, false, false, true);
        }
    }

    internal sealed class SequenceBox : Grid
    {
        private readonly Border ring, pad, counterBox;
        private readonly StackPanel slots = UI.H();
        private readonly TextBlock prompt = UI.T("", 11.5, UI.Muted);
        private readonly TextBlock count = UI.Mono("", 11, UI.Sub, true);
        private readonly int max;
        private readonly bool prefixStyle;
        internal string Prefix = "";
        internal string Suffix = "";
        internal event Action Changed;
        internal string Code { get { return Prefix + Suffix; } }
        internal void SetAccessibleName(string name) { AutomationProperties.SetName(pad, name); }
        internal SequenceBox(int limit, bool prefixStyle = false)
        {
            max = limit;
            this.prefixStyle = prefixStyle;
            pad = UI.Box(null, UI.Input, 7, UI.LineStrong);
            pad.Focusable = true;
            pad.Height = 48;
            pad.Cursor = Cursors.IBeam;

            ring = new Border {
                BorderBrush = UI.B(UI.Gold),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(8.5),
                Margin = new Thickness(-1.5),
                Opacity = 0,
                IsHitTestVisible = false
            };

            counterBox = UI.Box(UI.Margin(count, 7, 2, 7, 2), "#171A1F", 5, UI.Line);
            counterBox.VerticalAlignment = VerticalAlignment.Center;

            prompt.Margin = new Thickness(8, 0, 8, 0);
            prompt.HorizontalAlignment = HorizontalAlignment.Right;

            var slotsView = new Viewbox {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = slots
            };

            pad.Child = UI.Margin(UI.Row(new double[] { -1, 0, 0 }, slotsView, prompt, UI.Margin(counterBox, 6, 0, 0)), 10, 0, 10);

            var padHost = new Grid();
            padHost.Children.Add(ring);
            padHost.Children.Add(pad);

            pad.MouseLeftButtonDown += delegate { pad.Focus(); };
            pad.MouseEnter += delegate { if (!pad.IsKeyboardFocused && Code.Length <= max) pad.BorderBrush = UI.B(UI.ControlEdge); };
            pad.MouseLeave += delegate { if (!pad.IsKeyboardFocused && Code.Length <= max) pad.BorderBrush = UI.B(UI.LineStrong); };
            pad.GotKeyboardFocus += delegate {
                pad.BorderBrush = UI.B(Code.Length > max ? UI.Red : UI.Gold);
                pad.Background = UI.B("#111316");
                UI.FadeTo(ring, 0.42, 130);
                Update();
            };
            pad.LostKeyboardFocus += delegate {
                pad.BorderBrush = UI.B(Code.Length > max ? UI.Red : UI.LineStrong);
                pad.Background = UI.B(UI.Input);
                UI.FadeTo(ring, 0, 130);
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
                char dir = Keys.Direction(KeyInterop.VirtualKeyFromKey(k));
                if (dir != '\0')
                {
                    if (Code.Length < max) { Suffix += dir; Update(true); }
                    else UI.Shake(pad, 3.5, 110);
                    return;
                }
                UI.Shake(pad, 3, 100);
            };

            var clear = UI.IconBtn("reset", "清空录入", null, 16);
            clear.Click += delegate { UI.Pop(clear, 0.82, 120); Suffix = ""; pad.Focus(); Update(); };
            clear.Width = 34;
            clear.Height = 34;

            Children.Add(UI.Row(new double[] { -1, 0 }, padHost, UI.Margin(clear, 7)));
            Update();
        }
        internal void Update(bool animateLast = false)
        {
            bool focused = pad.IsKeyboardFocused;
            string current = Code;
            bool overflow = current.Length > max;
            slots.Children.Clear();

            const double capSize = 26;
            const double gap = 4.5;

            for (int i = 0; i < Prefix.Length; i++)
            {
                var cap = UI.Keycap(Prefix[i], KeycapState.Prefix, capSize);
                bool hasNext = i < Prefix.Length - 1 || Suffix.Length > 0 || Prefix.Length < max;
                slots.Children.Add(UI.Margin(cap, 0, 0, hasNext ? gap : 0));
            }

            if (Prefix.Length > 0)
            {
                var sep = new Border {
                    Width = 1,
                    Height = 18,
                    Background = UI.B(UI.LineStrong),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(1, 0, gap + 1, 0)
                };
                slots.Children.Add(sep);
            }

            for (int i = 0; i < Suffix.Length; i++)
            {
                var cap = UI.Keycap(Suffix[i], prefixStyle ? KeycapState.Prefix : KeycapState.Idle, capSize);
                if (animateLast && i == Suffix.Length - 1) UI.Pop(cap, 0.80, 115);
                bool hasNext = Prefix.Length + i < current.Length - 1 || Prefix.Length + i < max - 1;
                slots.Children.Add(UI.Margin(cap, 0, 0, hasNext ? gap : 0));
            }

            for (int i = current.Length; i < max; i++)
            {
                bool isCursor = focused && i == current.Length;
                var slot = new Rectangle {
                    Width = capSize,
                    Height = capSize,
                    RadiusX = 4.5,
                    RadiusY = 4.5,
                    Stroke = isCursor ? UI.Alpha(UI.Gold, 165) : UI.B(focused ? "#2E3C52" : "#2A3038"),
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 2.5, 2.5 },
                    Fill = UI.B(isCursor ? "#131B26" : "#0F1216"),
                    VerticalAlignment = VerticalAlignment.Center,
                    SnapsToDevicePixels = true
                };
                slots.Children.Add(UI.Margin(slot, 0, 0, i < max - 1 ? gap : 0));
            }

            if (Suffix == "")
            {
                prompt.Text = focused ? (max >= 8 ? "按 WASD 录入 · 退格撤回" : "按 WASD") : "点击录入";
                prompt.Foreground = UI.B(focused ? UI.Gold : UI.Muted);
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
                count.Foreground = UI.B(UI.Red);
                counterBox.BorderBrush = UI.Alpha(UI.Red, 150);
                counterBox.Background = UI.Alpha(UI.Red, 28);
                pad.BorderBrush = UI.B(UI.Red);
            }
            else
            {
                count.Foreground = UI.B(focused && current.Length > 0 ? UI.Gold : UI.Sub);
                counterBox.BorderBrush = UI.B(focused && current.Length > 0 ? "#3B5274" : UI.Line);
                counterBox.Background = UI.B(focused && current.Length > 0 ? "#17202E" : "#171A1F");
                pad.BorderBrush = UI.B(focused ? UI.Gold : (pad.IsMouseOver ? UI.ControlEdge : UI.LineStrong));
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
        private int waiting;
        internal KeyCapture(bool trigger)
        {
            SetResourceReference(StyleProperty, typeof(TextBox));
            triggerMode = trigger;
            IsReadOnly = true;
            IsReadOnlyCaretVisible = false;
            InputMethod.SetIsInputMethodEnabled(this, false);
            GotKeyboardFocus += delegate { Text = "请按下按键或组合键…"; waiting = 0; };
            LostKeyboardFocus += delegate { waiting = 0; RenderValue(); };
            PreviewKeyDown += OnDown;
            PreviewKeyUp += OnUp;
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
            if (triggerMode && !Keys.ValidTrigger(key)) { Trigger = 0; Value = ""; Text = "请避开 W、A、S、D 和 Esc"; return; }
            if (key < 8 || key >= 255) return;
            Set(key, Desktop.Modifiers());
        }
        private void OnUp(object sender, KeyEventArgs e)
        {
            int key = Vk(e);
            if (triggerMode && waiting == key && Keys.ValidTrigger(key))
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
        private readonly Library lib;
        private readonly Entry item;
        private readonly TextBox name = new TextBox { MaxLength = 48 }, note = new TextBox { MaxLength = 160 }, target = new TextBox(), icon = new TextBox();
        private readonly SequenceBox seq = new SequenceBox(8);
        private readonly ComboBox kind, category, system;
        private readonly KeyCapture capture = new KeyCapture(false);
        private readonly StackPanel targetSlot = UI.V();
        private readonly TextBlock targetLabel = UI.T("", 12, UI.Sub, true);
        private readonly Border hintDot = UI.Dot(UI.Sub, 6);
        private readonly TextBlock hint = UI.T("", 12, UI.Sub);
        private readonly ContentControl iconPreview = new ContentControl { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly WrapPanel suggestItems = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock suggestStatus = UI.Wrap("", 11.5, UI.Sub);
        private readonly TextBlock suggestPage = UI.Mono("", 11, "#7F9CA3", true);
        private readonly Border suggestPanel;
        private readonly Button suggestToggle, suggestMore;
        private readonly Dictionary<string, string> targetDrafts = new Dictionary<string, string>(StringComparer.Ordinal);
        private string activeKind;
        private TextBlock suggestToggleLabel;
        private FrameworkElement suggestToggleChevron;
        private List<string> suggestions = new List<string>();
        private int suggestOffset;
        private string suggestedForCode;
        private bool suggestOpen, applyingSuggestion;
        private bool changedName, updatingName, ready;
        private const double CollapsedHeight = 662;
        internal Entry Result { get { return item; } }
        private Category Selected { get { return lib.Groups[category.SelectedIndex]; } }
        private string Type { get { return Rules.Kinds[kind.SelectedIndex]; } }
        internal Editor(Library library, string group, Entry existing = null, FoundApp found = null) :
            base(existing == null ? "添加战备" : "编辑战备", 576, CollapsedHeight)
        {
            lib = library;
            item = existing ?? new Entry { Group = group ?? lib.Groups[0].Id };
            if (found != null)
            {
                item.Name = found.Name;
                item.Target = found.Path;
                if (!String.IsNullOrEmpty(found.Kind) && Rules.Kinds.Contains(found.Kind))
                    item.Kind = found.Kind;
            }
            name.Text = item.Name; note.Text = item.Note; icon.Text = item.IconPath;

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
            else if (item.Kind != "system")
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
            };
            system.SelectionChanged += delegate { Suggest(Rules.CommandNames[system.SelectedIndex]); RefreshIcon(); };
            capture.Recorded += delegate { Suggest(Desktop.ChordName(capture.Value)); RefreshIcon(); };
            target.TextChanged += delegate { if (IsTextTargetKind(activeKind)) targetDrafts[activeKind] = target.Text; RefreshIcon(); };
            icon.TextChanged += delegate { RefreshIcon(); };

            seq.Prefix = Selected.Prefix;
            seq.Suffix = item.Code.Length >= seq.Prefix.Length ? item.Code.Substring(seq.Prefix.Length) : "";
            seq.Changed += Check;

            // Compact identity header: clickable 44x44 live icon preview + Name + Category
            var iconBtn = UI.Btn(iconPreview, BrowseIcon, "bare");
            iconBtn.Width = 44;
            iconBtn.Height = 44;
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

            var identityRow = UI.Row(new double[] { 44, -1 },
                iconBtn,
                UI.Margin(Pair(Label("战备名称", name, 0, 5), Label("所属分类", category, 0, 5)), 12));

            // Middle highlighted Direction Sequence section
            suggestToggle = BuildSuggestToggle();
            var seqHeader = UI.Margin(UI.Row(new double[] { -1, 0 }, SectionTitle("方向指令", 0, 0), suggestToggle), 0, 0, 0, 7);
            hint.TextWrapping = TextWrapping.Wrap;
            hintDot.VerticalAlignment = VerticalAlignment.Top;
            hintDot.Margin = new Thickness(0, 5, 0, 0);
            var hintRow = UI.Margin(UI.Row(new double[] { 13, -1 }, hintDot, hint), 2, 7, 0, 0);
            suggestPanel = BuildSuggestPanel(out suggestMore);

            // Optional icon path row
            var reset = UI.IconBtn("reset", "使用默认图标", delegate { icon.Clear(); }, 15);
            var iconRow = UI.Row(new double[] { -1, 0, 0 }, icon, UI.Margin(UI.Btn("浏览", BrowseIcon), 8), UI.Margin(reset, 4));

            Add(
                identityRow,
                UI.Margin(UI.Divider(UI.Line), 0, 10, 0, 8),
                seqHeader,
                seq,
                hintRow,
                suggestPanel,
                UI.Margin(UI.Divider(UI.Line), 0, 10, 0, 8),
                SectionTitle("目标配置", 0, 2),
                Label("操作类型", kind, 4, 5),
                UI.Margin(targetLabel, 0, 9, 0, 5),
                targetSlot,
                UI.Margin(UI.Divider(UI.Line), 0, 10, 0, 8),
                SectionTitle("可选信息", 0, 2),
                Label("描述（可选）", note, 4, 5),
                Label("自定义图标（可选）", iconRow, 9, 5)
            );

            Footer("保存战备", Save);
            RefreshType();
            RefreshIcon();
            seq.Update();
            ready = true;
        }
        private static bool IsTextTargetKind(string k)
        {
            return k == "app" || k == "file" || k == "folder" || k == "web";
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
                Target = Type == "system" ? Rules.Commands[system.SelectedIndex] : Type == "keys" ? capture.Value : target.Text.Trim().Trim('"'),
                IconPath = icon.Text.Trim().Trim('"')
            };
            var visual = UI.EntryIcon(preview, 44);
            iconPreview.Content = visual;
            if (ready) UI.Pop(visual, 0.86, 130);
        }
        private Button BuildSuggestToggle()
        {
            suggestToggleLabel = UI.T("推荐指令", 11.5, "#A8C6ED", true);
            suggestToggleChevron = UI.Glyph("chevron", 10.5, "#8FB4E6", 2.0);
            suggestToggleChevron.RenderTransformOrigin = new Point(0.5, 0.5);
            suggestToggleChevron.RenderTransform = new RotateTransform(90);
            var btn = UI.Btn(UI.H(suggestToggleLabel, UI.Margin(suggestToggleChevron, 5, 0, 0, 0)), ToggleSuggestions, "suggest-toggle");
            btn.Height = 25;
            btn.Padding = new Thickness(10, 0, 8, 0);
            btn.ToolTip = "按需展开当前分类的可用后缀推荐";
            AutomationProperties.SetName(btn, "推荐指令");
            btn.MouseEnter += delegate { UpdateSuggestToggleVisual(btn, true); };
            btn.MouseLeave += delegate { UpdateSuggestToggleVisual(btn, false); };
            UpdateSuggestToggleVisual(btn, false);
            return btn;
        }
        private void UpdateSuggestToggleVisual(Button btn, bool hovered)
        {
            if (suggestOpen)
            {
                btn.Background = UI.Alpha(UI.Mint, hovered ? (byte)40 : (byte)28);
                btn.BorderBrush = UI.Alpha(UI.Mint, hovered ? (byte)138 : (byte)102);
                suggestToggleLabel.Foreground = UI.B("#A5DEC6");
                suggestToggleChevron.RenderTransform = new RotateTransform(-90);
            }
            else
            {
                btn.Background = UI.Alpha(UI.Gold, hovered ? (byte)36 : (byte)24);
                btn.BorderBrush = UI.Alpha(UI.Gold, hovered ? (byte)122 : (byte)82);
                suggestToggleLabel.Foreground = UI.B("#A8C6ED");
                suggestToggleChevron.RenderTransform = new RotateTransform(90);
            }
        }
        private static Button BuildSuggestAction(string text, string color, bool bordered, Action click)
        {
            var label = UI.T(text, 11.5, color, true);
            var btn = UI.Btn(label, click, "suggest-action");
            btn.Height = 23;
            btn.Padding = new Thickness(8, 0, 8, 0);
            btn.Background = Brushes.Transparent;
            btn.BorderBrush = bordered ? UI.B("#2F4850") : Brushes.Transparent;
            btn.MouseEnter += delegate {
                btn.Background = UI.Alpha("#56A896", 24);
                btn.BorderBrush = bordered ? UI.B("#4E787F") : UI.B("#2F4850");
                label.Foreground = UI.B(UI.Text);
            };
            btn.MouseLeave += delegate {
                btn.Background = Brushes.Transparent;
                btn.BorderBrush = bordered ? UI.B("#2F4850") : Brushes.Transparent;
                label.Foreground = UI.B(color);
            };
            AutomationProperties.SetName(btn, text);
            return btn;
        }
        private Border BuildSuggestPanel(out Button moreButton)
        {
            suggestStatus.LineHeight = 17;
            moreButton = BuildSuggestAction("换一组", "#94C8CE", true, NextSuggestionPage);
            var closeButton = BuildSuggestAction("收起", UI.Muted, false, CloseSuggestions);
            var header = UI.Row(new double[] { 0, 0, -1, 0, 0 },
                UI.T("推荐后缀", 11.5, "#8AB3B8", true),
                UI.Margin(suggestPage, 7, 0, 0, 0),
                null,
                UI.Margin(moreButton, 0, 0, 6, 0),
                closeButton);
            var body = UI.V(header, UI.Margin(suggestItems, 0, 7, 0, 0), UI.Margin(suggestStatus, 0, 6, 0, 0));
            var panel = UI.BoxBrush(UI.Margin(body, 11, 8, 11, 8), UI.B("#11181C"), 7, UI.B("#2B4148"));
            panel.Margin = new Thickness(0, 8, 0, 0);
            panel.Visibility = Visibility.Collapsed;
            return panel;
        }
        private Button BuildSuggestionChip(string suffix)
        {
            var caps = UI.H();
            for (int i = 0; i < suffix.Length; i++)
                caps.Children.Add(UI.Margin(UI.Keycap(suffix[i], KeycapState.Idle, 17), 0, 0, i == suffix.Length - 1 ? 0 : 2));
            var btn = UI.Btn(caps, delegate { ApplySuggestion(suffix); }, "suggestion");
            // The first click replaces this chip. Don't select its replacement on double-click.
            btn.PreviewMouseDoubleClick += delegate(object sender, MouseButtonEventArgs e) {
                if (e.ChangedButton == MouseButton.Left) e.Handled = true;
            };
            btn.Height = 29;
            btn.MinWidth = 44;
            btn.Padding = new Thickness(8, 0, 8, 0);
            btn.Margin = new Thickness(0, 0, 7, 6);
            btn.Background = UI.B("#162127");
            btn.BorderBrush = UI.B("#324E57");
            string arrows = Keys.Arrows(suffix);
            btn.ToolTip = arrows + "  ·  " + suffix + "\n点击填入后续方向";
            AutomationProperties.SetName(btn, "推荐后缀 " + arrows + " " + suffix);
            btn.MouseEnter += delegate { btn.Background = UI.B("#1C2C33"); btn.BorderBrush = UI.B("#56A896"); };
            btn.MouseLeave += delegate { btn.Background = UI.B("#162127"); if (!btn.IsKeyboardFocused) btn.BorderBrush = UI.B("#324E57"); };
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
                AdjustEditorHeight(true);
            }
        }
        private void CloseSuggestions()
        {
            suggestOpen = false;
            suggestOffset = 0;
            suggestPanel.Visibility = Visibility.Collapsed;
            UpdateSuggestToggleVisual(suggestToggle, suggestToggle.IsMouseOver);
            AdjustEditorHeight(false);
        }
        private void AdjustEditorHeight(bool expanded)
        {
            if (!IsLoaded) return;
            double maxH = SystemParameters.WorkArea.Height - 24;
            double targetH = expanded ? Math.Min(764, maxH) : Math.Min(CollapsedHeight, maxH);
            Height = targetH;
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
                suggestStatus.Foreground = UI.B(UI.Amber);
                inner.Margin = new Thickness(11, 8, 11, 8);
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
                suggestStatus.Foreground = UI.B(UI.Sub);
                inner.Margin = new Thickness(11, 8, 11, 8);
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
            inner.Margin = new Thickness(11, 8, 11, 2);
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
            string problem = Rules.CheckCode(lib.Entries, item.Id, seq.Code, seq.Prefix);
            string color = seq.Suffix == "" ? UI.Sub : problem == null ? UI.Mint : UI.Red;
            hint.Text = seq.Suffix == ""
                ? (seq.Prefix != "" ? "雾蓝色为固定分类前缀。只需录入展开后要按的方向。" : "请先为这个分类设置前缀。")
                : problem ?? "指令可用";
            hint.Foreground = UI.B(color);
            hintDot.Background = UI.B(color);
            message.Text = "";
            // Focus changes also fire Changed. Keep the button under the pointer alive.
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
        private void RefreshType()
        {
            targetSlot.Children.Clear();
            string type = Type;
            if (type == "system") { targetLabel.Text = "系统操作"; targetSlot.Children.Add(system); Suggest(Rules.CommandNames[system.SelectedIndex]); }
            else if (type == "keys") { targetLabel.Text = "要发送的快捷键"; capture.RenderValue(); targetSlot.Children.Add(capture); }
            else
            {
                targetLabel.Text = type == "web" ? "网址（https:// 或 http://）" : type == "app" ? "应用路径或快捷方式" : "目标路径";
                if (target.Parent != null) ((Panel)target.Parent).Children.Remove(target);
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
            item.Target = Type == "system" ? Rules.Commands[system.SelectedIndex] : Type == "keys" ? capture.Value : target.Text.Trim().Trim('"');
            error = Actions.ValidateTarget(item);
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
        private readonly SequenceBox seq = new SequenceBox(7, true);
        private readonly StackPanel palette = UI.H();
        private readonly ContentControl preview = new ContentControl();
        private string color;
        internal GroupEditor(Library library, Category group) : base(group == null ? "添加分类" : "编辑分类", 476, 512)
        {
            lib = library;
            Group = group ?? new Category { Color = UI.CategoryPalette[library.Groups.Count % UI.CategoryPalette.Length] };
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

            var noteRow = UI.Margin(UI.Row(new double[] { 2, -1 },
                new Border { Background = UI.B(UI.Gold), CornerRadius = new CornerRadius(1) },
                UI.Margin(UI.Wrap("输入前缀后自动展开此分类。用 WASD 录入 1～7 个方向。修改前缀会同步更新本组指令，保留后续方向。", 12, UI.Muted), 10, 0, 0, 0)), 0, 14);

            Add(
                UI.Margin(preview, 0, 2, 0, 4),
                UI.Margin(UI.Divider(UI.Line), 0, 12, 0, 6),
                Label("分类名称", name),
                Label("分类颜色", palette, 12, 6),
                Label("固定分类前缀（必填）", seq, 12, 6),
                noteRow
            );

            Button del = null;
            if (group != null)
            {
                del = UI.Btn(UI.H(UI.Glyph("trash", 14, UI.Red), UI.Margin(UI.T("删除分类", 13, UI.Red), 6)), delegate {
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
            string display = String.IsNullOrWhiteSpace(name.Text) ? "新分类预览" : name.Text.Trim();
            var bar = new Border { Width = 3, Height = 22, CornerRadius = new CornerRadius(1.5), Background = UI.B(color), VerticalAlignment = VerticalAlignment.Center };
            var badge = UI.BoxBrush(UI.Glyph("folder", 16, color, 1.95), UI.Alpha(color, 34), 7, UI.Alpha(color, 84));
            badge.Width = badge.Height = 30;
            FrameworkElement keys = seq.Code.Length > 0
                ? (FrameworkElement)new Viewbox { Child = UI.Sequence(seq.Code, seq.Code.Length, 22), MaxWidth = 148, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Center }
                : UI.T("未录入前缀", 11.5, UI.Muted);
            var line = UI.Row(new double[] { 9, 32, -1, 0 }, bar, badge, UI.Margin(UI.T(display, 14, UI.Text, true), 10, 0, 8), keys);
            var card = UI.BoxBrush(UI.Margin(line, 10, 10, 12, 10), UI.B("#121519"), 8, UI.Alpha(color, 76));
            preview.Content = card;
            if (pulse) { UI.Pop(badge, 0.84, 130); UI.GrowY(bar, 130); }
        }
        private void Paint(bool animateActive = false)
        {
            palette.Children.Clear();
            foreach (string hex in UI.CategoryPalette)
            {
                bool active = String.Equals(color, hex, StringComparison.OrdinalIgnoreCase);
                var inner = UI.Box(active ? UI.Glyph("check", 12, "#0D1117", 2.8) : null, hex, 12);
                inner.Width = inner.Height = 22;
                var ring = UI.BoxBrush(inner, Brushes.Transparent, 16, active ? UI.B(hex) : Brushes.Transparent);
                ring.BorderThickness = new Thickness(active ? 1.5 : 0);
                ring.Padding = new Thickness(2.5);
                ring.Width = ring.Height = 30;
                if (active && animateActive) UI.Pop(ring, 0.80, 140);
                var picked = hex;
                var b = UI.Btn(ring, delegate { color = picked; Paint(true); UpdatePreview(true); }, "bare");
                b.Width = 32;
                b.Height = 32;
                palette.Children.Add(UI.Margin(b, 0, 0, 8));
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
