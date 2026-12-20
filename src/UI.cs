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
        // Unified Low-Saturation Obsidian & Glacier Slate Blue Palette
        internal const string Base="#0C0E11", Sidebar="#101317", Panel="#16191F", PanelHover="#1D222A", Input="#0A0C0F",
            Line="#252A33", LineStrong="#363E4A", ControlEdge="#5E6978",
            Text="#ECEFF4", Sub="#A1AAB8", Muted="#828C9B", Dim="#5F6875",
            Gold="#7CA5DE", GoldLight="#8FB4E6", GoldDeep="#537BB3", InkDark="#F5F8FC",
            Accent="#7CA5DE", Blue="#7CA5DE", Mint="#56C296", Red="#DC7375", Amber="#D6A85E";

        internal static readonly string[] CategoryPalette = {
            "#7CA5DE", "#56C296", "#6AB8D9", "#D69868", "#9F92DA", "#D47E96", "#CBB16A", "#8D99A4"
        };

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
        private static readonly Geometry solidArrow = FrozenGeometry("M12,2.5 L21.5,12 H15.6 V21.5 H8.4 V12 H2.5 Z");
        internal static readonly FontFamily Font = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        internal static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI");

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        private static Geometry FrozenGeometry(string data)
        {
            var g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }
        internal static void Initialize(Application app)
        {
            using(var stream = typeof(UI).Assembly.GetManifestResourceStream("Theme.xaml"))
                app.Resources = (ResourceDictionary)XamlReader.Load(stream);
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
        internal static Brush Beam(string hex)
        {
            string key = "BEAM:" + hex;
            Brush brush;
            if(!brushes.TryGetValue(key, out brush))
            {
                Color c = C(hex);
                var g = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(220, c.R, c.G, c.B), 0.18));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(255, c.R, c.G, c.B), 0.5));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(220, c.R, c.G, c.B), 0.82));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
                g.Freeze();
                brushes[key] = brush = g;
            }
            return brush;
        }
        internal static Geometry ChamferedRect(double w, double h, double cutTR, double cutBL, double r = 4)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(r, 0), true, true);
                ctx.LineTo(new Point(Math.Max(r, w - cutTR), 0), true, false);
                ctx.LineTo(new Point(w, Math.Min(h, cutTR)), true, false);
                ctx.LineTo(new Point(w, Math.Max(cutTR, h - r)), true, false);
                ctx.QuadraticBezierTo(new Point(w, h), new Point(Math.Max(cutBL, w - r), h), true, false);
                ctx.LineTo(new Point(Math.Min(w, cutBL), h), true, false);
                ctx.LineTo(new Point(0, Math.Max(r, h - cutBL)), true, false);
                ctx.LineTo(new Point(0, r), true, false);
                ctx.QuadraticBezierTo(new Point(0, 0), new Point(r, 0), true, false);
            }
            g.Freeze();
            return g;
        }
        internal static T Margin<T>(T control, double left, double top=0, double right=0, double bottom=0) where T : FrameworkElement
        {
            control.Margin = new Thickness(left,top,right,bottom);
            return control;
        }
        internal static T Right<T>(T control) where T:FrameworkElement { control.HorizontalAlignment=HorizontalAlignment.Right; return control; }
        internal static T Center<T>(T control) where T:FrameworkElement { control.HorizontalAlignment=HorizontalAlignment.Center;return control; }
        internal static TextBlock T(string text, double size=13.5, string color=Text, bool bold=false)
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
        internal static Border Box(UIElement child,string bg, double rad=6, string border=null)
        {
            return new Border { Child=child, Background=B(bg), CornerRadius=new CornerRadius(rad),BorderBrush=border==null?null:B(border),
                BorderThickness=border==null?new Thickness(0):new Thickness(1), SnapsToDevicePixels=true };
        }
        internal static Border BoxBrush(UIElement child, Brush bg, double rad=6, Brush border=null)
        {
            return new Border { Child=child, Background=bg, CornerRadius=new CornerRadius(rad), BorderBrush=border,
                BorderThickness=border==null?new Thickness(0):new Thickness(1), SnapsToDevicePixels=true };
        }
        internal static Border Dot(string color, double size=7)
        {
            return new Border { Width=size,Height=size,CornerRadius=new CornerRadius(size),Background=B(color),VerticalAlignment=VerticalAlignment.Center };
        }
        internal static Border Divider(string color = Line) { return new Border { Height=1,Background=B(color) }; }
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
            {"plus","M12,4 V20 M4,12 H20"}, {"close","M5,5 L19,19 M19,5 L5,19"},
            {"max","M4,4 H20 V20 H4 Z"}, {"min","M4,12 H20"},
            {"restore","M5,8 H16 V19 H5Z M8,8 V5 H19 V16 H16"},
            {"search","M16,16 L21,21 M18,10.5 A7.5,7.5 0 1 1 3,10.5 A7.5,7.5 0 1 1 18,10.5Z"},
            {"all","M3,3 H10 V10 H3Z M14,3 H21 V10 H14Z M3,14 H10 V21 H3Z M14,14 H21 V21 H14Z"},
            {"folder","M2,7 V5 Q2,4 4,4 H9 L11.5,7 H20 Q22,7 22,9 V18 Q22,20 20,20 H4 Q2,20 2,18Z M2,10 H22"},
            {"scan","M3,8 V5 Q3,3 5,3 H8 M16,3 H19 Q21,3 21,5 V8 M3,16 V19 Q3,21 5,21 H8 M16,21 H19 Q21,21 21,19 V16 M2,12 H22 M7,8 H17 M7,16 H17"},
            {"edit","M4,16 L16,4 Q17.5,2.5 19,4 L20,5 Q21.5,6.5 20,8 L8,20 3,21Z M14,6 L18,10"},
            {"trash","M3,6 H21 M9,6 V3 H15 V6 M5,6 L6,19 Q6,21 8,21 H16 Q18,21 18,19 L19,6 M10,10 V17 M14,10 V17"},
            {"play","M21.5,12 A9.5,9.5 0 1 1 2.5,12 A9.5,9.5 0 1 1 21.5,12 M10,8 L16,12 10,16 Z"},
            {"run","M7,5 L19,12 7,19 Z"},
            {"pause","M21.5,12 A9.5,9.5 0 1 1 2.5,12 A9.5,9.5 0 1 1 21.5,12 M9,8 V16 M15,8 V16"},
            {"settings","M10,2 H14 L15,5 17,6 20,5 22,9 20,11 V13 L22,15 20,19 17,18 15,19 14,22 H10 L9,19 7,18 4,19 2,15 4,13 V11 L2,9 4,5 7,6 9,5 Z M15.5,12 A3.5,3.5 0 1 1 8.5,12 A3.5,3.5 0 1 1 15.5,12"},
            {"keys","M2,6 Q2,5 4,5 H20 Q22,5 22,7 V17 Q22,19 20,19 H4 Q2,19 2,17 Z M6,9 H6.2 M10,9 H10.2 M14,9 H14.2 M18,9 H18.2 M6,12 H6.2 M10,12 H10.2 M14,12 H14.2 M18,12 H18.2 M8,15 H16"},
            {"web","M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M2,12 H22 M12,2 Q3,12 12,22 Q21,12 12,2"},
            {"file","M5,3 H14 L20,9 V21 H5Z M14,3 V9 H20 M9,13 H16 M9,17 H14"},
            {"app","M3,4 H21 V20 H3 Z M3,9 H21 M7,6.5 H7.3"},
            {"notepad","M5,4 H19 V21 H5Z M9,2 V6 M15,2 V6 M9,10 H15 M9,14 H15 M9,18 H12"},
            {"calculator","M5,2 H19 Q20,2 20,4 V20 Q20,22 18,22 H6 Q4,22 4,20 V4 Q4,2 5,2 Z M8,6 H16 V9 H8Z M8,13 H8.2 M12,13 H12.2 M16,13 H16.2 M8,17 H8.2 M12,17 H12.2 M16,17 H16.2"},
            {"explorer","M3,4 H21 V20 H3 Z M3,9 H21 M8,9 V20 M6,6.5 H6.3"},
            {"system","M3,9 H7 L13,4 V20 L7,15 H3Z M16,9 Q19,12 16,15 M19,6 Q25,12 19,18"},
            {"mute","M3,9 H7 L13,4 V20 L7,15 H3Z M17,10 L22,15 M17,15 L22,10"},
            {"shot","M9,4 H4 V9 M15,4 H20 V9 M20,15 V20 H15 M9,20 H4 V15 M8,12 H16 M12,8 V16"},
            {"check","M4,12 L10,18 20,6"}, {"arrow","M12,20 V4 M5,11 L12,4 19,11"},
            {"chevron","M9,5 L16,12 9,19"}, {"back","M20,12 H4 M11,5 L4,12 11,19"},
            {"reset","M3,4 V10 H9 M3,10 A9,9 0 1 1 4,16"},
            {"info","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,16 V11.5 M12,8.2 H12.1"},
            {"warn","M12,3 L22,20 H2 Z M12,9.5 V14 M12,17 H12.1"},
            {"up","M12,19 V5 M6,11 L12,5 18,11"},
            {"down","M12,5 V19 M6,13 L12,19 18,13"},
            {"target","M12,3 V6 M12,18 V21 M3,12 H6 M18,12 H21 M19,12 A7,7 0 1 1 5,12 A7,7 0 1 1 19,12 M13.5,12 A1.5,1.5 0 1 1 10.5,12 A1.5,1.5 0 1 1 13.5,12"},
            {"eye","M2,12 Q12,3 22,12 Q12,21 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12"},
            {"eye-off","M3,3 L21,21 M10.6,5.2 Q12,5 12,5 Q17.5,5 22,12 Q20.4,14.5 18.6,16.1 M6.2,7.4 Q3.9,9.3 2,12 Q6.5,19 12,19 Q14.1,19 16,18.2 M9.9,9.9 A3,3 0 0 0 14.1,14.1"},
            {"move","M12,3 V21 M3,12 H21 M9,6 L12,3 15,6 M9,18 L12,21 15,18 M6,9 L3,12 6,15 M18,9 L21,12 18,15"}
        };
        internal static FrameworkElement Glyph(string key,double size=16,string color=Sub,double thickness=1.75)
        {
            var path = new Path { Data=Geometry.Parse(glyphs[key]), Stroke=B(color),StrokeThickness=thickness,StrokeLineJoin=PenLineJoin.Round,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round, Width=24,Height=24 };
            return new Viewbox { Child=path, Width=size, Height=size,VerticalAlignment=VerticalAlignment.Center };
        }
        internal static FrameworkElement SolidArrow(char direction, double size, string color)
        {
            var path = new Path { Data=solidArrow, Fill=B(color), Width=24, Height=24 };
            var vb = new Viewbox { Child=path, Width=size, Height=size, VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center };
            vb.RenderTransformOrigin = new Point(0.5, 0.5);
            vb.RenderTransform = new RotateTransform(direction=='A'?-90:direction=='S'?180:direction=='D'?90:0);
            return vb;
        }
        internal static Button Btn(object content, Action clicked, string style="normal")
        {
            Button b=new Button { Content=content, Tag=style };
            if (style=="primary")
            {
                b.Background=Grad("#668EC7", "#4D73AC");
                b.BorderBrush=B("#83A7DB");
                b.Foreground=B("#F6F8FC");
                b.FontWeight=FontWeights.SemiBold;
            }
            else if (style=="danger")
            {
                b.Background=Grad("#CC6468", "#AD4B50");
                b.BorderBrush=B("#DF8285");
                b.Foreground=B("#FFFFFF");
                b.FontWeight=FontWeights.SemiBold;
            }
            else if(style=="bare")
            {
                b.Background=b.BorderBrush=Brushes.Transparent; b.Padding=new Thickness(0);
            }
            if(clicked!=null) b.Click+=delegate{clicked();};
            return b;
        }
        internal static Button ButtonIcon(string key, string text, Action click, bool primary=false)
        {
            string ink = primary ? "#F6F8FC" : Text;
            string iconInk = primary ? "#F6F8FC" : Sub;
            var b=Btn(H(Glyph(key,15,iconInk,primary?2.1:1.9),Margin(T(text,13,ink,primary),7)),click,primary?"primary":"normal");
            AutomationProperties.SetName(b,text);
            return b;
        }
        internal static Button IconBtn(string key, string hint, Action clicked,double size=16,string color=Sub)
        {
            Button btn=Btn(Glyph(key,size,color),clicked,"bare");
            btn.Width=btn.Height=32;
            btn.ToolTip=hint;
            AutomationProperties.SetName(btn,hint);
            return btn;
        }
        internal static Border Pill(UIElement content, string hex, int bgAlpha=30, int borderAlpha=76, double rad=10)
        {
            var b=BoxBrush(content, Alpha(hex, (byte)bgAlpha), rad, Alpha(hex, (byte)borderAlpha));
            b.VerticalAlignment=VerticalAlignment.Center;
            return b;
        }
        internal static Border MiniKeycap(string label, double fontSize=11, string color=Text)
        {
            var t = Mono(label, fontSize, color, true);
            var box=new Border {
                Child=Margin(t, 7, 2, 7, 2.5),
                Background=Grad("#22262C", "#171A1F"),
                BorderBrush=B("#434B54"),
                BorderThickness=new Thickness(1, 1, 1, 2),
                CornerRadius=new CornerRadius(4),
                VerticalAlignment=VerticalAlignment.Center,
                SnapsToDevicePixels=true
            };
            return box;
        }
        internal static Border Keycap(char direction, KeycapState state, double size=26)
        {
            Brush bg;
            string border, arrowColor;
            double bottomLip = size >= 24 ? 2.2 : 1.5;
            Thickness borderThick = new Thickness(1, 1, 1, bottomLip);
            switch(state)
            {
                case KeycapState.Typed:
                    bg = Grad("#6C95CE", "#5279B2");
                    border = "#8BB1E6";
                    arrowColor = "#F7FAFE";
                    break;
                case KeycapState.Prefix:
                    bg = Grad("#1B2432", "#141C27");
                    border = "#3B5274";
                    arrowColor = "#92B6E8";
                    break;
                case KeycapState.Next:
                    bg = Grad("#1A222E", "#131922");
                    border = "#88AEE3";
                    arrowColor = Text;
                    borderThick = new Thickness(1.5, 1.5, 1.5, bottomLip);
                    break;
                case KeycapState.Confirm:
                    bg = Grad("#5EC89D", "#42A57E");
                    border = "#82D9B6";
                    arrowColor = "#0A2118";
                    break;
                case KeycapState.Dimmed:
                    bg = B("#14171C");
                    border = "#2B313D";
                    arrowColor = "#6F7989";
                    break;
                default:
                    bg = Grad("#21262E", "#181C22");
                    border = "#39414E";
                    arrowColor = "#E2E7F0";
                    break;
            }
            var arrow = SolidArrow(direction, size * 0.56, arrowColor);
            UIElement inner = arrow;
            if (state == KeycapState.Next)
            {
                var g = new Grid();
                g.Children.Add(arrow);
                g.Children.Add(new Border {
                    Height = 2,
                    Width = Math.Max(10, size * 0.48),
                    Background = B(Gold),
                    CornerRadius = new CornerRadius(1),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 1.5)
                });
                inner = g;
            }
            return new Border {
                Child = inner,
                Background = bg,
                BorderBrush = B(border),
                BorderThickness = borderThick,
                CornerRadius = new CornerRadius(size >= 24 ? 4.5 : 3.5),
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
        }
        internal static Border Keycap(char direction, bool accent, double size=26, bool filled=false, bool confirm=false)
        {
            KeycapState st = confirm ? KeycapState.Confirm : accent ? (filled ? KeycapState.Typed : KeycapState.Prefix) : KeycapState.Idle;
            return Keycap(direction, st, size);
        }
        internal static StackPanel Sequence(string code, Func<int, KeycapState> stateAt, double size=26, int popIndex=-1, bool wave=false)
        {
            StackPanel h=H();
            double gap = size >= 24 ? 4.5 : 3;
            for(int i=0;i<code.Length;i++)
            {
                KeycapState st = stateAt(i);
                var cap = Keycap(code[i], st, size);
                if(wave) PopDelayed(cap, 1.05, 115, i*18);
                else if(i==popIndex) Pop(cap, st == KeycapState.Typed ? 1.15 : 0.78, 110);
                h.Children.Add(Margin(cap,0,0,i==code.Length-1?0:gap));
            }
            return h;
        }
        internal static StackPanel Sequence(string code,int count=0,double size=26,bool filled=false,bool confirm=false,int popIndex=-1,bool wave=false)
        {
            return Sequence(code, delegate(int i) {
                if (confirm && i < count) return KeycapState.Confirm;
                if (i < count) return filled ? KeycapState.Typed : KeycapState.Prefix;
                return KeycapState.Idle;
            }, size, popIndex, wave);
        }
        internal static void Pop(FrameworkElement el, double fromScale=0.84, int ms=130)
        {
            PopDelayed(el, fromScale, ms, 0);
        }
        internal static void PopDelayed(FrameworkElement el, double fromScale=0.84, int ms=130, int delayMs=0)
        {
            el.RenderTransformOrigin=new Point(0.5,0.5);
            var st=new ScaleTransform(1,1);
            el.RenderTransform=st;
            var ease=new BackEase { EasingMode=EasingMode.EaseOut, Amplitude=0.35 };
            var ax=new DoubleAnimation(fromScale,1,TimeSpan.FromMilliseconds(ms)) { BeginTime=TimeSpan.FromMilliseconds(delayMs), EasingFunction=ease };
            var ay=new DoubleAnimation(fromScale,1,TimeSpan.FromMilliseconds(ms)) { BeginTime=TimeSpan.FromMilliseconds(delayMs), EasingFunction=ease };
            st.BeginAnimation(ScaleTransform.ScaleXProperty,ax);
            st.BeginAnimation(ScaleTransform.ScaleYProperty,ay);
        }
        internal static void GrowY(FrameworkElement el, int ms=140)
        {
            el.RenderTransformOrigin=new Point(0.5,0.5);
            var st=new ScaleTransform(1,0.25);
            el.RenderTransform=st;
            st.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.25,1,TimeSpan.FromMilliseconds(ms))
                { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut } });
        }
        internal static void GrowX(FrameworkElement el, int ms=145)
        {
            el.RenderTransformOrigin=new Point(0.5,0.5);
            var st=new ScaleTransform(0.2,1);
            el.RenderTransform=st;
            st.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.2,1,TimeSpan.FromMilliseconds(ms))
                { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut } });
        }
        internal static void SlideIn(FrameworkElement el, double dx=0, double dy=6, int ms=145, double fromOpacity=0.55)
        {
            var tt=new TranslateTransform(dx,dy);
            el.RenderTransform=tt;
            var ease=new CubicEase { EasingMode=EasingMode.EaseOut };
            if(dx!=0) tt.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(dx,0,TimeSpan.FromMilliseconds(ms)) { EasingFunction=ease });
            if(dy!=0) tt.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(dy,0,TimeSpan.FromMilliseconds(ms)) { EasingFunction=ease });
            if(fromOpacity<1) el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(fromOpacity,1,TimeSpan.FromMilliseconds(ms)) { EasingFunction=ease });
        }
        internal static void Shake(FrameworkElement el, double distance=5, int ms=130)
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
        internal static void NudgeX(FrameworkElement el, double to, int ms=120)
        {
            var tt=el.RenderTransform as TranslateTransform;
            if(tt==null) { tt=new TranslateTransform(); el.RenderTransform=tt; }
            tt.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms))
                { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut } });
        }
        internal static void FadeTo(FrameworkElement el, double to, int ms=115)
        {
            el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)));
        }
        internal static void BgTo(Border border, string hex, int ms=115)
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
        internal static void RevealOnRender(Window w, FrameworkElement target, double dy=7, int ms=160)
        {
            w.ContentRendered+=delegate { SlideIn(target,0,dy,ms,0.7); };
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
            // A shortcut fallback can gain a valid target icon without the shortcut itself changing.
            if (source != null && source.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return image;
            if (images.Count >= IconCacheLimit) RemoveCachedIcon(iconUsage.First.Value);
            images.Add(path, new CachedIcon { Image = image, RequestedFile = requested, SourceFile = source, Position = iconUsage.AddLast(path) });
            return image;
        }
        internal static FrameworkElement EntryIcon(Entry e,double size=32)
        {
            string path = !String.IsNullOrWhiteSpace(e.IconPath) ? e.IconPath : e.Kind=="app"?e.Target:"";
            string symbol=e.Kind, hex=Gold;
            if(String.IsNullOrWhiteSpace(e.IconPath) && e.Kind=="app")
            {
                if(String.Equals(e.Target,System.IO.Path.Combine(Environment.SystemDirectory,"notepad.exe"),StringComparison.OrdinalIgnoreCase))
                    {symbol="notepad";hex="#EAE9E0";path="";}
                if(String.Equals(e.Target,System.IO.Path.Combine(Environment.SystemDirectory,"calc.exe"),StringComparison.OrdinalIgnoreCase))
                    {symbol="calculator";hex="#5AC8F5";path="";}
            }
            if (path.Length>0)
            {
                ImageSource image;
                try { image = LoadEntryImage(path); }
                catch (Exception) { image = null; }
                if(image!=null)
                {
                    var frame=Box(new Image { Source=image, Width=size*0.76, Height=size*0.76, Stretch=Stretch.Uniform },
                        "#1B1F24", size*0.22, "#2C323A");
                    frame.Width=frame.Height=size;
                    return frame;
                }
            }
            if(e.Kind=="system") { hex="#9F92DA"; if(e.Target=="play" || e.Target=="mute") symbol=e.Target; }
            if(e.Kind=="folder") { symbol="folder"; hex="#CBB16A"; }
            if(e.Kind=="web") { symbol="web"; hex="#6AB8D9"; }
            if(e.Kind=="file") { symbol="file"; hex="#A1AAB8"; }
            if(e.Target=="91+69") { symbol="explorer"; hex=Mint; }
            if(e.Target=="91+16+83") { symbol="shot"; hex="#6AB8D9"; }
            // Tamed uniform titanium tile with subtle semantic icon tint
            var b=BoxBrush(Glyph(symbol,size*.56,hex,1.9), B("#1B1F24"), size*.22, B("#2C323A"));
            b.Width=b.Height=size;
            return b;
        }
        internal static Grid Search(TextBox input, string placeholder, string shortcutHint=null)
        {
            var grid=new Grid();
            input.Padding=new Thickness(34,0,shortcutHint!=null?68:30,0);
            var hint=Margin(T(placeholder,13,Muted),35);
            var icon=Margin(Glyph("search",15,Muted),11);
            icon.HorizontalAlignment=HorizontalAlignment.Left;
            hint.IsHitTestVisible=icon.IsHitTestVisible=false;
            grid.Children.Add(input);grid.Children.Add(icon);grid.Children.Add(hint);
            FrameworkElement badge=null;
            if(!String.IsNullOrEmpty(shortcutHint))
            {
                badge=Right(Margin(MiniKeycap(shortcutHint,10,Muted),0,0,8));
                badge.IsHitTestVisible=false;
                grid.Children.Add(badge);
            }
            var clear=Right(IconBtn("close","清空搜索",delegate {input.Clear(); input.Focus();},13));
            clear.Width=28; clear.Height=28; clear.Margin=new Thickness(0,0,4,0);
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
        internal static void WindowBase(Window w,string title,double width,double height,bool main)
        {
            w.Title=title;
            w.FontFamily=Font;w.FontSize=13.5;w.Foreground=B(Text);w.Background=B(Base);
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
            WindowChrome.SetWindowChrome(w,new WindowChrome { CaptionHeight=0,GlassFrameThickness=new Thickness(0),
                ResizeBorderThickness=new Thickness(main?6:0), UseAeroCaptionButtons=false, CornerRadius=new CornerRadius(0) });
            w.SourceInitialized+=delegate {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(w).Handle;
                    int pref = 2; // DWMWCP_ROUND on Windows 11
                    DwmSetWindowAttribute(hwnd, 33, ref pref, 4);
                }
                catch(Exception) { /* Older Windows falls back to crisp square frame. */ }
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
