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
                // Continuous smoked-obsidian frosted-glass squircle (64x64 grid, ~4% outer breathing margin)
                var vesselBg = new LinearGradientBrush(
                    Color.FromRgb(43, 47, 55),
                    Color.FromRgb(15, 17, 21),
                    new Point(0.22, 0), new Point(0.78, 1));
                var outer = new RectangleGeometry(new Rect(2.5, 2.5, 59, 59), 14.5, 14.5);
                dc.DrawGeometry(vesselBg, new Pen(new SolidColorBrush(Color.FromArgb(148, 0, 0, 0)), 0.9), outer);

                dc.PushClip(outer);
                // Soft top-left radial glass sheen
                var sheen = new RadialGradientBrush {
                    Center = new Point(0.26, 0.14),
                    GradientOrigin = new Point(0.26, 0.14),
                    RadiusX = 0.72,
                    RadiusY = 0.62
                };
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 255, 255), 0));
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(12, 255, 255, 255), 0.46));
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
                dc.DrawRectangle(sheen, null, new Rect(0, 0, 64, 64));

                // Subtle cool bottom ambient bounce
                var bounce = new RadialGradientBrush {
                    Center = new Point(0.5, 1.04),
                    GradientOrigin = new Point(0.5, 1.04),
                    RadiusX = 0.62,
                    RadiusY = 0.36
                };
                bounce.GradientStops.Add(new GradientStop(Color.FromArgb(18, 214, 224, 240), 0));
                bounce.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
                dc.DrawRectangle(bounce, null, new Rect(0, 0, 64, 64));
                dc.Pop();

                // Razor-thin translucent glass inner rim bevel
                var rim = new LinearGradientBrush(
                    Color.FromArgb(74, 255, 255, 255),
                    Color.FromArgb(14, 255, 255, 255),
                    90);
                var innerRim = new RectangleGeometry(new Rect(3.2, 3.2, 57.6, 57.6), 13.8, 13.8);
                dc.DrawGeometry(null, new Pen(rim, 1.0), innerRim);

                if (detailed)
                {
                    // Faint machined dial ring for optical depth at 32px+
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)), 0.85),
                        new Point(32, 32), 20.5, 20.5);
                }

                // Sculpted dual-facet platinum delta glyph (single solid base prevents sub-pixel seam)
                var platinum = new LinearGradientBrush(
                    Color.FromRgb(251, 252, 254),
                    Color.FromRgb(204, 211, 222),
                    90);
                var rightFacet = new LinearGradientBrush(
                    Color.FromRgb(220, 226, 236),
                    Color.FromRgb(154, 163, 178),
                    90);

                string fullDelta = detailed
                    ? "M31.2,15.6 Q32,14 32.8,15.6 L47.2,44.4 Q48.2,46.4 46.2,45.5 L32.6,39.2 Q32,38.9 31.4,39.2 L17.8,45.5 Q15.8,46.4 16.8,44.4 Z"
                    : "M31.1,14.5 Q32,12.8 32.9,14.5 L48.4,45.2 Q49.4,47.2 47.2,46.3 L32.6,39.6 Q32,39.3 31.4,39.6 L16.8,46.3 Q14.6,47.2 15.6,45.2 Z";
                string shadowHalf = detailed
                    ? "M32,14.8 Q32.4,14.8 32.8,15.6 L47.2,44.4 Q48.2,46.4 46.2,45.5 L32.6,39.2 Q32.3,39.05 32,39.05 Z"
                    : "M32,13.6 Q32.5,13.7 32.9,14.5 L48.4,45.2 Q49.4,47.2 47.2,46.3 L32.6,39.6 Q32.3,39.45 32,39.45 Z";

                dc.DrawGeometry(platinum, null, Geometry.Parse(fullDelta));
                dc.DrawGeometry(rightFacet, null, Geometry.Parse(shadowHalf));

                if (detailed)
                {
                    // Subtle center crest highlight along the machined ridge
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), 0.7),
                        new Point(32, 15.8), new Point(32, 38.8));
                }
            }
            DrawingImage image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }
    }
}
