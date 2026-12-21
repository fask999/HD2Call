using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HD2Call
{
    static class IconForge
    {
        static void Background(string file, bool banner)
        {
            int h = banner ? 58 : 312;
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 493, h));
                if (banner)
                {
                    dc.DrawImage(Mark.Logo(true), new Rect(443, 11, 36, 36));
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226, 229, 234)), null, new Rect(0, h - 1, 493, 1));
                }
                else
                {
                    var side = new LinearGradientBrush(
                        Color.FromRgb(30, 33, 40),
                        Color.FromRgb(13, 15, 19),
                        new Point(0.15, 0), new Point(0.85, 1));
                    dc.DrawRectangle(side, null, new Rect(0, 0, 161, h));
                    dc.DrawImage(Mark.Logo(true), new Rect(50, 96, 60, 60));
                    var text = new FormattedText("HD2Call",
                        System.Globalization.CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                        19,
                        new SolidColorBrush(Color.FromRgb(242, 244, 248)),
                        1.0);
                    dc.DrawText(text, new Point((161 - text.Width) / 2, 168));
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)), null, new Rect(160, 0, 1, h));
                }
            }
            var bmp = new RenderTargetBitmap(493, h, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            var encoder = new BmpBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bmp, PixelFormats.Bgr24, null, 0)));
            using (Stream output = File.Create(file)) encoder.Save(output);
        }

        static void PreviewSheet(string file)
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 13, 16)), null, new Rect(0, 0, 920, 320));
                // Dark showcase tile
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(20, 22, 27)), null, new Rect(20, 20, 430, 280), 14, 14);
                // Light showcase tile
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(236, 239, 244)), null, new Rect(470, 20, 430, 280), 14, 14);

                int[] sizes = { 160, 64, 32, 16 };
                double[] xs = { 28, 212, 304, 364 };
                for (int t = 0; t < 2; t++)
                {
                    double bx = t == 0 ? 20 : 470;
                    var captionBrush = new SolidColorBrush(t == 0 ? Color.FromRgb(138, 146, 160) : Color.FromRgb(92, 99, 112));
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        int s = sizes[i];
                        var img = Mark.Logo(s >= 32);
                        double y = 20 + (248 - s) / 2.0;
                        dc.DrawImage(img, new Rect(bx + xs[i], y, s, s));
                        var lbl = new FormattedText(s + "px",
                            System.Globalization.CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight,
                            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                            11, captionBrush, 1.0);
                        dc.DrawText(lbl, new Point(bx + xs[i] + (s - lbl.Width) / 2.0, 266));
                    }
                }
            }
            var bmp = new RenderTargetBitmap(920, 320, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using (Stream output = File.Create(file)) encoder.Save(output);
        }

        [STAThread]
        static void Main(string[] args)
        {
            Background("build/dialog.bmp", false);
            Background("build/banner.bmp", true);
            PreviewSheet("build/icon_preview.png");
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            using (var file = new BinaryWriter(File.Create(args[0])))
            using (var data = new MemoryStream())
            {
                file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
                foreach (int size in sizes)
                {
                    var v = new DrawingVisual();
                    using (var dc = v.RenderOpen()) dc.DrawImage(Mark.Logo(size >= 32), new Rect(0, 0, size, size));
                    var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(v);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bmp));
                    int pos = (int)data.Length;
                    encoder.Save(data);
                    file.Write((byte)size); file.Write((byte)size); file.Write((short)0); file.Write((short)1);
                    file.Write((short)32); file.Write((int)data.Length - pos); file.Write(6 + 16 * sizes.Length + pos);
                }
                file.Write(data.ToArray());
            }
        }
    }
}
