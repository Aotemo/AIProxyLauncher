using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

partial class Launcher {
    class Entry {
        public string Key;
        public int Mode;
        public bool BuiltIn {get{return Key=="ChatGPT" || Key=="Antigravity";}}
        public string Label {get{return BuiltIn?Key:Path.GetFileNameWithoutExtension(Key);}}
    }
    static List<Entry> Apps=new List<Entry>();
    static string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AIProxyLauncher","apps.xml");
    static string[] Modes={"普通启动","代理 · 环境变量","代理 · Chromium"};
    static bool ValidPath(string path) {
        return !String.IsNullOrEmpty(path) && path.Length>3 && path[1]==':' && path[2]=='\\'
            && path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
            && !String.Equals(Path.GetFullPath(path),typeof(Launcher).Assembly.Location,StringComparison.OrdinalIgnoreCase);
    }
    static void LoadApps() {
        Apps.Clear();
        Apps.Add(new Entry{Key="ChatGPT",Mode=2});
        Apps.Add(new Entry{Key="Antigravity",Mode=2});
        if(!File.Exists(Config))return;
        foreach(var item in XElement.Load(Config).Elements("app")){
            var e=new Entry{Key=(string)item.Attribute("key"),Mode=(int)item.Attribute("mode")};
            if(e.Mode<0 || e.Mode>2)continue;
            if(e.BuiltIn)Apps.First(a=>a.Key==e.Key).Mode=e.Mode==0?0:2;
            else if(ValidPath(e.Key)&&!Apps.Any(a=>String.Equals(a.Key,e.Key,StringComparison.OrdinalIgnoreCase)))Apps.Add(e);
        }
    }
    static void SaveApps(){
        Directory.CreateDirectory(Path.GetDirectoryName(Config));
        var xml=new XElement("apps",Apps.Select(a=>new XElement("app",new XAttribute("key",a.Key),new XAttribute("mode",a.Mode))));
        string tmp=Config+"."+Guid.NewGuid()+".tmp";
        try {
            xml.Save(tmp);
            if(File.Exists(Config))File.Replace(tmp,Config,null);
            else File.Move(tmp,Config);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
    static string RunCustom(Entry e,bool check){
        if(!ValidPath(e.Key)||!File.Exists(e.Key))throw new Exception("应用已移动或不存在，请移除后重新添加。");
        if(e.Mode!=0)WaitProxy();
        if(!check)using(Process.Start(StartInfo(e.Key,e.Mode))){}
        return "";
    }
    static ImageSource Logo(Entry e){
        if(!e.BuiltIn && File.Exists(e.Key)){
            try{
                using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(e.Key))
                    return System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            }catch{}
        }
        using(var stream=Resource(e.Key=="ChatGPT"?"ChatGPT.png":e.Key=="Antigravity"?"AGY.png":"Mark.png"))
            return BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    }
    static SolidColorBrush Ink(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    static void Put(Canvas c,UIElement child,double x,double y){
        Canvas.SetLeft(child,x);Canvas.SetTop(child,y);c.Children.Add(child);
    }
    static TextBlock Label(string text,double size,string color,double width){
        return new TextBlock{Text=text,FontSize=size,Foreground=Ink(color),Width=width,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static Button ActionButton(Window ui,string text,double width){
        return new Button{Content=text,Style=(Style)ui.FindResource("Tile"),Width=width,Height=36,Foreground=Ink("#5447C9"),FontSize=13};
    }
    static void Populate(Window ui,bool manage,Action<string> launch){
        var panel=(WrapPanel)ui.FindName("Cards");
        var scroll=(ScrollViewer)ui.FindName("List");
        var root=(Canvas)ui.FindName("Root");
        var action=(Button)ui.FindName("Manage");
        action.Content=manage?"完成":"管理应用";
        ((TextBlock)ui.FindName("Heading")).Text=manage?"管理应用":"选择要启动的应用";
        double height=manage?298:Apps.Count>2?362:184;
        height=Math.Min(height,Math.Max(180,SystemParameters.WorkArea.Height-225));
        double change=height-scroll.Height;
        ui.Height=height+208;root.Height=ui.Height-30;scroll.Height=height;
        if(ui.IsVisible)ui.Top=Math.Max(SystemParameters.WorkArea.Top,ui.Top-change/2);
        panel.Children.Clear();
        if(manage){
            var tools=new Canvas{Width=508,Height=72};
            var add=ActionButton(ui,"＋ 添加应用",116);
            Put(tools,add,7,6);
            Put(tools,Label("添加本机 .exe 文件，设置自动保存",13,"#49547A",355),138,15);
            Put(tools,Label("普通启动沿用原设置。切换模式后，请完全退出对应应用再启动。",12,"#596482",500),8,50);
            panel.Children.Add(tools);
            add.Click+=delegate{
                var pick=new Microsoft.Win32.OpenFileDialog{Filter="Windows 应用 (*.exe)|*.exe",CheckFileExists=true,Title="选择要添加的应用"};
                if(pick.ShowDialog(ui)!=true)return;
                string file=pick.FileName;
                if(!ValidPath(file)){MessageBox.Show(ui,"请选择其他本机应用。");return;}
                foreach(var current in Apps){
                    string existing=current.Key;
                    if(current.BuiltIn){try{existing=Locate(current.Key);}catch{continue;}}
                    if(String.Equals(existing,file,StringComparison.OrdinalIgnoreCase)){MessageBox.Show(ui,"此应用已在列表中。");return;}
                }
                var item=new Entry{Key=file,Mode=1};
                Apps.Add(item);
                try{SaveApps();}catch(Exception ex){Apps.Remove(item);MessageBox.Show(ui,ex.Message);return;}
                Populate(ui,true,launch);scroll.ScrollToEnd();
            };
        }
        foreach(var e in Apps){
            var box=new Canvas{Width=manage?494:242,Height=manage?56:160,ToolTip=e.Key};
            int size=manage?32:54;
            var image=new Image{Source=Logo(e),Width=size,Height=size};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            Put(box,image,manage?13:19,manage?12:18);
            var title=Label(e.Label,manage?15:21,"#18203A",manage?192:201);
            title.FontWeight=FontWeights.SemiBold;title.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
            Put(box,title,manage?55:22,manage?16:85);
            if(!manage){
                var tile=ActionButton(ui,"",244);tile.Height=162;tile.Margin=new Thickness(5,8,5,8);
                tile.Content=box;
                System.Windows.Automation.AutomationProperties.SetName(tile,e.Label);
                Put(box,Label("↗",22,"#7883A4",32),200,17);
                Put(box,Label(e.Mode==0?Modes[0]:e.BuiltIn?"使用代理":Modes[e.Mode],13,e.Mode==0?"#68748B":"#594ACA",208),23,121);
                tile.Click+=delegate{launch(e.Key);};
                panel.Children.Add(tile);continue;
            }
            var row=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(13),Child=box,Margin=new Thickness(7,5,7,5)};
            panel.Children.Add(row);
            var options=new ComboBox{Width=157,Height=30,FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,
                ItemsSource=e.BuiltIn?new[]{"普通启动","使用代理"}:Modes,SelectedIndex=e.BuiltIn&&e.Mode==2?1:e.Mode,
                ToolTip="环境变量模式仅设置代理变量。Chromium 模式还会添加 --proxy-server 参数。"};
            Put(box,options,250,13);
            options.SelectionChanged+=delegate{
                int old=e.Mode;
                e.Mode=e.BuiltIn&&options.SelectedIndex==1?2:options.SelectedIndex;
                try{SaveApps();}catch(Exception ex){e.Mode=old;MessageBox.Show(ui,ex.Message);Populate(ui,true,launch);}
            };
            if(e.BuiltIn){Put(box,Label("内置",12,"#7783A1",50),433,19);continue;}
            var remove=new Button{Style=(Style)ui.FindResource("Small"),Content="移除",Width=60,Foreground=Ink("#A74658")};
            Put(box,remove,419,13);
            remove.Click+=delegate{
                int index=Apps.IndexOf(e);Apps.Remove(e);
                try{SaveApps();}catch(Exception ex){Apps.Insert(index,e);MessageBox.Show(ui,ex.Message);return;}
                Populate(ui,true,launch);
            };
        }
    }
}
