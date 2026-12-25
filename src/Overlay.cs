using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace HD2Call
{
    internal sealed class Overlay : Window
    {
        private static readonly DependencyProperty WindowAlphaProperty = DependencyProperty.Register(
            "WindowAlpha", typeof(double), typeof(Overlay),
            new PropertyMetadata(1.0, OnWindowAlphaChanged));

        private static void OnWindowAlphaChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var overlay = d as Overlay;
            if (overlay == null || overlay.hwnd == IntPtr.Zero) return;
            UI.SetLayeredAlpha(overlay.hwnd, (double)e.NewValue);
        }

        private readonly Border surface;
        private readonly TranslateTransform slide = new TranslateTransform();
        private readonly ScaleTransform pop = new ScaleTransform(1, 1);
        private IntPtr hwnd;
        private bool hasBackdrop = true;
        private string lastBackdropPreset;
        private int revision;
        private bool dismissing;
        private string openGroup;
        private string lastCode = "";
        private string lastAnchor = "top-left";
        private double lastProgress;

        internal Overlay()
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = false;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            Focusable = false;
            IsHitTestVisible = false;
            FontFamily = UI.Font;
            FontSize = 13;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowChrome.SetWindowChrome(this, new WindowChrome {
                CaptionHeight = 0,
                GlassFrameThickness = new Thickness(-1),
                ResizeBorderThickness = new Thickness(0),
                UseAeroCaptionButtons = false,
                CornerRadius = new CornerRadius(0)
            });

            var group = new TransformGroup();
            group.Children.Add(pop);
            group.Children.Add(slide);
            surface = new Border { RenderTransform = group, RenderTransformOrigin = new Point(0.05, 0.05) };
            Content = surface;

            SourceInitialized += delegate {
                hwnd = new WindowInteropHelper(this).Handle;
                Desktop.MakePassive(this);
                UI.EnsureLayered(hwnd);
                UI.SetLayeredAlpha(hwnd, (double)GetValue(WindowAlphaProperty));
                string preset = lastBackdropPreset ?? UI.CurrentGlassPreset;
                lastBackdropPreset = preset;
                hasBackdrop = UI.ApplyBackdrop(this, BackdropRole.Overlay, preset);
            };
        }

        private void EnsureBackdropPreset(string preset)
        {
            string norm = Rules.NormalizeGlassPreset(preset);
            if (lastBackdropPreset == norm) return;
            lastBackdropPreset = norm;
            if (hwnd != IntPtr.Zero)
                hasBackdrop = UI.ApplyBackdrop(this, BackdropRole.Overlay, norm);
        }

        private static string DirectionHint(Preferences prefs)
        {
            string mode = prefs != null ? Rules.NormalizeDirectionKeys(prefs.DirectionKeys) : "wasd";
            if (mode == "arrows") return "方向键输入";
            if (mode == "both") return "WASD / 方向键";
            return "WASD 输入";
        }

        private static Viewbox KeysPanel(string code, Func<int, KeycapState> stateAt, double size, double available, GlassPalette palette, int popIndex = -1)
        {
            var box = new Viewbox {
                Child = UI.Sequence(code, stateAt, size, popIndex, false, palette),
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
            bool match, bool focused, bool confirm, bool launched, int count, double height, GlassPalette p)
        {
            bool group = count >= 0;
            bool isBold = group || focused || confirm || launched;
            double fontSize = group ? 13.5 : 13;
            string nameColor = launched ? p.InkConfirmedName : (confirm || focused) ? p.InkText : group ? p.InkGroupName : p.InkRowName;
            var name = UI.T(label, fontSize, nameColor, isBold);

            FrameworkElement meta = null;
            if (group)
                meta = UI.Margin(UI.T(count.ToString(), 11.5, p.InkMuted), 8, 0, 0, 0);
            else if (launched)
                meta = UI.Margin(UI.Glyph("check", 12.5, p.InkMint, 2.2), 7, 0, 0, 0);

            var nameArea = meta != null
                ? UI.Row(new double[] { -1, 0 }, name, meta)
                : (FrameworkElement)name;
            nameArea.HorizontalAlignment = meta != null ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;

            double iconCol = group ? 14 : 24;
            var line = UI.Row(new double[] { iconCol, -1, 0 },
                icon,
                UI.Margin(nameArea, group ? 6 : 9, 0, 12),
                keys);

            Brush bg = launched ? UI.Alpha(p.InkMint, p.MintRowAlpha)
                : confirm ? UI.B(p.OverlayRowConfirm)
                : focused ? UI.B(p.OverlayRowHover)
                : Brushes.Transparent;
            Brush border = launched ? UI.Alpha(p.InkMint, p.MintBorderAlpha)
                : confirm ? UI.B(p.BorderRowConfirm)
                : null;

            var row = UI.BoxBrush(UI.Margin(line, group ? 10 : 8, 0, 8), bg, 6, border);
            row.Height = height - 2;
            row.Opacity = match ? 1 : 0.42;
            return UI.Margin(row, 0, 1, 0, 1);
        }

        private static FrameworkElement CategoryRow(Library lib, Category g, string code, double width, double height, bool stepped, GlassPalette p)
        {
            bool enabled = lib.HasUsablePrefix(g);
            bool matches = enabled && g.Prefix.StartsWith(code, StringComparison.Ordinal);
            int popIdx = stepped && matches && code.Length > 0 ? code.Length - 1 : -1;
            double maxKeys = width * .48;
            FrameworkElement caps;
            if (enabled)
            {
                caps = KeysPanel(g.Prefix, delegate(int i) {
                    if (!matches) return KeycapState.Dimmed;
                    if (i < code.Length) return KeycapState.Typed;
                    if (i == code.Length && code.Length > 0) return KeycapState.Next;
                    return KeycapState.Idle;
                }, 23, maxKeys, p, popIdx);
            }
            else
            {
                caps = UI.T("需设前缀", 11, p.InkRed);
            }
            var dot = UI.Center(UI.Dot(g.Color, 6.5));
            return Row(dot, g.Name, caps, matches || !enabled, matches && code.Length > 0, false, false,
                lib.Entries.Count(e => e.Group == g.Id), height, p);
        }

        private static FrameworkElement ActionRow(Entry entry, Category group, string code, double width, double height,
            bool stepped, bool launched, GlassPalette p)
        {
            bool matches = entry.Code.StartsWith(code, StringComparison.Ordinal);
            bool exact = entry.Code == code;
            string suffix = entry.Code.Substring(group.Prefix.Length);
            int typed = matches ? code.Length - group.Prefix.Length : 0;
            int popIdx = stepped && !launched && matches && typed > 0 ? typed - 1 : -1;
            double maxKeys = width * .52;
            var keys = KeysPanel(suffix, delegate(int i) {
                if (exact && launched) return KeycapState.Confirm;
                if (!matches) return KeycapState.Dimmed;
                if (i < typed) return KeycapState.Typed;
                if (i == typed) return KeycapState.Next;
                return KeycapState.Idle;
            }, 22, maxKeys, p, popIdx);
            if (launched && exact && stepped) UI.Pop(keys, 1.04, 115);
            return Row(UI.EntryIcon(entry, 22, p), entry.Name, keys, matches, matches && typed > 0, exact, launched && exact,
                -1, height, p);
        }

        private static double ComputeProgress(Library lib, Category group, List<Category> groups, List<Entry> entries,
            string code, bool wrong, bool completed, bool launched)
        {
            if (wrong || launched || completed) return 1.0;
            if (group == null)
            {
                if (code.Length == 0) return 0.0;
                int maxPrefix = 1;
                foreach (var g in groups)
                {
                    if (lib.HasUsablePrefix(g) && g.Prefix.StartsWith(code, StringComparison.Ordinal) && g.Prefix.Length > maxPrefix)
                        maxPrefix = g.Prefix.Length;
                }
                return Math.Min(0.95, Math.Max(0.24, code.Length / (double)maxPrefix));
            }
            int typed = Math.Max(0, code.Length - group.Prefix.Length);
            if (typed == 0) return 0.0;
            int maxSuffix = 1;
            foreach (var e in entries)
            {
                if (e.Code.StartsWith(code, StringComparison.Ordinal))
                {
                    int sufLen = e.Code.Length - group.Prefix.Length;
                    if (sufLen > maxSuffix) maxSuffix = sufLen;
                }
            }
            return Math.Min(0.92, Math.Max(0.26, typed / (double)maxSuffix));
        }

        internal static FrameworkElement Layout(Library lib, string code, bool wrong, double roomW, double roomH, bool practice,
            bool stepped = false, bool animateBeam = false, bool launched = false, double prevProgress = -1)
        {
            return BuildLayout(lib, code, wrong, roomW, roomH, practice, stepped, animateBeam, launched, prevProgress, true);
        }

        private static FrameworkElement BuildLayout(Library lib, string code, bool wrong, double roomW, double roomH, bool practice,
            bool stepped, bool animateBeam, bool launched, double prevProgress, bool acrylicActive)
        {
            GlassPalette p = UI.PaletteFor(lib != null && lib.Settings != null ? lib.Settings.GlassPreset : "smoke");
            Category group = lib.SelectedGroup(code);
            bool picking = group == null;
            var entries = picking ? null : lib.Entries.Where(e => e.Group == group.Id).ToList();
            var groups = lib.Groups;
            int total = picking ? groups.Count : entries.Count;
            double height = picking ? 42 : 38;
            int rows = Math.Max(1, (int)((roomH - 96) / height));
            int columns = Math.Max(1, Math.Min((total + rows - 1) / rows, (int)(roomW / 300)));
            int capacity = columns * rows;
            int perColumn = Math.Max(1, Math.Min(rows, (total + columns - 1) / columns));
            double width = Math.Min(336, Math.Floor((roomW - 2) / columns));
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
                part.Width = width - 17;
                part.VerticalAlignment = VerticalAlignment.Top;
                for (int i = c * perColumn; i < Math.Min(total, (c + 1) * perColumn); i++)
                {
                    part.Children.Add(picking ? CategoryRow(lib, groups[i], code, width, height, stepped, p) :
                        ActionRow(entries[i], group, code, width, height, stepped, launched, p));
                }
                if (c > 0) list.Children.Add(new Border { Background = UI.B(p.BorderDivider), Width = 1, Margin = new Thickness(0, 4, 0, 4) });
                list.Children.Add(UI.Margin(part, 8, 0, 8));
            }
            if (total == 0)
            {
                list.Children.Clear();
                list.Children.Add(UI.Margin(UI.T("这个分类还没有战备", 12.5, p.InkMuted), 18, 12, 18, 12));
            }

            FrameworkElement header;
            if (picking)
            {
                var brand = UI.H(
                    new Image { Source = Mark.Logo(true), Width = 16, Height = 16 },
                    UI.Margin(UI.T("HD2Call", 12.5, p.InkSub, true), 7));
                FrameworkElement right = practice
                    ? (FrameworkElement)UI.Box(UI.Margin(UI.T("练习", 10.5, p.InkSub, true), 6, 1, 6, 1.5), p.PracticeBadgeBg, 4)
                    : null;
                header = UI.Row(new double[] { -1, 0 }, brand, right);
            }
            else
            {
                var title = UI.Row(new double[] { 0, -1, 0 },
                    UI.Dot(group.Color, 6.5),
                    UI.Margin(UI.T(group.Name, 13.5, p.InkText, true), 8, 0, 0),
                    UI.Margin(UI.T(total.ToString(), 11.5, p.InkMuted), 7, 0, 0));
                title.HorizontalAlignment = HorizontalAlignment.Left;
                FrameworkElement rightHeader = KeysPanel(group.Prefix, delegate(int i) { return KeycapState.Prefix; }, 17,
                    Math.Min(width * (practice ? .34 : .44), practice ? 136 : 168), p);
                if (practice)
                {
                    var pracBadge = UI.Box(UI.Margin(UI.T("练习", 10.5, p.InkSub, true), 6, 1, 6, 1.5), p.PracticeBadgeBg, 4);
                    pracBadge.VerticalAlignment = VerticalAlignment.Center;
                    rightHeader = UI.H(UI.Margin(pracBadge, 0, 0, 7, 0), rightHeader);
                }
                header = UI.Row(new double[] { -1, 0 }, UI.Margin(title, 0, 0, 8), rightHeader);
            }

            FrameworkElement footer;
            if (launched)
            {
                var confirmPrefix = UI.H(
                    UI.Glyph("check", 12, p.InkMint, 2.2),
                    UI.Margin(UI.T(practice ? "匹配成功 · " : "已呼叫 · ", 11, p.InkMint, true), 5));
                var targetName = UI.T(matched != null ? matched.Name : "", 11, p.InkConfirmedName, true);
                footer = UI.Row(new double[] { 0, -1 }, confirmPrefix, targetName);
            }
            else if (completed)
            {
                var lockLeft = UI.Row(new double[] { 0, -1 },
                    UI.H(UI.Dot(p.InkAccentDot, 5.5), UI.Margin(UI.T("已锁定 · ", 11, p.InkSub, true), 6)),
                    UI.T(matched != null ? matched.Name : "", 11, p.InkText, true));
                footer = UI.Row(new double[] { -1, 0 }, UI.Margin(lockLeft, 0, 0, 8), UI.T("松开执行", 11, p.InkSub));
            }
            else
            {
                int typed = code.Length - (picking ? 0 : group.Prefix.Length);
                if (wrong)
                {
                    footer = UI.H(
                        UI.Dot(p.InkRed, 5.5),
                        UI.Margin(UI.T(picking ? "前缀不匹配 · 已重置" : "指令不匹配 · 重试当前分类", 11, p.InkRed), 6));
                }
                else
                {
                    string leftText = total > capacity
                        ? ("另有 " + (total - capacity) + " 项，继续输入")
                        : typed > 0
                            ? ("剩余 " + matchingCount + " 项")
                            : DirectionHint(lib.Settings);
                    footer = UI.Row(new double[] { -1, 0 },
                        UI.T(leftText, 11, typed > 0 ? p.InkSub : p.InkMuted),
                        UI.T("任意键取消", 11, p.InkMuted));
                }
            }

            double progress = ComputeProgress(lib, group, groups, entries, code, wrong, completed, launched);
            string stripHex = wrong ? p.InkRed : launched ? p.InkMint : p.InkAccentDot;
            FrameworkElement progressHairline = null;
            if (progress > 0)
            {
                byte a = (wrong || launched) ? (byte)195 : (byte)(p.IsLight ? 148 : 128);
                var fill = new Border {
                    Height = 1.5,
                    Background = UI.Alpha(stripHex, a),
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(UI.OverlayCornerRadius, 0, UI.OverlayCornerRadius, 0),
                    RenderTransformOrigin = new Point(0, 0.5),
                    IsHitTestVisible = false
                };
                var scale = new ScaleTransform(progress, 1);
                fill.RenderTransform = scale;
                if (animateBeam || stepped)
                {
                    double from = prevProgress >= 0 ? Math.Min(1, Math.Max(0, prevProgress)) : (wrong || launched ? 0.45 : 0.08);
                    scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                        new DoubleAnimation(from, progress, TimeSpan.FromMilliseconds(140)) { EasingFunction = UI.EaseOut });
                }
                progressHairline = fill;
            }

            var contentRows = UI.Rows(new double[] { 40, 1, 0, 1, 30 },
                UI.Margin(header, 14, 0, 14, 0),
                UI.Divider(p.BorderDivider),
                UI.Margin(list, 0, 6, 0, 6),
                UI.Divider(p.BorderOverlayFooter),
                UI.Margin(footer, 14, 0, 14, 0));

            var layered = new Grid();
            layered.Children.Add(UI.SpecularTopLine(12, p));
            if (progressHairline != null) layered.Children.Add(progressHairline);
            layered.Children.Add(contentRows);

            Brush bgBrush = acrylicActive
                ? UI.Grad(p.GlassOverlayTop, p.GlassOverlayBottom)
                : UI.Grad(p.FallbackOverlayTop, p.FallbackOverlayBottom);
            Brush rimBrush = wrong ? UI.Alpha(p.InkRed, p.RedBorderAlpha)
                : launched ? UI.Alpha(p.InkMint, p.MintBorderAlpha)
                : completed ? UI.B(p.BorderFocus)
                : UI.B(p.BorderOverlay);

            return new Border {
                Child = layered,
                Background = bgBrush,
                BorderBrush = rimBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(UI.OverlayCornerRadius),
                Width = columns * width + 2,
                SnapsToDevicePixels = true
            };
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
            PresentAt(lib, code, wrong, practice, Desktop.Monitor(lib.Settings.OverlayMonitor).Work);
        }

        internal void PresentAt(Library lib, string code, bool wrong, bool practice, Desktop.Rect bounds)
        {
            ++revision;
            IntPtr handle = new WindowInteropHelper(this).EnsureHandle();
            EnsureBackdropPreset(lib.Settings.GlassPreset);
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
            var view = BuildLayout(lib, code, wrong, w, h, practice, stepped, allowAnim && (show || expanded), false, prevProg, hasBackdrop);
            var entriesForProg = selected == null ? null : lib.Entries.Where(e => e.Group == selected.Id).ToList();
            bool exact = selected != null && entriesForProg.Any(e => e.Code == code);
            lastProgress = ComputeProgress(lib, selected, lib.Groups, entriesForProg, code, wrong, exact, false);
            if (!show && allowAnim)
            {
                if (wrong) UI.Shake(view, 4.5, 120);
                else if (expanded)
                {
                    view.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(95)));
                    var expand = new TranslateTransform();
                    view.RenderTransform = expand;
                    expand.BeginAnimation(TranslateTransform.YProperty,
                        new DoubleAnimation(lib.Settings.Animation == "slide" ? -7 : -4, 0, TimeSpan.FromMilliseconds(100)) {
                            EasingFunction = UI.EaseOut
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
                if (allowAnim)
                {
                    BeginAnimation(WindowAlphaProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(105)) { EasingFunction = UI.EaseOut });
                    if (lib.Settings.Animation == "slide")
                    {
                        if (anchor == "top-center")
                            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-18, 0, TimeSpan.FromMilliseconds(105)) { EasingFunction = UI.EaseOut });
                        else if (anchor == "top-right" || anchor == "bottom-right")
                            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(105)) { EasingFunction = UI.EaseOut });
                        else
                            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-24, 0, TimeSpan.FromMilliseconds(105)) { EasingFunction = UI.EaseOut });
                    }
                    else
                    {
                        pop.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(105)) { EasingFunction = UI.EaseOut });
                        pop.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(105)) { EasingFunction = UI.EaseOut });
                    }
                }
            }
            if (!IsVisible) Show();
            Desktop.SetWindowPos(handle, new IntPtr(-1), x, y, 0, 0, 0x0011);
        }

        internal void Confirm(Library lib, Entry match, bool practice)
        {
            ConfirmAt(lib, match, practice, Desktop.Monitor(lib.Settings.OverlayMonitor).Work);
        }

        internal void ConfirmAt(Library lib, Entry match, bool practice, Desktop.Rect bounds)
        {
            if (match == null || lib.Settings.Animation == "none") { Dismiss("none"); return; }
            int epoch = ++revision;
            lastCode = ""; openGroup = null; lastProgress = 1.0;
            dismissing = true;
            IntPtr handle = new WindowInteropHelper(this).EnsureHandle();
            EnsureBackdropPreset(lib.Settings.GlassPreset);
            double scaleX, scaleY;
            ResolveScale(handle, bounds, out scaleX, out scaleY);
            double w = (bounds.R - bounds.L) / scaleX - 36;
            double h = (bounds.B - bounds.T) / scaleY - 36;
            string anchor = Rules.NormalizeOverlayPosition(lib.Settings.OverlayPosition);
            lastAnchor = anchor;
            var view = BuildLayout(lib, match.Code, false, w, h, practice, true, true, true, 0.72, hasBackdrop);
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

            var hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(165) };
            hold.Tick += delegate {
                hold.Stop();
                if (epoch != revision) return;
                var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(95)) { EasingFunction = UI.EaseIn };
                fade.Completed += delegate { if (epoch == revision) Hide(); };
                BeginAnimation(WindowAlphaProperty, fade);
                double dy = (anchor == "bottom-left" || anchor == "bottom-right") ? 6 : -6;
                slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, dy, TimeSpan.FromMilliseconds(95)) { EasingFunction = UI.EaseIn });
            };
            hold.Start();
        }

        private void ResetTransforms()
        {
            BeginAnimation(WindowAlphaProperty, null);
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            pop.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            pop.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            slide.X = 0; slide.Y = 0; pop.ScaleX = 1; pop.ScaleY = 1;
            SetValue(WindowAlphaProperty, 1.0);
        }

        internal void Dismiss(string animation)
        {
            int epoch = ++revision;
            lastCode = ""; openGroup = null; lastProgress = 0.0;
            if (!IsVisible) return;
            dismissing = true;
            if (animation == "none") { Hide(); return; }
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(85)) { EasingFunction = UI.EaseIn };
            fade.Completed += delegate { if (epoch == revision) Hide(); };
            BeginAnimation(WindowAlphaProperty, fade);
            if (animation == "slide")
            {
                if (lastAnchor == "top-center")
                    slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-18, TimeSpan.FromMilliseconds(85)) { EasingFunction = UI.EaseIn });
                else if (lastAnchor == "top-right" || lastAnchor == "bottom-right")
                    slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(24, TimeSpan.FromMilliseconds(85)) { EasingFunction = UI.EaseIn });
                else
                    slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-24, TimeSpan.FromMilliseconds(85)) { EasingFunction = UI.EaseIn });
            }
            else
            {
                pop.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(85)) { EasingFunction = UI.EaseIn });
                pop.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(85)) { EasingFunction = UI.EaseIn });
            }
        }
    }
}
