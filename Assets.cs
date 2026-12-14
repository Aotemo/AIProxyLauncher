using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
class Assets {
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)] static extern int SHDefExtractIcon(string path, int index, uint flags, out IntPtr big, IntPtr small,uint size);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    static byte[] Png(BitmapSource img) {
        var e=new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(img));
        using(var ms=new MemoryStream()){e.Save(ms);return ms.ToArray();}
    }
    static Brush Grad(string a,string b,double deg) {
        return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),deg);
    }
    static byte[] Mark(int size) {
        var v=new DrawingVisual();
        using(var d=v.RenderOpen()){
            d.PushTransform(new ScaleTransform(size/128.0,size/128.0));
            d.DrawRoundedRectangle(Grad("#7385FF","#4722D1",62),null,new Rect(2,2,124,124),32,32);
            d.DrawGeometry(Grad("#46E8EF","#92FFF2",28),null,Geometry.Parse("M 21,90 L 53,58 70,75 38,107 Q 34,111 30,107 L 21,98 Q 17,94 21,90 Z"));
            d.DrawGeometry(Grad("#B2AEFF","#7466F9",90),null,Geometry.Parse("M 51,66 L 101,28 66,83 51,93 Z"));
            d.DrawGeometry(Brushes.White,null,Geometry.Parse("M 21,54 L 98,24 Q 108,20 105,31 L 81,106 Q 79,112 74,105 L 61,78 91,40 51,68 21,60 Q 14,57 21,54 Z"));
            d.Pop();
        }
        var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(v);return Png(bmp);
    }
    [STAThread] static void Main(string[] args) {
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        using(var w=new BinaryWriter(File.Create("Launcher.ico"))){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int off=6+16*sizes.Length;
            foreach(int n in sizes){
                var data=Mark(n);
                w.Write((byte)n);w.Write((byte)n);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(data.Length);w.Write(off);
                long pos=w.BaseStream.Position;w.BaseStream.Position=off;w.Write(data);off+=data.Length;w.BaseStream.Position=pos;
            }
        }
        File.WriteAllBytes("Mark.png",Mark(256));
        for(int i=0;i<args.Length;i++){
            IntPtr h;
            if(SHDefExtractIcon(args[i],0,0,out h,IntPtr.Zero,128)!=0 || h==IntPtr.Zero)throw new Exception(args[i]);
            File.WriteAllBytes(i==0?"ChatGPT.png":"AGY.png",Png(Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions())));
            DestroyIcon(h);
        }
    }
}
