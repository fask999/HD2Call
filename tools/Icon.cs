using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HD2Call
{
    static class IconForge
    {
        static void Background(string file,bool banner)
        {
            int h=banner?58:312;
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White,null,new Rect(0,0,493,h));
                if(banner)
                {
                    dc.DrawImage(Mark.Logo(),new Rect(443,10,36,36));
                    dc.DrawRectangle(Brushes.LightGray,null,new Rect(0,h-1,493,1));
                }
                else
                {
                    dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(22, 25, 29), Color.FromRgb(12, 14, 16), 80), null, new Rect(0, 0, 161, h));
                    dc.DrawImage(Mark.Logo(true), new Rect(53, 97, 54, 54));
                    var text = new FormattedText("HD2Call", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 21,
                        new SolidColorBrush(Color.FromRgb(242, 241, 233)), 1.0);
                    dc.DrawText(text, new Point((161 - text.Width) / 2, 160));
                }
            }
            var bmp=new RenderTargetBitmap(493,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(v);
            var encoder=new BmpBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bmp,PixelFormats.Bgr24,null,0)));
            using(Stream output=File.Create(file)) encoder.Save(output);
        }
        [STAThread] static void Main(string[] args)
        {
            Background("build/dialog.bmp",false);
            Background("build/banner.bmp",true);
            int[] sizes = {16,20,24,32,40,48,64,128,256};
            using (var file = new BinaryWriter(File.Create(args[0])))
            using (var data = new MemoryStream())
            {
                file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
                foreach (int size in sizes)
                {
                    var v = new DrawingVisual();
                    using (var dc = v.RenderOpen()) dc.DrawImage(Mark.Logo(size >= 32),new Rect(0,0,size,size));
                    var bmp = new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
                    bmp.Render(v);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bmp));
                    int pos = (int)data.Length;
                    encoder.Save(data);
                    file.Write((byte)size); file.Write((byte)size); file.Write((short)0); file.Write((short)1);
                    file.Write((short)32); file.Write((int)data.Length - pos); file.Write(6+16*sizes.Length+pos);
                }
                file.Write(data.ToArray());
            }
        }
    }
}
