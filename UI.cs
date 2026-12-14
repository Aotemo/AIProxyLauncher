using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
partial class Launcher {
    static Stream Resource(string name) {
        return typeof(Launcher).Assembly.GetManifestResourceStream(name);
    }
    static void Status(Window ui,bool ready) {
        ((TextBlock)ui.FindName("Status")).Text=ready?"代理端口可用":"代理端口未连接";
        ((System.Windows.Shapes.Ellipse)ui.FindName("Dot")).Fill=
            new SolidColorBrush(ready?Color.FromRgb(12,175,131):Color.FromRgb(222,136,42));
    }
    static async Task MonitorPort(Window ui) {
        while(ui.IsVisible) {
            bool ready=false;
            using(var tcp=new TcpClient()) {
                try {
                    var connect=tcp.ConnectAsync(IPAddress.Loopback,Port);
                    if(await Task.WhenAny(connect,Task.Delay(900))==connect) {
                        await connect;
                        ready=tcp.Connected;
                    }
                } catch (SocketException) {}
            }
            if(!ui.IsVisible) break;
            Status(ui,ready);
            await Task.Delay(4000);
        }
    }
    static string Choose(bool preview) {
        string selected=null;
        Window ui;
        using(var s=Resource("Chooser.xaml")) ui=(Window)System.Windows.Markup.XamlReader.Load(s);
        foreach(string entry in new[]{"Brand:Mark"}) {
            string[] parts=entry.Split(':');
            using(var s=Resource(parts[1]+".png")) {
                var img=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                ((Image)ui.FindName(parts[0])).Source=img;
                if(parts[0]=="Brand") ui.Icon=img;
            }
        }
        var waves=(Canvas)ui.FindName("Waves");
        for(int i=0;i<42;i++){
            double t=i/41.0;
            var fig=new PathFigure {StartPoint=new Point(169,179+24*t)};
            fig.Segments.Add(new BezierSegment(new Point(331,167-218*t),
                new Point(338,-39+265*t),new Point(583,128-87*t),true));
            var brush=new LinearGradientBrush();
            brush.StartPoint=new Point(0,0);brush.EndPoint=new Point(1,0);
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,126,94,255),.22));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(98,124,97,252),.60));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(110,20,204,212),1));
            waves.Children.Add(new System.Windows.Shapes.Path {
                Data=new PathGeometry(new[]{fig}),Stroke=brush,StrokeThickness=.85});
        }
        bool manage=preview && Array.IndexOf(Environment.GetCommandLineArgs(),"--manage")>=0;
        Action<string> launch=key=>{selected=key;ui.Close();};
        Populate(ui,manage,launch);
        ((Button)ui.FindName("Manage")).Click+=delegate{
            manage=!manage;
            Populate(ui,manage,launch);
            ((ScrollViewer)ui.FindName("List")).ScrollToTop();
        };
        ((Button)ui.FindName("Quit")).Click+=delegate {ui.Close();};
        ((Button)ui.FindName("Min")).Click+=delegate {ui.WindowState=WindowState.Minimized;};
        ui.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)ui.Close();};
        ui.MouseLeftButtonDown+=(s,e)=>{if(e.GetPosition(ui).Y<145 && e.LeftButton==MouseButtonState.Pressed)ui.DragMove();};
        if(preview){
            var content=(FrameworkElement)ui.Content;
            content.Measure(new Size(592,(int)ui.Height));content.Arrange(new Rect(0,0,592,(int)ui.Height));content.UpdateLayout();
            using(var tcp=new TcpClient()){
                try {tcp.Connect(IPAddress.Loopback,Port);} catch(SocketException){}
                Status(ui,tcp.Connected);
            }
            content.UpdateLayout();
            var bmp=new RenderTargetBitmap(592,(int)ui.Height,96,96,PixelFormats.Pbgra32);
            bmp.Render(content);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var output=File.Create(manage?"Manage.png":"Preview.png"))encoder.Save(output);
            return null;
        }
        ui.Loaded+=async delegate {await MonitorPort(ui);};
        ui.ShowDialog();
        return selected;
    }
}
