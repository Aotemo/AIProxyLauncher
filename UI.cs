using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;

partial class Launcher {
    static Stream Resource(string name){return typeof(Launcher).Assembly.GetManifestResourceStream(name);}
    static bool Dark,Manage,Restart,Busy;
    static int Generation;
    static CancellationTokenSource Active;
    static readonly Dictionary<string,string> Palette=new Dictionary<string,string>{
        {"#F6F9FF","#191F36"},{"#FAFBFF","#191D31"},{"#ECEEFF","#242944"},{"#FEFFFFFF","#FE2B314C"},
        {"#FBFCFF","#414865"},{"#DCE2F3","#41496B"},{"#FAF9FF","#343A59"},
        {"#E8E7FF","#40476A"},{"#DEDEFC","#383F61"},{"#181E3D","#F2F4FF"},
        {"#18203A","#F2F4FF"},{"#323858","#DFE5FF"},{"#68748B","#B8C0DF"},
        {"#596482","#B8C0DF"},{"#53617F","#C3CBEB"},{"#586583","#C3CBEB"},
        {"#7883A4","#A6B1D6"},{"#414D70","#D1D8FA"},{"#5042AF","#C5BCFF"},
        {"#5447C9","#C5BCFF"},{"#594ACA","#C5BCFF"},{"#5546F5","#D3CAFF"}
    };
    static string ColorFor(string value){return Dark&&Palette.ContainsKey(value)?Palette[value]:value;}
    static bool IsDark(){
        if(Theme!="系统")return Theme=="深色";
        try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;}
        catch{return false;}
    }
    static Window CreateWindow(){
        Dark=IsDark();
        string xaml;
        using(var r=new StreamReader(Resource("Chooser.xaml")))xaml=r.ReadToEnd();
        if(Dark)foreach(var kv in Palette)xaml=xaml.Replace(kv.Key,kv.Value);
        Window ui=(Window)System.Windows.Markup.XamlReader.Parse(xaml);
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



        return ui;
    }
    static string SelectedProfile="default";
    static Profile FooterProfile(){return Profiles.FirstOrDefault(p=>p.Id==SelectedProfile)??Profiles.First(p=>p.Id=="default");}
    static void Status(Window ui,string text,string color){
        var label=(TextBlock)ui.FindName("Status");
        label.Text=text;label.ToolTip=text;
        ((System.Windows.Shapes.Ellipse)ui.FindName("Dot")).Fill=Ink(color);
    }
    static void Endpoint(Window ui,Profile route){
        var text=(TextBlock)ui.FindName("Endpoint");
        text.Text=(Profiles.Count==1?"HTTP":route.Name+" ▾")+"   "+route.Host+":"+route.Port;
        text.ToolTip="选择要监测的代理，点击左侧状态测试连接\n"+route.Address;
    }
    static void Reopen(Window ui){Restart=true;ui.Close();}
    static void Refresh(Window ui){
        Generation++;
        Populate(ui,Manage,key=>Launch(ui,Apps.Single(a=>a.Id==key)));
        Endpoint(ui,FooterProfile());
        Status(ui,"正在检测端口","#8894AD");
        if(ui.IsVisible)Monitor(ui,Generation);
    }
    static string ProcessState(Entry e){
        try{
            string exe=Resolve(e);
            foreach(var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){
                using(proc){
                    try{if(proc.SessionId==Session&&String.Equals(proc.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return "运行中";}
                    catch{}
                }
            }
            return "";
        }catch{return "路径失效";}
    }
    static async void Monitor(Window ui,int generation){
        var labels=((WrapPanel)ui.FindName("Cards")).Children.Cast<UIElement>()
            .Select(c=>c is Border?((Border)c).Child as Canvas:c is Button?((Button)c).Content as Canvas:null).Where(c=>c!=null).SelectMany(c=>c.Children.OfType<TextBlock>())
            .Where(l=>l.Tag is Entry).ToList();
        var entries=labels.Select(l=>(Entry)l.Tag).ToArray();
        var route=FooterProfile();
        while(ui.IsVisible&&generation==Generation&&!Busy){
            try{
                var states=await Task.Run(()=>entries.Select(ProcessState).ToArray());
                if(!ui.IsVisible||generation!=Generation||Busy)return;
                for(int i=0;i<labels.Count;i++){
                    var e=entries[i];string state=states[i];
                    labels[i].Text=Manage?(state=="路径失效"?state:(state==""?"":state+" · ")+(e.Mode==0?"原设置":e.Route.Name)):state;
                    labels[i].Foreground=Ink(state=="路径失效"?"#DD8442":state!=""?"#0CAF83":"#68748B");
                }
                var watch=Stopwatch.StartNew();
                bool ready=await Task.Run(()=>PortReady(route,900));
                if(!ui.IsVisible||generation!=Generation||Busy)return;
                Status(ui,ready?"代理端口可用 · "+watch.ElapsedMilliseconds+" ms":"代理端口未连接",ready?"#0CAF83":"#DE882A");
            }catch(Exception ex){Log(ex.Message);return;}
            await Task.Delay(4000);
        }
    }
    static async void Launch(Window ui,Entry e){
        if(Busy)return;
        Busy=true;Generation++;
        var button=(Button)ui.FindName("Manage");
        var list=(ScrollViewer)ui.FindName("List");
        var heading=(TextBlock)ui.FindName("Heading");
        list.IsEnabled=false;ui.AllowDrop=false;
        button.Content="取消";
        heading.Text="正在启动 "+e.Label;heading.MaxWidth=380;heading.TextTrimming=TextTrimming.CharacterEllipsis;
        Endpoint(ui,e.Route);
        using(Active=new CancellationTokenSource()){
            var token=Active.Token;
            Action<string> progress=text=>ui.Dispatcher.Invoke(new Action(()=>{
                Status(ui,text,"#7862ED");
                if(text=="正在启动…"||text=="正在激活已有窗口…")button.IsEnabled=false;
            }));
            while(true){
                string error=await Task.Run(()=>Run(e,false,progress,token));
                if(error==""){Busy=false;ui.Close();return;}
                button.IsEnabled=true;
                if(token.IsCancellationRequested||MessageBox.Show(ui,error+"\n\n是否重试？","启动未完成",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)break;
            }
        }
        Busy=false;Active=null;list.IsEnabled=true;ui.AllowDrop=true;Refresh(ui);
    }
    static void Preview(Window ui,string file){
        var content=(FrameworkElement)ui.Content;
        content.Measure(new Size(592,(int)ui.Height));content.Arrange(new Rect(0,0,592,(int)ui.Height));content.UpdateLayout();
        var bmp=new RenderTargetBitmap(592,(int)ui.Height,96,96,PixelFormats.Pbgra32);
        bmp.Render(content);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var output=File.Create(file))encoder.Save(output);
    }
    static void Choose(bool preview){
        Manage=preview&&Array.IndexOf(Environment.GetCommandLineArgs(),"--manage")>=0;
        do{
            Restart=false;
            var ui=CreateWindow();
            Refresh(ui);
            if(preview){
                bool ready=PortReady(FooterProfile(),900);
                Status(ui,ready?"代理端口可用":"代理端口未连接",ready?"#0CAF83":"#DE882A");
                Preview(ui,(Manage?"Manage":"Preview")+(Dark?"Dark":"")+".png");return;
            }
            var action=(Button)ui.FindName("Manage");
            action.Click+=delegate{
                if(Busy){Active.Cancel();return;}
                Manage=!Manage;Refresh(ui);((ScrollViewer)ui.FindName("List")).ScrollToTop();
            };
            var endpoint=(TextBlock)ui.FindName("Endpoint");
            endpoint.Cursor=Cursors.Hand;
            endpoint.MouseLeftButtonUp+=delegate{
                if(Busy)return;
                var menu=new ContextMenu();
                foreach(var p in Profiles)MenuAction(menu,p.Name+" · "+p.Address,()=>{SelectedProfile=p.Id;Refresh(ui);});
                menu.PlacementTarget=endpoint;menu.IsOpen=true;
            };
            var status=(TextBlock)ui.FindName("Status");
            status.Cursor=Cursors.Hand;status.MouseLeftButtonUp+=delegate{if(!Busy)TestRoute(ui,FooterProfile(),"");};
            ((Button)ui.FindName("Quit")).Click+=delegate{ui.Close();};
            ((Button)ui.FindName("Min")).Click+=delegate{ui.WindowState=WindowState.Minimized;};
            ui.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)ui.Close();};
            ui.MouseLeftButtonDown+=(s,e)=>{if(e.GetPosition(ui).Y<124&&e.LeftButton==MouseButtonState.Pressed)ui.DragMove();};
            ui.AllowDrop=true;
            ui.Drop+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))AddFiles(ui,(string[])e.Data.GetData(DataFormats.FileDrop));};
            ui.Closing+=(s,e)=>{if(Busy){e.Cancel=true;if(action.IsEnabled)Active.Cancel();}};
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
            timer.Tick+=delegate{
                if(Wake!=null&&Wake.WaitOne(0)){ui.WindowState=WindowState.Normal;ui.Activate();}
            };
            ui.Loaded+=delegate{
                timer.Start();Monitor(ui,Generation);
                if(Notice!=""){MessageBox.Show(ui,Notice);Notice="";}
            };
            ui.ShowDialog();timer.Stop();Generation++;
        }while(Restart);
    }
}
