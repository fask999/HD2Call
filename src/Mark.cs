using System;
using System.Windows;
using System.Windows.Media;

namespace HD2Call
{
    internal static class Mark
    {
        internal static DrawingImage Logo(bool detailed = true)
        {
            var drawing = new DrawingGroup();
            using (DrawingContext dc = drawing.Open())
            {
                // 32x32 grid scaled x2 -> 64x64: chamfered muted glacier-blue badge (TR & BL cut 12px)
                var slateBlue = new LinearGradientBrush(Color.FromRgb(126, 166, 222), Color.FromRgb(79, 118, 178), 68);
                var shell = Geometry.Parse("M4,0 H52 L64,12 V60 Q64,64 60,64 H12 L0,52 V4 Q0,0 4,0 Z");
                dc.DrawGeometry(slateBlue, null, shell);

                var white = new SolidColorBrush(Color.FromRgb(245, 248, 252));
                var mist = new SolidColorBrush(Color.FromRgb(215, 229, 248));
                // Upper bold tactical chevron
                dc.DrawGeometry(white, null, Geometry.Parse("M12,25 L32,8 L52,25 L52,36 L32,19 L12,36 Z"));
                // Lower bold tactical chevron
                if (detailed)
                {
                    dc.DrawGeometry(mist, null, Geometry.Parse("M12,44 L32,27 L52,44 L52,55 L36,41.4 L36,46 L28,46 L28,41.4 L12,55 Z"));
                }
                else
                {
                    dc.DrawGeometry(mist, null, Geometry.Parse("M12,44 L32,27 L52,44 L52,55 L32,38 L12,55 Z"));
                }
            }
            DrawingImage image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }
    }
}
