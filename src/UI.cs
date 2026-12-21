using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Interop;
using System.Windows.Markup;
using Path = System.Windows.Shapes.Path;

namespace HD2Call
{
    internal enum KeycapState
    {
        Idle,
        Prefix,
        Typed,
        Next,
        Confirm,
        Dimmed
    }

    internal static class UI
    {
        // Restrained Achromatic Frosted-Glass Palette (Apple/Linear/Raycast inspired)
        internal const string Base="#F5111317", Sidebar="#F80D0F13", Panel="#0BFFFFFF", PanelHover="#14FFFFFF", Input="#40000000",
            Line="#16FFFFFF", LineStrong="#24FFFFFF", ControlEdge="#36FFFFFF", Specular="#1CFFFFFF",
            Text="#F3F5F9", Sub="#AAB2C0", Muted="#848D9C", Dim="#6A7382",
            Gold="#E8ECF2", GoldLight="#FFFFFF", GoldDeep="#B0BAC9", InkDark="#101216",
            Accent="#E8ECF2", Blue="#8BA5C7", Mint="#6BD1A8", Red="#E57373", Amber="#E0B469";

        // Translucent smoked-glass tints layered over live Windows 11 Acrylic backdrop
        // (WCA Acrylic provides base frosted blur + light dark wash; WPF adds refined sheen + tint)
        internal const string GlassBaseTop="#6C15171D", GlassBaseBottom="#620D0F13",
            GlassSidebar="#860A0C10", GlassSheet="#7E101216",
            GlassOverlayTop="#7C16181E", GlassOverlayBottom="#740E1014",
            FallbackOverlayTop="#F216181E", FallbackOverlayBottom="#F20E1014";

        // Refined desaturated architectural stone tones (8 slots for existing configs)
        internal static readonly string[] CategoryPalette = {
            "#8BA5C7", "#6EB89B", "#7BAEC2", "#CFA078", "#9E95C7", "#C98A99", "#C2B078", "#8E96A3"
        };

        internal const double WindowCornerRadius = 8;
        internal const double OverlayCornerRadius = 8;

        private static readonly Dictionary<string,Brush> brushes = new Dictionary<string,Brush>();
        private const int IconCacheLimit = 256;
        private sealed class CachedIcon
        {
            internal ImageSource Image;
            internal FileInfo RequestedFile;
            internal FileInfo SourceFile;
            internal LinkedListNode<string> Position;
        }
        private static readonly Dictionary<string,CachedIcon> images = new Dictionary<string,CachedIcon>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> iconUsage = new LinkedList<string>();
        internal static int CachedIconCount { get { return images.Count; } }
        private static readonly Geometry solidArrow = FrozenGeometry("M12,3.2 L20.8,12 H15.2 V20.8 H8.8 V12 H3.2 Z");
        private static readonly RotateTransform arrowUp = FrozenRotate(0);
        private static readonly RotateTransform arrowLeft = FrozenRotate(-90);
        private static readonly RotateTransform arrowDown = FrozenRotate(180);
        private static readonly RotateTransform arrowRight = FrozenRotate(90);
        internal static readonly CubicEase EaseOut = FrozenCubic(EasingMode.EaseOut);
        internal static readonly CubicEase EaseIn = FrozenCubic(EasingMode.EaseIn);
        internal static readonly BackEase PopEase = FrozenBack(EasingMode.EaseOut, 0.28);
        internal static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
        internal static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI");

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int Left, Right, Top, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);
        [DllImport("user32.dll")] private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);
        [DllImport("user32.dll", EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMWCP_ROUND = 2;
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Real Windows 11 Acrylic frosted glass
        private const int WCA_ACCENT_POLICY = 19;
        private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
        private const int ACCENT_ENABLE_BLURBEHIND = 3;
        private const uint LWA_ALPHA = 0x2;

        internal static bool ApplyBackdrop(Window w, uint acrylicTintAbgr = 0x5A111317)
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return false;

            try
            {
                var source = HwndSource.FromHwnd(hwnd);
                if (source != null && source.CompositionTarget != null)
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
            }
            catch (Exception) { /* Keep going for DWM setup. */ }

            try
            {
                var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);
            }
            catch (Exception) { }

            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4) != 0)
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref dark, 4);
            }
            catch (Exception) { }

            try
            {
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, 4);
            }
            catch (Exception) { }

            try
            {
                // Subtle neutral dark-glass native edge in BGR (#36383E -> 0x003E3836)
                int borderColor = 0x003E3836;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, 4);
            }
            catch (Exception) { }

            // Primary: Windows 10/11 Acrylic via WCA_ACCENT_POLICY (ACCENT_ENABLE_ACRYLICBLURBEHIND).
            // Unlike DWMSBT_TRANSIENTWINDOW, this stays genuinely blurred even when unfocused,
            // behind modal dialogs, or on WS_EX_NOACTIVATE / WS_EX_LAYERED overlay HUD windows.
            if (TryAccentBlur(hwnd, ACCENT_ENABLE_ACRYLICBLURBEHIND, acrylicTintAbgr)) return true;

            // Fallback 1: Windows 11 22H2+ native Acrylic transient backdrop
            try
            {
                int backdrop = DWMSBT_TRANSIENTWINDOW;
                if (DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, 4) == 0)
                    return true;
            }
            catch (Exception) { }

            // Fallback 2: Basic blur behind
            if (TryAccentBlur(hwnd, ACCENT_ENABLE_BLURBEHIND, acrylicTintAbgr)) return true;
            return false;
        }

        private static bool TryAccentBlur(IntPtr hwnd, int accentState, uint gradientAbgr)
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                var accent = new AccentPolicy {
                    AccentState = accentState,
                    AccentFlags = 2,
                    GradientColor = gradientAbgr
                };
                int size = Marshal.SizeOf(typeof(AccentPolicy));
                ptr = Marshal.AllocHGlobal(size);
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WindowCompositionAttributeData {
                    Attribute = WCA_ACCENT_POLICY,
                    Data = ptr,
                    SizeOfData = size
                };
                return SetWindowCompositionAttribute(hwnd, ref data) != 0;
            }
            catch (Exception) { return false; }
            finally { if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr); }
        }

        internal static void EnsureLayered(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, -20);
            if ((ex & 0x00080000) == 0)
                SetWindowLong(hwnd, -20, ex | 0x00080000); // WS_EX_LAYERED
        }

        internal static void SetLayeredAlpha(IntPtr hwnd, double opacity)
        {
            if (hwnd == IntPtr.Zero) return;
            byte a = (byte)Math.Max(0, Math.Min(255, Math.Round(opacity * 255.0)));
            SetLayeredWindowAttributes(hwnd, 0, a, LWA_ALPHA);
        }

        private static Geometry FrozenGeometry(string data)
        {
            var g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }
        private static RotateTransform FrozenRotate(double angle)
        {
            var rt = new RotateTransform(angle);
            rt.Freeze();
            return rt;
        }
        private static CubicEase FrozenCubic(EasingMode mode)
        {
            var ease = new CubicEase { EasingMode = mode };
            ease.Freeze();
            return ease;
        }
        private static BackEase FrozenBack(EasingMode mode, double amplitude)
        {
            var ease = new BackEase { EasingMode = mode, Amplitude = amplitude };
            ease.Freeze();
            return ease;
        }
        private static bool toggleAnimRegistered;
        internal static void Initialize(Application app)
        {
            using(var stream = typeof(UI).Assembly.GetManifestResourceStream("Theme.xaml"))
                app.Resources = (ResourceDictionary)XamlReader.Load(stream);
            if(!toggleAnimRegistered)
            {
                toggleAnimRegistered = true;
                EventManager.RegisterClassHandler(typeof(CheckBox),
                    System.Windows.Controls.Primitives.ToggleButton.CheckedEvent,
                    new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) { AnimateToggleKnob(sender as CheckBox, true); }));
                EventManager.RegisterClassHandler(typeof(CheckBox),
                    System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent,
                    new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) { AnimateToggleKnob(sender as CheckBox, false); }));
            }
        }
        private static void AnimateToggleKnob(CheckBox cb, bool isChecked)
        {
            if(cb == null || !cb.IsLoaded || cb.Template == null) return;
            var knob = cb.Template.FindName("knob", cb) as Border;
            if(knob == null) return;
            var tt = knob.RenderTransform as TranslateTransform;
            if(tt == null || tt.IsFrozen) { tt = new TranslateTransform(); knob.RenderTransform = tt; }
            tt.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(isChecked ? -16 : 16, 0, TimeSpan.FromMilliseconds(isChecked ? 140 : 125)) { EasingFunction = EaseOut });
        }
        internal static Color C(string color) { return (Color)ColorConverter.ConvertFromString(color); }
        internal static Brush B(string color)
        {
            Brush brush;
            if(!brushes.TryGetValue(color,out brush))
            {
                brush = new SolidColorBrush(C(color));
                brush.Freeze();
                brushes[color] = brush;
            }
            return brush;
        }
        internal static Brush Alpha(string hex, byte alpha)
        {
            string key = "A:" + alpha + ":" + hex;
            Brush brush;
            if(!brushes.TryGetValue(key, out brush))
            {
                Color c = C(hex);
                brush = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
                brush.Freeze();
                brushes[key] = brush;
            }
            return brush;
        }
        internal static Brush Grad(string top, string bottom, double angle = 90)
        {
            string key = "G:" + top + ":" + bottom + ":" + angle;
            Brush brush;
            if(!brushes.TryGetValue(key, out brush))
            {
                brush = new LinearGradientBrush(C(top), C(bottom), angle);
                brush.Freeze();
                brushes[key] = brush;
            }
            return brush;
        }
        internal static T Margin<T>(T control, double left, double top=0, double right=0, double bottom=0) where T : FrameworkElement
        {
            control.Margin = new Thickness(left,top,right,bottom);
            return control;
        }
        internal static T Right<T>(T control) where T:FrameworkElement { control.HorizontalAlignment=HorizontalAlignment.Right; return control; }
        internal static T Center<T>(T control) where T:FrameworkElement { control.HorizontalAlignment=HorizontalAlignment.Center;return control; }
        internal static TextBlock T(string text, double size=13, string color=Text, bool bold=false)
        {
            return new TextBlock { Text=text, FontSize=size, Foreground=B(color), FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center };
        }
        internal static TextBlock Mono(string text, double size=12, string color=Sub, bool bold=false)
        {
            var t = T(text, size, color, bold);
            t.FontFamily = MonoFont;
            return t;
        }
        internal static TextBlock Wrap(string text, double size=12.5,string color=Sub)
        {
            TextBlock t=T(text,size,color);
            t.TextWrapping=TextWrapping.Wrap;
            t.LineHeight=size+8;
            return t;
        }
        internal static Border Box(UIElement child,string bg, double rad=7, string border=null)
        {
            return new Border { Child=child, Background=B(bg), CornerRadius=new CornerRadius(rad),BorderBrush=border==null?null:B(border),
                BorderThickness=border==null?new Thickness(0):new Thickness(1), SnapsToDevicePixels=true };
        }
        internal static Border BoxBrush(UIElement child, Brush bg, double rad=7, Brush border=null)
        {
            return new Border { Child=child, Background=bg, CornerRadius=new CornerRadius(rad), BorderBrush=border,
                BorderThickness=border==null?new Thickness(0):new Thickness(1), SnapsToDevicePixels=true };
        }
        internal static Border Dot(string color, double size=6)
        {
            return new Border { Width=size,Height=size,CornerRadius=new CornerRadius(size),Background=B(color),VerticalAlignment=VerticalAlignment.Center };
        }
        internal static Border Divider(string color = Line) { return new Border { Height=1,Background=B(color), SnapsToDevicePixels=true }; }
        internal static Border SpecularTopLine(double inset = 12)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 255, 255), 0.2));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(36, 255, 255, 255), 0.5));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 255, 255), 0.8));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            g.Freeze();
            return new Border {
                Height = 1,
                Background = g,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(inset, 0, inset, 0),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
        }
        internal static StackPanel H(params UIElement[] parts)
        {
            var panel = new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center };
            foreach(var p in parts) if(p!=null) panel.Children.Add(p);
            return panel;
        }
        internal static StackPanel V(params UIElement[] parts)
        {
            var panel = new StackPanel();
            foreach(var p in parts) if(p!=null) panel.Children.Add(p);
            return panel;
        }
        private static GridLength Size(double size) { return size==0?GridLength.Auto:size<0?new GridLength(-size,GridUnitType.Star):new GridLength(size); }
        internal static Grid Row(double[] sizes, params UIElement[] parts)
        {
            var grid = new Grid();
            for(int i=0;i<sizes.Length;i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=Size(sizes[i]) });
                if(i>=parts.Length || parts[i]==null) continue;
                Grid.SetColumn(parts[i],i);
                grid.Children.Add(parts[i]);
            }
            return grid;
        }
        internal static Grid Rows(double[] sizes,params UIElement[] parts)
        {
            var grid = new Grid();
            for(int i=0;i<sizes.Length;i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height=Size(sizes[i]) });
                if(i>=parts.Length || parts[i]==null) continue;
                Grid.SetRow(parts[i],i);
                grid.Children.Add(parts[i]);
            }
            return grid;
        }
        internal static ScrollViewer Scroll(UIElement child)
        {
            return new ScrollViewer { Content=child, VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly };
        }
        private static readonly Dictionary<string,string> glyphs = new Dictionary<string,string> {
            {"plus","M12,5 V19 M5,12 H19"}, {"close","M6,6 L18,18 M18,6 L6,18"},
            {"max","M5,5 H19 V19 H5 Z"}, {"min","M5,12 H19"},
            {"restore","M6,9 H15 V18 H6Z M9,9 V6 H18 V15 H15"},
            {"search","M16.5,16.5 L21,21 M18,10.5 A7.5,7.5 0 1 1 3,10.5 A7.5,7.5 0 1 1 18,10.5Z"},
            {"all","M3.5,3.5 H10 V10 H3.5Z M14,3.5 H20.5 V10 H14Z M3.5,14 H10 V20.5 H3.5Z M14,14 H20.5 V20.5 H14Z"},
            {"folder","M2.5,7.5 V5.5 Q2.5,4.5 4.5,4.5 H9.2 L11.4,7 H19.5 Q21.5,7 21.5,9 V17.5 Q21.5,19.5 19.5,19.5 H4.5 Q2.5,19.5 2.5,17.5Z"},
            {"scan","M4,8.5 V6 Q4,4 6,4 H8.5 M15.5,4 H18 Q20,4 20,6 V8.5 M4,15.5 V18 Q4,20 6,20 H8.5 M15.5,20 H18 Q20,20 20,18 V15.5 M3.5,12 H20.5"},
            {"edit","M4.5,16 L15.5,5 Q17,3.5 18.5,5 L19,5.5 Q20.5,7 19,8.5 L8,19.5 3.5,20.5Z M13.5,7 L17,10.5"},
            {"trash","M4,6.5 H20 M9.5,6.5 V4 H14.5 V6.5 M6,6.5 L6.8,18.5 Q7,20.5 9,20.5 H15 Q17,20.5 17.2,18.5 L18,6.5 M10.2,10.5 V16.5 M13.8,10.5 V16.5"},
            {"play","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M10,8.5 L15.5,12 10,15.5 Z"},
            {"run","M8,5.5 L18.5,12 8,18.5 Z"},
            {"pause","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M9.5,8.5 V15.5 M14.5,8.5 V15.5"},
            {"settings","M10,2.5 H14 L14.8,5.2 17,6.2 19.6,5.2 21.8,9 19.8,11 V13 L21.8,15 19.6,18.8 17,17.8 14.8,18.8 14,21.5 H10 L9.2,18.8 7,17.8 4.4,18.8 2.2,15 4.2,13 V11 L2.2,9 4.4,5.2 7,6.2 9.2,5.2 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12"},
            {"keys","M2.5,6.5 Q2.5,5.5 4.5,5.5 H19.5 Q21.5,5.5 21.5,7.5 V16.5 Q21.5,18.5 19.5,18.5 H4.5 Q2.5,18.5 2.5,16.5 Z M6.5,9.5 H6.7 M10.2,9.5 H10.4 M13.8,9.5 H14 M17.5,9.5 H17.7 M8.5,14.5 H15.5"},
            {"web","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M3,12 H21 M12,3 Q4.5,12 12,21 Q19.5,12 12,3"},
            {"file","M5.5,3.5 H14 L19,8.5 V20.5 H5.5Z M14,3.5 V8.5 H19 M9,13 H15.5 M9,16.5 H13.5"},
            {"app","M3.5,4.5 H20.5 V19.5 H3.5 Z M3.5,9.5 H20.5"},
            {"notepad","M5.5,4.5 H18.5 V20.5 H5.5Z M9,2.8 V6.2 M15,2.8 V6.2 M9,10.5 H15 M9,14 H15 M9,17.5 H12"},
            {"calculator","M5.5,2.5 H18.5 Q19.5,2.5 19.5,4.5 V19.5 Q19.5,21.5 17.5,21.5 H6.5 Q4.5,21.5 4.5,19.5 V4.5 Q4.5,2.5 5.5,2.5 Z M8,6.5 H16 V9.5 H8Z M8.5,13.5 H8.7 M12,13.5 H12.2 M15.5,13.5 H15.7 M8.5,17 H8.7 M12,17 H12.2 M15.5,17 H15.7"},
            {"explorer","M3.5,4.5 H20.5 V19.5 H3.5 Z M3.5,9.5 H20.5 M8.5,9.5 V19.5"},
            {"system","M3.5,9.5 H7 L12.5,4.5 V19.5 L7,14.5 H3.5Z M16,9 Q18.5,12 16,15 M18.8,6.5 Q23.2,12 18.8,17.5"},
            {"mute","M3.5,9.5 H7 L12.5,4.5 V19.5 L7,14.5 H3.5Z M16.5,10 L21,14.5 M21,10 L16.5,14.5"},
            {"shot","M9,4.5 H4.5 V9 M15,4.5 H19.5 V9 M19.5,15 V19.5 H15 M9,19.5 H4.5 V15 M8.5,12 H15.5 M12,8.5 V15.5"},
            {"check","M5,12.5 L10,17.5 19,6.5"}, {"arrow","M12,19 V5 M5.5,11.5 L12,5 18.5,11.5"},
            {"chevron","M9.5,6 L15.5,12 9.5,18"}, {"back","M19,12 H5 M11.5,5.5 L5,12 11.5,18.5"},
            {"reset","M4,4.5 V10 H9.5 M4,10 A8,8 0 1 1 5,15.5"},
            {"info","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,16 V11.5 M12,8.2 H12.1"},
            {"warn","M12,3.5 L21.5,20 H2.5 Z M12,9.5 V14 M12,17 H12.1"},
            {"up","M12,18.5 V5.5 M6.5,11 L12,5.5 17.5,11"},
            {"down","M12,5.5 V18.5 M6.5,13 L12,18.5 17.5,13"},
            {"target","M12,3.5 V6 M12,18 V20.5 M3.5,12 H6 M18,12 H20.5 M18.5,12 A6.5,6.5 0 1 1 5.5,12 A6.5,6.5 0 1 1 18.5,12 M13.2,12 A1.2,1.2 0 1 1 10.8,12 A1.2,1.2 0 1 1 13.2,12"},
            {"eye","M2.5,12 Q12,4 21.5,12 Q12,20 2.5,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12"},
            {"eye-off","M3.5,3.5 L20.5,20.5 M10.6,5.5 Q12,5.3 12,5.3 Q17.2,5.3 21.5,12 Q19.9,14.5 18.2,16 M6.5,7.8 Q4.2,9.5 2.5,12 Q6.8,18.7 12,18.7 Q14,18.7 15.8,18 M10,10 A2.8,2.8 0 0 0 14,14"},
            {"move","M12,3.5 V20.5 M3.5,12 H20.5 M9.2,6.2 L12,3.5 14.8,6.2 M9.2,17.8 L12,20.5 14.8,17.8 M6.2,9.2 L3.5,12 6.2,14.8 M17.8,9.2 L20.5,12 17.8,14.8"}
        };
        private static readonly Dictionary<string,Geometry> glyphGeometries = new Dictionary<string,Geometry>();
        private static Geometry GlyphGeometry(string key)
        {
            Geometry g;
            if(!glyphGeometries.TryGetValue(key, out g))
            {
                g = FrozenGeometry(glyphs[key]);
                glyphGeometries[key] = g;
            }
            return g;
        }
        internal static FrameworkElement Glyph(string key,double size=15,string color=Sub,double thickness=1.55)
        {
            var path = new Path { Data=GlyphGeometry(key), Stroke=B(color),StrokeThickness=thickness,StrokeLineJoin=PenLineJoin.Round,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round, Width=24,Height=24 };
            return new Viewbox { Child=path, Width=size, Height=size,VerticalAlignment=VerticalAlignment.Center };
        }
        internal static void SetGlyphColor(FrameworkElement glyph, string color)
        {
            var vb = glyph as Viewbox;
            if(vb == null) return;
            var path = vb.Child as Path;
            if(path != null) path.Stroke = B(color);
        }
        internal static FrameworkElement SolidArrow(char direction, double size, string color)
        {
            var path = new Path { Data=solidArrow, Fill=B(color), Width=24, Height=24 };
            var vb = new Viewbox { Child=path, Width=size, Height=size, VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center };
            vb.RenderTransformOrigin = new Point(0.5, 0.5);
            vb.RenderTransform = direction=='A' ? arrowLeft : direction=='S' ? arrowDown : direction=='D' ? arrowRight : arrowUp;
            return vb;
        }
        internal static TextBlock PrefixGlyphs(string prefix, double fontSize=11, string color=Muted)
        {
            string spaced = "";
            for (int i = 0; i < prefix.Length; i++)
            {
                if (i > 0) spaced += " ";
                spaced += Keys.Arrows(prefix[i].ToString());
            }
            var tb = T(spaced, fontSize, color, false);
            tb.FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI, Microsoft YaHei UI");
            tb.VerticalAlignment = VerticalAlignment.Center;
            return tb;
        }
        internal static Button Btn(object content, Action clicked, string style="normal")
        {
            Button b=new Button { Content=content, Tag=style };
            if (style=="primary")
            {
                b.Background=B("#ECEFF4");
                b.BorderBrush=B("#ECEFF4");
                b.Foreground=B("#101216");
                b.FontWeight=FontWeights.SemiBold;
            }
            else if (style=="danger")
            {
                b.Background=B("#30E57373");
                b.BorderBrush=B("#66E57373");
                b.Foreground=B("#F5A3A3");
                b.FontWeight=FontWeights.SemiBold;
            }
            else if(style=="bare")
            {
                b.Background=b.BorderBrush=Brushes.Transparent; b.BorderThickness=new Thickness(0); b.Padding=new Thickness(0);
            }
            if(clicked!=null) b.Click+=delegate{clicked();};
            return b;
        }
        internal static Button ButtonIcon(string key, string text, Action click, bool primary=false)
        {
            string ink = primary ? "#101216" : "#E8ECF2";
            string iconInk = primary ? "#101216" : Sub;
            var b=Btn(H(Glyph(key,14,iconInk,primary?2.0:1.6),Margin(T(text,12.5,ink,primary),6)),click,primary?"primary":"normal");
            AutomationProperties.SetName(b,text);
            return b;
        }
        internal static Button IconBtn(string key, string hint, Action clicked,double size=15,string color=Sub)
        {
            Button btn=Btn(Glyph(key,size,color,1.55),clicked,"bare");
            btn.Width=btn.Height=30;
            btn.ToolTip=hint;
            AutomationProperties.SetName(btn,hint);
            return btn;
        }
        internal static Border Pill(UIElement content, string hex, int bgAlpha=24, int borderAlpha=56, double rad=8)
        {
            var b=BoxBrush(content, Alpha(hex, (byte)bgAlpha), rad, Alpha(hex, (byte)borderAlpha));
            b.VerticalAlignment=VerticalAlignment.Center;
            return b;
        }
        internal static Border MiniKeycap(string label, double fontSize=10.5, string color=Sub)
        {
            var t = T(label, fontSize, color, false);
            var box=new Border {
                Child=Margin(t, 6, 1.5, 6, 1.5),
                Background=B("#0DFFFFFF"),
                BorderBrush=B("#18FFFFFF"),
                BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(4),
                VerticalAlignment=VerticalAlignment.Center,
                SnapsToDevicePixels=true
            };
            return box;
        }
        internal static Border Keycap(char direction, KeycapState state, double size=24)
        {
            // Ultra-clean flat frosted-glass directional chips — zero 3D plastic lip
            Brush bg;
            Brush border;
            string arrowColor;
            double thick = 1;
            switch(state)
            {
                case KeycapState.Typed:
                    bg = B("#F0F3F8");
                    border = B("#F0F3F8");
                    arrowColor = "#111318";
                    break;
                case KeycapState.Prefix:
                    bg = B("#0CFFFFFF");
                    border = B("#16FFFFFF");
                    arrowColor = "#9AA2B0";
                    break;
                case KeycapState.Next:
                    bg = B("#1BFFFFFF");
                    border = B("#D4FFFFFF");
                    arrowColor = "#FFFFFF";
                    thick = 1.25;
                    break;
                case KeycapState.Confirm:
                    bg = B("#386BD1A8");
                    border = B("#926BD1A8");
                    arrowColor = "#97ECD0";
                    break;
                case KeycapState.Dimmed:
                    bg = B("#05FFFFFF");
                    border = B("#0CFFFFFF");
                    arrowColor = "#4C5360";
                    break;
                default:
                    bg = B("#11FFFFFF");
                    border = B("#21FFFFFF");
                    arrowColor = "#E6EAF0";
                    break;
            }
            var arrow = SolidArrow(direction, size * 0.50, arrowColor);
            return new Border {
                Child = arrow,
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(thick),
                CornerRadius = new CornerRadius(size >= 24 ? 5 : 4),
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
        }
        internal static Border Keycap(char direction, bool accent, double size=24, bool filled=false, bool confirm=false)
        {
            KeycapState st = confirm ? KeycapState.Confirm : accent ? (filled ? KeycapState.Typed : KeycapState.Prefix) : KeycapState.Idle;
            return Keycap(direction, st, size);
        }
        internal static StackPanel Sequence(string code, Func<int, KeycapState> stateAt, double size=24, int popIndex=-1, bool wave=false)
        {
            StackPanel h=H();
            double gap = size >= 24 ? 4 : 3;
            for(int i=0;i<code.Length;i++)
            {
                KeycapState st = stateAt(i);
                var cap = Keycap(code[i], st, size);
                if(wave) PopDelayed(cap, 1.05, 110, i*18);
                else if(i==popIndex) Pop(cap, st == KeycapState.Typed ? 1.12 : 0.82, 105);
                h.Children.Add(Margin(cap,0,0,i==code.Length-1?0:gap));
            }
            return h;
        }
        internal static StackPanel Sequence(string code,int count=0,double size=24,bool filled=false,bool confirm=false,int popIndex=-1,bool wave=false)
        {
            return Sequence(code, delegate(int i) {
                if (confirm && i < count) return KeycapState.Confirm;
                if (i < count) return filled ? KeycapState.Typed : KeycapState.Prefix;
                return KeycapState.Idle;
            }, size, popIndex, wave);
        }
        internal static void Pop(FrameworkElement el, double fromScale=0.88, int ms=125)
        {
            PopDelayed(el, fromScale, ms, 0);
        }
        internal static void PopDelayed(FrameworkElement el, double fromScale=0.88, int ms=125, int delayMs=0)
        {
            el.RenderTransformOrigin=new Point(0.5,0.5);
            var st=new ScaleTransform(1,1);
            el.RenderTransform=st;
            var ax=new DoubleAnimation(fromScale,1,TimeSpan.FromMilliseconds(ms)) { BeginTime=TimeSpan.FromMilliseconds(delayMs), EasingFunction=PopEase };
            var ay=new DoubleAnimation(fromScale,1,TimeSpan.FromMilliseconds(ms)) { BeginTime=TimeSpan.FromMilliseconds(delayMs), EasingFunction=PopEase };
            st.BeginAnimation(ScaleTransform.ScaleXProperty,ax);
            st.BeginAnimation(ScaleTransform.ScaleYProperty,ay);
        }
        internal static void GrowY(FrameworkElement el, int ms=130)
        {
            el.RenderTransformOrigin=new Point(0.5,0.5);
            var st=new ScaleTransform(1,0.3);
            el.RenderTransform=st;
            st.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.3,1,TimeSpan.FromMilliseconds(ms))
                { EasingFunction=EaseOut });
        }
        internal static void GrowX(FrameworkElement el, int ms=135)
        {
            el.RenderTransformOrigin=new Point(0.5,0.5);
            var st=new ScaleTransform(0.25,1);
            el.RenderTransform=st;
            st.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.25,1,TimeSpan.FromMilliseconds(ms))
                { EasingFunction=EaseOut });
        }
        internal static void SlideIn(FrameworkElement el, double dx=0, double dy=6, int ms=140, double fromOpacity=0.6)
        {
            var tt=new TranslateTransform(dx,dy);
            el.RenderTransform=tt;
            if(dx!=0) tt.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(dx,0,TimeSpan.FromMilliseconds(ms)) { EasingFunction=EaseOut });
            if(dy!=0) tt.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(dy,0,TimeSpan.FromMilliseconds(ms)) { EasingFunction=EaseOut });
            if(fromOpacity<1) el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(fromOpacity,1,TimeSpan.FromMilliseconds(ms)) { EasingFunction=EaseOut });
        }
        internal static void Shake(FrameworkElement el, double distance=4.5, int ms=125)
        {
            var tt=new TranslateTransform();
            el.RenderTransform=tt;
            var anim=new DoubleAnimationUsingKeyFrames { Duration=TimeSpan.FromMilliseconds(ms) };
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,KeyTime.FromPercent(0.22)));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(distance*0.8,KeyTime.FromPercent(0.52)));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance*0.4,KeyTime.FromPercent(0.78)));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(1.0)));
            tt.BeginAnimation(TranslateTransform.XProperty,anim);
        }
        internal static void NudgeX(FrameworkElement el, double to, int ms=115)
        {
            var tt=el.RenderTransform as TranslateTransform;
            if(tt==null) { tt=new TranslateTransform(); el.RenderTransform=tt; }
            tt.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms))
                { EasingFunction=EaseOut });
        }
        internal static void FadeTo(FrameworkElement el, double to, int ms=110)
        {
            el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)));
        }
        internal static void BgTo(Border border, string hex, int ms=110)
        {
            var scb=border.Background as SolidColorBrush;
            if(scb==null || scb.IsFrozen)
            {
                Color start=scb!=null?scb.Color:Colors.Transparent;
                scb=new SolidColorBrush(start);
                border.Background=scb;
            }
            scb.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(C(hex),TimeSpan.FromMilliseconds(ms)));
        }
        internal static void BorderTo(Border border, string hex, int ms=110)
        {
            var scb=border.BorderBrush as SolidColorBrush;
            if(scb==null || scb.IsFrozen)
            {
                Color start=scb!=null?scb.Color:Colors.Transparent;
                scb=new SolidColorBrush(start);
                border.BorderBrush=scb;
            }
            scb.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(C(hex),TimeSpan.FromMilliseconds(ms)));
        }
        internal static void RevealOnRender(Window w, FrameworkElement target, double dy=6, int ms=150)
        {
            w.ContentRendered+=delegate { SlideIn(target,0,dy,ms,0.72); };
        }
        private static void RemoveCachedIcon(string path)
        {
            iconUsage.Remove(images[path].Position);
            images.Remove(path);
        }
        internal static void InvalidateIconCache(string path = null)
        {
            if (path == null)
            {
                images.Clear();
                iconUsage.Clear();
                return;
            }
            path = AppCatalog.Packaged(path) ? path : System.IO.Path.GetFullPath(path);
            foreach (var pair in images.ToArray())
                if (String.Equals(pair.Key, path, StringComparison.OrdinalIgnoreCase) ||
                    (pair.Value.SourceFile != null && String.Equals(pair.Value.SourceFile.FullName, path, StringComparison.OrdinalIgnoreCase)))
                    RemoveCachedIcon(pair.Key);
        }
        private static bool MatchesIconFile(FileInfo saved)
        {
            var current = new FileInfo(saved.FullName);
            return current.Exists && current.Length == saved.Length && current.LastWriteTimeUtc == saved.LastWriteTimeUtc;
        }
        private static ImageSource LoadEntryImage(string path)
        {
            bool packaged = AppCatalog.Packaged(path);
            if (!packaged) path = System.IO.Path.GetFullPath(path);

            CachedIcon cached;
            if (images.TryGetValue(path, out cached))
            {
                if (packaged || (MatchesIconFile(cached.RequestedFile) &&
                    (cached.SourceFile == cached.RequestedFile || MatchesIconFile(cached.SourceFile))))
                {
                    iconUsage.Remove(cached.Position);
                    iconUsage.AddLast(cached.Position);
                    return cached.Image;
                }
                RemoveCachedIcon(path);
            }

            FileInfo requested = null, source = null;
            ImageSource image;
            if (packaged)
            {
                image = AppCatalog.PackagedIcon(path);
            }
            else
            {
                requested = new FileInfo(path);
                if (!requested.Exists) return null;
                string resolved = AppCatalog.IconSource(path);
                source = String.Equals(path, resolved, StringComparison.OrdinalIgnoreCase) ? requested : new FileInfo(resolved);
                if (!source.Exists) return null;
                string ext = source.Extension.ToLowerInvariant();
                if (ext == ".exe" || ext == ".lnk" || ext == ".ico")
                {
                    using (var icon = ext == ".ico" ? new System.Drawing.Icon(source.FullName, 48, 48) :
                        System.Drawing.Icon.ExtractAssociatedIcon(source.FullName))
                    {
                        if (icon == null) return null;
                        image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    }
                }
                else
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelWidth = 80;
                    bitmap.UriSource = new Uri(source.FullName, UriKind.Absolute);
                    bitmap.EndInit();
                    image = bitmap;
                }
            }
            if (image == null) return null;
            image.Freeze();
            if (source != null && source.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return image;
            if (images.Count >= IconCacheLimit) RemoveCachedIcon(iconUsage.First.Value);
            images.Add(path, new CachedIcon { Image = image, RequestedFile = requested, SourceFile = source, Position = iconUsage.AddLast(path) });
            return image;
        }
        internal static FrameworkElement EntryIcon(Entry e,double size=32)
        {
            string path = !String.IsNullOrWhiteSpace(e.IconPath) ? e.IconPath : e.Kind=="app"?e.Target:"";
            string symbol=e.Kind;
            if(String.IsNullOrWhiteSpace(e.IconPath) && e.Kind=="app")
            {
                if(String.Equals(e.Target,System.IO.Path.Combine(Environment.SystemDirectory,"notepad.exe"),StringComparison.OrdinalIgnoreCase))
                    {symbol="notepad";path="";}
                if(String.Equals(e.Target,System.IO.Path.Combine(Environment.SystemDirectory,"calc.exe"),StringComparison.OrdinalIgnoreCase))
                    {symbol="calculator";path="";}
            }
            if (path.Length>0)
            {
                ImageSource image;
                try { image = LoadEntryImage(path); }
                catch (Exception) { image = null; }
                if(image!=null)
                {
                    // Clean unboxed icon container (keeps Border -> Image contract for Tests.cs)
                    var frame=new Border {
                        Child=new Image { Source=image, Width=size*0.84, Height=size*0.84, Stretch=Stretch.Uniform },
                        Background=Brushes.Transparent,
                        BorderThickness=new Thickness(0),
                        CornerRadius=new CornerRadius(size*0.22),
                        Width=size, Height=size,
                        SnapsToDevicePixels=true
                    };
                    return frame;
                }
            }
            if(e.Kind=="system") { if(e.Target=="play" || e.Target=="mute") symbol=e.Target; }
            if(e.Kind=="folder") symbol="folder";
            if(e.Kind=="web") symbol="web";
            if(e.Kind=="file") symbol="file";
            if(e.Target=="91+69") symbol="explorer";
            if(e.Target=="91+16+83") symbol="shot";
            // Calm monochrome glyph inside subtle borderless translucent squircle
            var b=new Border {
                Child=Glyph(symbol,size*0.54,"#C8CDD6",1.55),
                Background=B("#0DFFFFFF"),
                BorderThickness=new Thickness(0),
                CornerRadius=new CornerRadius(size*0.24),
                Width=size, Height=size,
                SnapsToDevicePixels=true
            };
            return b;
        }
        internal static Grid Search(TextBox input, string placeholder, string shortcutHint=null)
        {
            var grid=new Grid();
            input.Padding=new Thickness(32,0,shortcutHint!=null?56:28,0);
            var hint=Margin(T(placeholder,12.5,Muted),33);
            var icon=Margin(Glyph("search",14,Muted,1.55),10);
            icon.HorizontalAlignment=HorizontalAlignment.Left;
            hint.IsHitTestVisible=icon.IsHitTestVisible=false;
            grid.Children.Add(input);grid.Children.Add(icon);grid.Children.Add(hint);
            FrameworkElement badge=null;
            if(!String.IsNullOrEmpty(shortcutHint))
            {
                badge=Right(Margin(T(shortcutHint,10.5,Dim),0,0,10));
                badge.IsHitTestVisible=false;
                grid.Children.Add(badge);
            }
            var clear=Right(IconBtn("close","清空搜索",delegate {input.Clear(); input.Focus();},12));
            clear.Width=26; clear.Height=26; clear.Margin=new Thickness(0,0,4,0);
            clear.Visibility=Visibility.Collapsed;
            grid.Children.Add(clear);
            input.TextChanged+=delegate {
                bool empty = input.Text.Length==0;
                hint.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
                clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
                if(badge!=null) badge.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            };
            AutomationProperties.SetName(input,placeholder);
            return grid;
        }
        internal static void WindowBase(Window w,string title,double width,double height,bool main,Action<bool> onBackdrop=null)
        {
            w.Title=title;
            w.FontFamily=Font;w.FontSize=13;w.Foreground=B(Text);w.Background=Brushes.Transparent;
            w.AllowsTransparency=false;
            w.Icon=Mark.Logo(true);
            w.UseLayoutRounding=true;
            w.SnapsToDevicePixels=true;
            TextOptions.SetTextFormattingMode(w,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(w,TextRenderingMode.Grayscale);
            w.Width=Math.Min(width,SystemParameters.WorkArea.Width);
            w.Height=Math.Min(height,SystemParameters.WorkArea.Height);
            w.WindowStyle=WindowStyle.None;
            w.WindowStartupLocation=main?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner;
            w.ResizeMode=main?ResizeMode.CanResize:ResizeMode.NoResize;
            WindowChrome.SetWindowChrome(w,new WindowChrome { CaptionHeight=0,GlassFrameThickness=new Thickness(-1),
                ResizeBorderThickness=new Thickness(main?6:0), UseAeroCaptionButtons=false, CornerRadius=new CornerRadius(0) });
            w.SourceInitialized+=delegate {
                bool active = ApplyBackdrop(w, main ? 0x58111317u : 0x6A111317u);
                if (onBackdrop != null) onBackdrop(active);
            };
        }
        internal static void Drag(FrameworkElement zone,Window window,bool maximize=false)
        {
            zone.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs args) {
                if(args.ClickCount==2 && maximize)
                    window.WindowState=window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
                else if(args.LeftButton==MouseButtonState.Pressed) window.DragMove();
            };
        }
    }
}
