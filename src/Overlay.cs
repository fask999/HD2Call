using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace HD2Call
{
    internal sealed class Overlay : Window
    {
        private readonly Border surface;
        private readonly TranslateTransform slide = new TranslateTransform();
        private readonly ScaleTransform pop = new ScaleTransform(1,1);
        private static readonly Dictionary<string,Brush> leaderBrushes = new Dictionary<string,Brush>();
        private int revision;
        private bool dismissing;
        private string openGroup;
        private string lastCode = "";
        private string lastAnchor = "top-left";
        private double lastProgress = 0.16;

        private sealed class ChamferedFrame : Grid
        {
            private readonly Path background;
            private readonly Path border;
            private readonly Grid clipHost;
            private double lastW = -1;
            private double lastH = -1;

            internal ChamferedFrame(UIElement content, string bgHex, string borderHex)
            {
                background = new Path { Fill = UI.B(bgHex), IsHitTestVisible = false };
                border = new Path {
                    Stroke = UI.B(borderHex),
                    StrokeThickness = 1,
                    IsHitTestVisible = false,
                    RenderTransform = new TranslateTransform(0.5, 0.5)
                };
                clipHost = new Grid { ClipToBounds = true };
                clipHost.Children.Add(content);
                Children.Add(background);
                Children.Add(clipHost);
                Children.Add(border);
            }

            protected override Size MeasureOverride(Size constraint)
            {
                clipHost.Measure(constraint);
                return clipHost.DesiredSize;
            }

            protected override Size ArrangeOverride(Size arrangeSize)
            {
                Rect full = new Rect(0, 0, arrangeSize.Width, arrangeSize.Height);
                clipHost.Arrange(full);
                background.Arrange(full);
                border.Arrange(full);
                if (arrangeSize.Width > 1 && arrangeSize.Height > 1 &&
                    (Math.Abs(arrangeSize.Width - lastW) > 0.01 || Math.Abs(arrangeSize.Height - lastH) > 0.01))
                {
                    lastW = arrangeSize.Width;
                    lastH = arrangeSize.Height;
                    Geometry outer = UI.ChamferedRect(arrangeSize.Width, arrangeSize.Height, 9, 9, 4);
                    background.Data = outer;
                    clipHost.Clip = outer;
                    // Inset by 0.5px perpendicularly so the 1 DIP stroke hugs the chamfered shell cleanly.
                    border.Data = UI.ChamferedRect(arrangeSize.Width - 1, arrangeSize.Height - 1, 8.71, 8.71, 3.5);
                }
                return arrangeSize;
            }
        }

        internal Overlay()
        {
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;
            Background=Brushes.Transparent;
            Topmost=true;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
            FontFamily=UI.Font;FontSize=13;UseLayoutRounding=true;SnapsToDevicePixels=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
            SizeToContent=SizeToContent.WidthAndHeight;
            var group=new TransformGroup();
            group.Children.Add(pop);
            group.Children.Add(slide);
            surface=new Border { RenderTransform=group, RenderTransformOrigin=new Point(0.05,0.05) };
            Content=surface;
            SourceInitialized+=delegate {Desktop.MakePassive(this);};
        }

        private static Brush DotLeaderBrush(string hex)
        {
            Brush brush;
            if (!leaderBrushes.TryGetValue(hex, out brush))
            {
                var group = new DrawingGroup();
                using (var dc = group.Open())
                    dc.DrawRectangle(UI.B(hex), null, new Rect(0, 0, 2, 1));
                var tiled = new DrawingBrush(group) {
                    TileMode = TileMode.Tile,
                    Viewport = new Rect(0, 0, 6, 1),
                    ViewportUnits = BrushMappingMode.Absolute,
                    Stretch = Stretch.None
                };
                tiled.Freeze();
                leaderBrushes[hex] = brush = tiled;
            }
            return brush;
        }

        private static double MeasureTextWidth(string text, double fontSize, bool bold)
        {
            if (String.IsNullOrEmpty(text)) return 0;
            var ft = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(UI.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
                fontSize,
                Brushes.White,
                1.0);
            return ft.WidthIncludingTrailingWhitespace;
        }

        private static FrameworkElement Badge(Category group, double size)
        {
            var icon = UI.BoxBrush(
                UI.Glyph("folder", size * .56, group.Color, 1.9),
                UI.Alpha(group.Color, 26),
                size * .22,
                UI.Alpha(group.Color, 68));
            icon.Width = icon.Height = size;
            icon.VerticalAlignment = VerticalAlignment.Center;
            return icon;
        }

        private static FrameworkElement Count(int count)
        {
            var badge = UI.Box(
                UI.Margin(UI.Mono(count.ToString(), 10.5, UI.Sub, true), 6, 1, 6, 1.5),
                "#1B1F24", 4, "#2C323A");
            badge.VerticalAlignment = VerticalAlignment.Center;
            return UI.Margin(badge, 8, 0, 0, 0);
        }

        private static Viewbox KeysPanel(string code, Func<int, KeycapState> stateAt, double size, double available, int popIndex = -1)
        {
            var box = new Viewbox {
                Child = UI.Sequence(code, stateAt, size, popIndex, false),
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                MaxWidth = available
            };
            AutomationProperties.SetName(box, Keys.Arrows(code));
            return box;
        }

        private static FrameworkElement Row(FrameworkElement icon, string label, FrameworkElement keys,
            double keysEstWidth, bool match, bool focused, bool confirm, bool launched, int count, double height,
            string accentHex, double width)
        {
            bool group = count >= 0;
            bool isBold = group || focused || confirm;
            double fontSize = group ? 14.5 : 13.5;
            string nameColor = launched ? "#FFFFFF" : (confirm || focused || group) ? UI.Text : "#CFD6E0";
            var name = UI.T(label, fontSize, nameColor, isBold);

            FrameworkElement tag = null;
            double tagEstWidth = 0;
            if (group)
            {
                tag = Count(count);
                tagEstWidth = 22 + count.ToString().Length * 7;
            }
            else if (launched)
            {
                tag = UI.Margin(UI.Glyph("check", 13.5, UI.Mint, 2.5), 7, 0, 0, 0);
                tagEstWidth = 21;
            }
            else if (confirm)
            {
                tag = UI.Margin(UI.Pill(UI.Margin(UI.T("就绪", 10, UI.GoldLight, true), 6, 1, 6, 1.5), UI.Gold, 44, 130, 4), 7, 0, 0, 0);
                tagEstWidth = 42;
            }

            double iconSize = group ? 32 : 26;
            double innerWidth = width - 21 - 2 - 4 - 8 - 10.5 - iconSize - 18 - keysEstWidth;
            double spare = innerWidth - MeasureTextWidth(label, fontSize, isBold) - tagEstWidth;
            bool showLeader = (focused || confirm) && spare >= 24;

            FrameworkElement nameArea;
            if (showLeader)
            {
                string leaderHex = launched ? "#2D5E4C" : confirm ? "#3D577B" : "#303742";
                var leader = new Border {
                    Height = 1,
                    Background = DotLeaderBrush(leaderHex),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 1, 2, 0),
                    IsHitTestVisible = false,
                    SnapsToDevicePixels = true
                };
                name.MaxWidth = Math.Max(20, innerWidth - tagEstWidth - 24);
                nameArea = tag != null
                    ? UI.Row(new double[] { 0, 0, -1 }, name, tag, leader)
                    : UI.Row(new double[] { 0, -1 }, name, leader);
            }
            else
            {
                nameArea = tag != null
                    ? UI.Row(new double[] { -1, 0 }, name, tag)
                    : (FrameworkElement)name;
                nameArea.HorizontalAlignment = tag != null ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            }

            bool highlightBar = confirm || focused;
            var bar = new Border {
                Width = confirm ? 3.5 : 3,
                Height = confirm ? 22 : group ? 20 : 17,
                CornerRadius = new CornerRadius(1.5),
                Background = launched ? UI.B(UI.Mint) : confirm ? UI.B(UI.GoldLight) : focused ? UI.B(accentHex) : Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, highlightBar ? 7 : 7.5, 0)
            };

            var line = UI.Row(new double[] { 10.5, iconSize, -1, 0 }, bar, icon, UI.Margin(nameArea, 10, 0, 8), keys);

            Brush bg = launched ? UI.Grad("#152F26", "#10231C")
                : confirm ? UI.Grad("#1B283A", "#141D2A")
                : focused ? UI.B("#171D26")
                : Brushes.Transparent;
            Brush border = launched ? UI.B(UI.Mint)
                : confirm ? UI.B(UI.Gold)
                : focused ? UI.B("#313B4A")
                : null;

            var row = UI.BoxBrush(UI.Margin(line, 4, 0, 8), bg, 6, border);
            row.Height = height - 2;
            row.Opacity = match ? 1 : 0.62;
            return UI.Margin(row, 0, 1, 0, 1);
        }

        private static double EstimateKeysWidth(int count, double size, double maxWidth)
        {
            if (count <= 0) return 0;
            double gap = size >= 24 ? 4.5 : 3;
            return Math.Min(maxWidth, count * size + (count - 1) * gap);
        }

        private static FrameworkElement CategoryRow(Library lib, Category g, string code, double width, double height, bool stepped)
        {
            bool enabled = lib.HasUsablePrefix(g);
            bool matches = enabled && g.Prefix.StartsWith(code, StringComparison.Ordinal);
            int popIdx = stepped && matches && code.Length > 0 ? code.Length - 1 : -1;
            double maxKeys = width * .52;
            FrameworkElement caps;
            double keysEst;
            if (enabled)
            {
                caps = KeysPanel(g.Prefix, delegate(int i) {
                    if (!matches) return KeycapState.Dimmed;
                    if (i < code.Length) return KeycapState.Typed;
                    if (i == code.Length && code.Length > 0) return KeycapState.Next;
                    return KeycapState.Idle;
                }, 28, maxKeys, popIdx);
                keysEst = EstimateKeysWidth(g.Prefix.Length, 28, maxKeys);
            }
            else
            {
                caps = UI.Margin(UI.Pill(UI.Margin(UI.T("需设置前缀", 11, UI.Red, true), 7, 2, 7, 2), UI.Red, 28, 74, 5), 0, 0, 4);
                keysEst = 76;
            }
            return Row(Badge(g, 32), g.Name, caps, keysEst, matches || !enabled, matches && code.Length > 0, false, false,
                lib.Entries.Count(e => e.Group == g.Id), height, g.Color, width);
        }

        private static FrameworkElement ActionRow(Entry entry, Category group, string code, double width, double height,
            bool stepped, bool launched)
        {
            bool matches = entry.Code.StartsWith(code, StringComparison.Ordinal);
            bool exact = entry.Code == code;
            string suffix = entry.Code.Substring(group.Prefix.Length);
            int typed = matches ? code.Length - group.Prefix.Length : 0;
            int popIdx = stepped && !launched && matches && typed > 0 ? typed - 1 : -1;
            double maxKeys = width * .54;
            var keys = KeysPanel(suffix, delegate(int i) {
                if (exact && launched) return KeycapState.Confirm;
                if (!matches) return KeycapState.Dimmed;
                if (i < typed) return KeycapState.Typed;
                if (i == typed) return KeycapState.Next;
                return KeycapState.Idle;
            }, 26, maxKeys, popIdx);
            if (launched && exact && stepped) UI.Pop(keys, 1.04, 120);
            double keysEst = EstimateKeysWidth(suffix.Length, 26, maxKeys);
            return Row(UI.EntryIcon(entry, 26), entry.Name, keys, keysEst, matches, matches && typed > 0, exact, launched && exact,
                -1, height, group.Color, width);
        }

        private static double ComputeProgress(Library lib, Category group, List<Category> groups, List<Entry> entries,
            string code, bool wrong, bool completed, bool launched)
        {
            if (wrong || launched || completed) return 1.0;
            if (group == null)
            {
                if (code.Length == 0) return 0.16;
                int maxPrefix = 1;
                foreach (var g in groups)
                {
                    if (lib.HasUsablePrefix(g) && g.Prefix.StartsWith(code, StringComparison.Ordinal) && g.Prefix.Length > maxPrefix)
                        maxPrefix = g.Prefix.Length;
                }
                return Math.Min(0.95, Math.Max(0.22, code.Length / (double)maxPrefix));
            }
            int typed = Math.Max(0, code.Length - group.Prefix.Length);
            if (typed == 0) return 0.18;
            int maxSuffix = 1;
            foreach (var e in entries)
            {
                if (e.Code.StartsWith(code, StringComparison.Ordinal))
                {
                    int sufLen = e.Code.Length - group.Prefix.Length;
                    if (sufLen > maxSuffix) maxSuffix = sufLen;
                }
            }
            return Math.Min(0.92, Math.Max(0.24, typed / (double)maxSuffix));
        }

        internal static FrameworkElement Layout(Library lib, string code, bool wrong, double roomW, double roomH, bool practice,
            bool stepped = false, bool animateBeam = false, bool launched = false, double prevProgress = -1)
        {
            Category group = lib.SelectedGroup(code);
            bool picking = group == null;
            var entries = picking ? null : lib.Entries.Where(e => e.Group == group.Id).ToList();
            var groups = lib.Groups;
            int total = picking ? groups.Count : entries.Count;
            double height = picking ? 50 : 42;
            int rows = Math.Max(1, (int)((roomH - 118) / height));
            int columns = Math.Max(1, Math.Min((total + rows - 1) / rows, (int)(roomW / 310)));
            int capacity = columns * rows;
            int perColumn = Math.Max(1, Math.Min(rows, (total + columns - 1) / columns));
            double width = Math.Min(356, Math.Floor((roomW - 2) / columns));
            Entry matched = picking ? null : entries.FirstOrDefault(e => e.Code == code);
            bool completed = matched != null;
            int matchingCount = picking
                ? groups.Count(g => lib.HasUsablePrefix(g) && g.Prefix.StartsWith(code, StringComparison.Ordinal))
                : entries.Count(e => e.Code.StartsWith(code, StringComparison.Ordinal));
            if (total > capacity)
            {
                if (picking) groups = groups.OrderByDescending(g => g.Prefix.StartsWith(code, StringComparison.Ordinal)).ToList();
                else entries = entries.OrderByDescending(e => e.Code == code).ThenByDescending(e => e.Code.StartsWith(code, StringComparison.Ordinal)).ToList();
            }

            var list = UI.H();
            for (int c = 0; c < columns; c++)
            {
                var part = UI.V();
                part.Width = width - 21;
                part.VerticalAlignment = VerticalAlignment.Top;
                for (int i = c * perColumn; i < Math.Min(total, (c + 1) * perColumn); i++)
                {
                    part.Children.Add(picking ? CategoryRow(lib, groups[i], code, width, height, stepped) :
                        ActionRow(entries[i], group, code, width, height, stepped, launched));
                }
                if (c > 0) list.Children.Add(new Border { Background = UI.B(UI.Line), Width = 1 });
                list.Children.Add(UI.Margin(part, 10, 0, 10));
            }
            if (total == 0)
            {
                list.Children.Clear();
                list.Children.Add(UI.Margin(UI.T("这个分类还没有战备", 13, UI.Sub), 20, 14, 20, 14));
            }

            string stripColor = wrong ? UI.Red : launched ? UI.Mint : picking ? UI.Gold : completed ? UI.GoldLight : group.Color;
            double progress = ComputeProgress(lib, group, groups, entries, code, wrong, completed, launched);
            var progressTrack = new Border {
                Height = 3,
                Background = UI.Alpha(stripColor, 46),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var progressFill = new Border {
                Height = 3,
                Background = UI.B(stripColor),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                RenderTransformOrigin = new Point(0, 0.5)
            };
            var fillScale = new ScaleTransform(progress, 1);
            progressFill.RenderTransform = fillScale;
            if (animateBeam || stepped)
            {
                double from = prevProgress >= 0 ? Math.Min(1, Math.Max(0, prevProgress)) : (wrong || launched ? 0.45 : 0.08);
                fillScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                    new DoubleAnimation(from, progress, TimeSpan.FromMilliseconds(150)) {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
            }
            var accentStrip = new Grid { Height = 3, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch };
            accentStrip.Children.Add(progressTrack);
            accentStrip.Children.Add(progressFill);

            FrameworkElement header;
            if (picking)
            {
                var brand = UI.H(new Image { Source = Mark.Logo(), Width = 22, Height = 22 }, UI.Margin(UI.T("HD2Call", 15, UI.Text, true), 9));
                var modeLabel = UI.T(practice ? "练习 · 选择分类" : "选择分类", 11.5, practice ? UI.Gold : UI.Sub, true);
                var tag = UI.Box(UI.Margin(modeLabel, 8, 3, 8, 3), practice ? "#17202E" : "#181C22", 4, practice ? "#3B5274" : "#2E3540");
                tag.VerticalAlignment = VerticalAlignment.Center;
                header = UI.Row(new double[] { -1, 0 }, brand, tag);
            }
            else
            {
                var title = UI.Row(new double[] { 28, -1, 0 }, Badge(group, 26), UI.Margin(UI.T(group.Name, 15, UI.Text, true), 10), Count(total));
                title.HorizontalAlignment = HorizontalAlignment.Left;
                header = UI.Row(new double[] { -1, 0 }, UI.Margin(title, 0, 0, 8),
                    KeysPanel(group.Prefix, delegate(int i) { return KeycapState.Prefix; }, 21, Math.Min(width * .45, 190)));
            }

            var headerBar = new Border {
                Child = UI.Margin(header, 16, 3, 16, 0),
                Background = UI.B(launched ? "#0F211B" : "#14171C")
            };
            var headerWrap = new Grid();
            headerWrap.Children.Add(headerBar);
            headerWrap.Children.Add(accentStrip);

            FrameworkElement footer;
            if (launched)
            {
                var confirmPrefix = UI.H(
                    UI.Glyph("check", 13.5, UI.Mint, 2.4),
                    UI.Margin(UI.T(practice ? "匹配成功 · " : "已呼叫 · ", 11.5, UI.Mint, true), 6));
                var targetName = UI.T(matched != null ? matched.Name : "", 11.5, "#FFFFFF", true);
                footer = UI.Row(new double[] { 0, -1 }, confirmPrefix, targetName);
            }
            else if (completed)
            {
                var lockLeft = UI.Row(new double[] { 0, -1 },
                    UI.H(UI.Dot(UI.GoldLight, 6), UI.Margin(UI.T("已锁定 · ", 11.5, UI.GoldLight, true), 6, 0, 0, 0)),
                    UI.T(matched != null ? matched.Name : "", 11.5, UI.Text, true));
                var firePill = UI.Pill(UI.Margin(UI.T("松开即发", 10.5, UI.GoldLight, true), 8, 2, 8, 2), UI.Gold, 44, 140, 4);
                footer = UI.Row(new double[] { -1, 0 }, UI.Margin(lockLeft, 0, 0, 8), firePill);
            }
            else
            {
                int typed = code.Length - (picking ? 0 : group.Prefix.Length);
                FrameworkElement rightHelp;
                if (wrong)
                    rightHelp = UI.H(UI.Dot(UI.Red, 6), UI.Margin(UI.T(picking ? "前缀不匹配 · 已重置" : "指令不匹配 · 重试当前分类", 11.5, UI.Red, true), 6));
                else if (total > capacity)
                    rightHelp = UI.T("另有 " + (total - capacity) + " 项，继续输入", 11.5, UI.Sub, true);
                else if (typed > 0)
                    rightHelp = UI.H(UI.Dot(UI.Gold, 5), UI.Margin(UI.T("剩余 " + matchingCount + " 项", 11.5, UI.Sub, true), 6));
                else
                    rightHelp = UI.Mono("W↑  A←  S↓  D→", 12, UI.Muted, false);

                var leftFooter = UI.H(UI.Glyph("keys", 15, UI.Muted), UI.Margin(UI.T("按其他键取消", 11.5, UI.Muted), 7));
                footer = UI.Row(new double[] { -1, 0 }, leftFooter, rightHelp);
            }

            var footerBar = new Border {
                Child = UI.Margin(footer, 16, 0, 16, 0),
                Background = UI.B(launched ? "#0B1A15" : "#0B0D10")
            };

            string dividerHex = launched ? "#21463A" : completed ? "#2C3E57" : UI.Line;
            string borderHex = wrong ? "#E0DC7375" : launched ? "#E056C296" : completed ? "#E07CA5DE" : "#C8363E4A";
            var inner = UI.Rows(new double[] { 52, 1, 0, 1, 40 },
                headerWrap, UI.Divider(dividerHex), UI.Margin(list, 0, 8, 0, 8), UI.Divider(dividerHex), footerBar);
            var frame = new ChamferedFrame(inner, "#F60E1013", borderHex) {
                Width = columns * width + 2
            };
            return frame;
        }

        private static void ComputeOverlayPlacement(Desktop.Rect bounds, double scaleX, double scaleY,
            double hudW, double hudH, string anchor, out int x, out int y, out Point origin)
        {
            int mx = (int)Math.Round(18 * scaleX);
            int my = (int)Math.Round(18 * scaleY);
            int pw = (int)Math.Ceiling(hudW * scaleX);
            int ph = (int)Math.Ceiling(hudH * scaleY);
            int bw = bounds.R - bounds.L;
            int bh = bounds.B - bounds.T;

            if (anchor == "top-center")
            {
                x = bounds.L + (bw - pw) / 2;
                y = bounds.T + my;
                origin = new Point(0.5, 0.05);
            }
            else if (anchor == "top-right")
            {
                x = bounds.R - pw - mx;
                y = bounds.T + my;
                origin = new Point(0.95, 0.05);
            }
            else if (anchor == "bottom-left")
            {
                x = bounds.L + mx;
                y = bounds.B - ph - my;
                origin = new Point(0.05, 0.95);
            }
            else if (anchor == "bottom-right")
            {
                x = bounds.R - pw - mx;
                y = bounds.B - ph - my;
                origin = new Point(0.95, 0.95);
            }
            else
            {
                x = bounds.L + mx;
                y = bounds.T + my;
                origin = new Point(0.05, 0.05);
            }

            if (x > bounds.R - pw) x = bounds.R - pw;
            if (x < bounds.L) x = bounds.L;
            if (y > bounds.B - ph) y = bounds.B - ph;
            if (y < bounds.T) y = bounds.T;
        }

        private void ResolveScale(IntPtr handle, Desktop.Rect bounds, out double scaleX, out double scaleY)
        {
            if (Desktop.TryMonitorDpi(bounds, out scaleX, out scaleY)) return;
            var source = HwndSource.FromHwnd(handle);
            if (source != null && source.CompositionTarget != null)
            {
                var scale = source.CompositionTarget.TransformToDevice;
                scaleX = scale.M11;
                scaleY = scale.M22;
            }
            else
            {
                scaleX = 1.0;
                scaleY = 1.0;
            }
        }

        internal void Present(Library lib, string code, bool wrong, bool practice)
        {
            PresentAt(lib, code, wrong, practice, Desktop.Monitor().Work);
        }

        internal void PresentAt(Library lib, string code, bool wrong, bool practice, Desktop.Rect bounds)
        {
            ++revision;
            IntPtr handle = new WindowInteropHelper(this).EnsureHandle();
            double scaleX, scaleY;
            ResolveScale(handle, bounds, out scaleX, out scaleY);
            double w = (bounds.R - bounds.L) / scaleX - 36;
            double h = (bounds.B - bounds.T) / scaleY - 36;
            bool show = !IsVisible || dismissing;
            dismissing = false;
            var selected = lib.SelectedGroup(code);
            string next = selected == null ? null : selected.Id;
            bool allowAnim = lib.Settings.Animation != "none";
            bool stepped = allowAnim && !show && !wrong && code.Length > lastCode.Length;
            bool expanded = allowAnim && !show && next != null && next != openGroup;
            string anchor = Rules.NormalizeOverlayPosition(lib.Settings.OverlayPosition);
            lastAnchor = anchor;
            double prevProg = show ? 0 : lastProgress;
            var view = Layout(lib, code, wrong, w, h, practice, stepped, allowAnim && (show || expanded), false, prevProg);
            var entriesForProg = selected == null ? null : lib.Entries.Where(e => e.Group == selected.Id).ToList();
            bool exact = selected != null && entriesForProg.Any(e => e.Code == code);
            lastProgress = ComputeProgress(lib, selected, lib.Groups, entriesForProg, code, wrong, exact, false);
            if (!show && allowAnim)
            {
                if (wrong) UI.Shake(view, 5, 125);
                else if (expanded)
                {
                    view.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(100)));
                    var expand = new TranslateTransform();
                    view.RenderTransform = expand;
                    expand.BeginAnimation(TranslateTransform.YProperty,
                        new DoubleAnimation(lib.Settings.Animation == "slide" ? -8 : -5, 0, TimeSpan.FromMilliseconds(105)) {
                            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                        });
                }
            }
            openGroup = next;
            lastCode = show ? "" : code;
            surface.Child = view;
            MaxWidth = w; MaxHeight = h;
            view.Measure(new Size(w, h));
            double hudW = Math.Min(w, view.DesiredSize.Width);
            double hudH = Math.Min(h, view.DesiredSize.Height);
            int x, y;
            Point origin;
            ComputeOverlayPlacement(bounds, scaleX, scaleY, hudW, hudH, anchor, out x, out y, out origin);
            surface.RenderTransformOrigin = origin;
            Left = x / scaleX; Top = y / scaleY;
            if (show)
            {
                ResetTransforms();
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                if (allowAnim)
                {
                    BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(105)) { EasingFunction = ease });
                    if (lib.Settings.Animation == "slide")
                    {
                        if (anchor == "top-center")
                            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-20, 0, TimeSpan.FromMilliseconds(105)) { EasingFunction = ease });
                        else if (anchor == "top-right" || anchor == "bottom-right")
                            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(105)) { EasingFunction = ease });
                        else
                            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-28, 0, TimeSpan.FromMilliseconds(105)) { EasingFunction = ease });
                    }
                    else
                    {
                        pop.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(105)) { EasingFunction = ease });
                        pop.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(105)) { EasingFunction = ease });
                    }
                }
            }
            if (!IsVisible) Show();
            Desktop.SetWindowPos(handle, new IntPtr(-1), x, y, 0, 0, 0x0011);
        }

        internal void Confirm(Library lib, Entry match, bool practice)
        {
            ConfirmAt(lib, match, practice, Desktop.Monitor().Work);
        }

        internal void ConfirmAt(Library lib, Entry match, bool practice, Desktop.Rect bounds)
        {
            if (match == null || lib.Settings.Animation == "none") { Dismiss("none"); return; }
            int epoch = ++revision;
            lastCode = ""; openGroup = null; lastProgress = 1.0;
            dismissing = true;
            IntPtr handle = new WindowInteropHelper(this).EnsureHandle();
            double scaleX, scaleY;
            ResolveScale(handle, bounds, out scaleX, out scaleY);
            double w = (bounds.R - bounds.L) / scaleX - 36;
            double h = (bounds.B - bounds.T) / scaleY - 36;
            string anchor = Rules.NormalizeOverlayPosition(lib.Settings.OverlayPosition);
            lastAnchor = anchor;
            var view = Layout(lib, match.Code, false, w, h, practice, true, true, true, 0.72);
            surface.Child = view;
            MaxWidth = w; MaxHeight = h;
            view.Measure(new Size(w, h));
            double hudW = Math.Min(w, view.DesiredSize.Width);
            double hudH = Math.Min(h, view.DesiredSize.Height);
            int x, y;
            Point origin;
            ComputeOverlayPlacement(bounds, scaleX, scaleY, hudW, hudH, anchor, out x, out y, out origin);
            surface.RenderTransformOrigin = origin;
            Left = x / scaleX; Top = y / scaleY;
            ResetTransforms();
            if (!IsVisible) Show();
            Desktop.SetWindowPos(handle, new IntPtr(-1), x, y, 0, 0, 0x0011);

            // Hold for 165ms then dismiss over 95ms (~260ms total).
            var hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(165) };
            hold.Tick += delegate {
                hold.Stop();
                if (epoch != revision) return;
                var outEase = new CubicEase { EasingMode = EasingMode.EaseIn };
                var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(95)) { EasingFunction = outEase };
                fade.Completed += delegate { if (epoch == revision) Hide(); };
                BeginAnimation(OpacityProperty, fade);
                double dy = (anchor == "bottom-left" || anchor == "bottom-right") ? 6 : -6;
                slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, dy, TimeSpan.FromMilliseconds(95)) { EasingFunction = outEase });
            };
            hold.Start();
        }

        private void ResetTransforms()
        {
            BeginAnimation(OpacityProperty, null);
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            pop.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            pop.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            slide.X = 0; slide.Y = 0; pop.ScaleX = 1; pop.ScaleY = 1; Opacity = 1;
        }

        internal void Dismiss(string animation)
        {
            int epoch = ++revision;
            lastCode = ""; openGroup = null; lastProgress = 0.16;
            if (!IsVisible) return;
            dismissing = true;
            if (animation == "none") { Hide(); return; }
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(85)) { EasingFunction = ease };
            fade.Completed += delegate { if (epoch == revision) Hide(); };
            BeginAnimation(OpacityProperty, fade);
            if (animation == "slide")
            {
                if (lastAnchor == "top-center")
                    slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-20, TimeSpan.FromMilliseconds(85)) { EasingFunction = ease });
                else if (lastAnchor == "top-right" || lastAnchor == "bottom-right")
                    slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(28, TimeSpan.FromMilliseconds(85)) { EasingFunction = ease });
                else
                    slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-28, TimeSpan.FromMilliseconds(85)) { EasingFunction = ease });
            }
            else
            {
                pop.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(85)) { EasingFunction = ease });
                pop.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(85)) { EasingFunction = ease });
            }
        }
    }
}
