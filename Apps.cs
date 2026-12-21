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
    static ImageSource Logo(Entry e){
        if(e.Icon!=""){try{return LoadIcon(e.Icon);}catch{}}
        if(!e.BuiltIn && File.Exists(e.Key)){
            try{
                using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(e.Key))
                    return System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            }catch{}
        }
        using(var stream=Resource(e.Key=="ChatGPT"?"ChatGPT.png":e.Key=="Antigravity"?"AGY.png":"Mark.png"))
            return BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    }
    static SolidColorBrush Ink(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(ColorFor(hex)));}
    static void Put(Canvas c,UIElement child,double x,double y){
        Canvas.SetLeft(child,x);Canvas.SetTop(child,y);c.Children.Add(child);
    }
    static TextBlock Label(string text,double size,string color,double width){
        return new TextBlock{Text=text,FontSize=size,Foreground=Ink(color),Width=width,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static Button ActionButton(Window ui,string text,double width){
        return new Button{Content=text,Style=(Style)ui.FindResource("Tile"),Width=width,Height=36,Foreground=Ink("#5447C9"),FontSize=13};
    }

    static ImageSource LoadIcon(string path){
        using(var file=File.OpenRead(path)){
            var img=new BitmapImage();
            img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=128;
            img.StreamSource=file;img.EndInit();img.Freeze();return img;
        }
    }
    static bool Commit(Window ui,Action change){
        var before=SettingsXml();
        try{change();SaveApps();return true;}
        catch(Exception ex){
            ParseSettings(before,true);Log(ex.Message);
            MessageBox.Show(ui,ex.Message,"未保存");return false;
        }
    }
    static HashSet<string> ExistingPaths(){
        var existing=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var e in Apps){try{existing.Add(e.BuiltIn?Locate(e.Key):e.Key);}catch{}}
        return existing;
    }
    static void AddFiles(Window ui,string[] files){
        var existing=ExistingPaths();
        var additions=new List<Entry>();
        foreach(string file in files){
            if(!ValidPath(file)||!File.Exists(file)||!existing.Add(Path.GetFullPath(file)))continue;
            additions.Add(new Entry{Key=file,Mode=1});
        }
        if(additions.Count==0){MessageBox.Show(ui,"请选择未添加过的本机 EXE 文件。");return;}
        Commit(ui,()=>Apps.AddRange(additions));
        Refresh(ui);((ScrollViewer)ui.FindName("List")).ScrollToEnd();
    }
    static void Reorder(Entry from,Entry to){
        int index=Apps.IndexOf(to);
        Apps.Remove(from);Apps.Insert(index,from);
    }
    static void DragHandle(Window ui,FrameworkElement grip,FrameworkElement target,Entry e){
        Point? start=null;
        grip.Cursor=Cursors.SizeAll;
        grip.ToolTip="拖动调整顺序";
        grip.PreviewMouseLeftButtonDown+=(s,a)=>start=a.GetPosition(ui);
        grip.PreviewMouseLeftButtonUp+=(s,a)=>start=null;
        grip.MouseMove+=(s,a)=>{
            if(a.LeftButton!=MouseButtonState.Pressed){start=null;return;}
            if(!start.HasValue||(a.GetPosition(ui)-start.Value).Length<6)return;
            start=null;
            DragDrop.DoDragDrop(grip,new DataObject("AIProxyLauncher.Entry",e.Id),DragDropEffects.Move);
        };
        target.AllowDrop=true;
        target.DragOver+=(s,a)=>{
            if(!a.Data.GetDataPresent("AIProxyLauncher.Entry"))return;
            a.Effects=DragDropEffects.Move;a.Handled=true;
            var scroll=(ScrollViewer)ui.FindName("List");
            double y=a.GetPosition(scroll).Y;
            if(y<24)scroll.LineUp();else if(y>scroll.ActualHeight-24)scroll.LineDown();
        };
        target.Drop+=(s,a)=>{
            if(!a.Data.GetDataPresent("AIProxyLauncher.Entry"))return;
            a.Handled=true;
            var from=Apps.FirstOrDefault(x=>x.Id==(string)a.Data.GetData("AIProxyLauncher.Entry"));
            if(from==null||from==e)return;
            Commit(ui,()=>Reorder(from,e));Refresh(ui);
        };
    }
    static void RemoveEntry(Window ui,Entry e){
        Commit(ui,()=>Apps.Remove(e));Refresh(ui);
    }
    static void MenuAction(ContextMenu menu,string text,Action click){
        var item=new MenuItem{Header=text};item.Click+=delegate{click();};menu.Items.Add(item);
    }
    static ContextMenu EntryMenu(Window ui,Entry e){
        var menu=new ContextMenu();
        MenuAction(menu,"编辑应用",()=>EditApp(ui,e));
        MenuAction(menu,"创建桌面快捷方式",()=>Shortcut(ui,e));
        MenuAction(menu,"检测连接",()=>TestRoute(ui,e.Route,e.Key));
        if(!e.BuiltIn)MenuAction(menu,"从列表移除",()=>RemoveEntry(ui,e));
        return menu;
    }
    static void PickFiles(Window ui){
            var pick=new Microsoft.Win32.OpenFileDialog{Filter="Windows 应用 (*.exe)|*.exe",Multiselect=true,Title="选择可信的本机应用"};
            if(pick.ShowDialog(ui)==true)AddFiles(ui,pick.FileNames);
    }
    static void Toolbar(Window ui,WrapPanel panel){
        var bar=new Canvas{Width=508,Height=76};
        var find=ActionButton(ui,"查找应用",94);
        find.Click+=delegate{FindApps(ui);};
        var add=ActionButton(ui,"选 EXE",80);
        add.Click+=delegate{PickFiles(ui);};
        var routes=ActionButton(ui,"代理设置",94);
        routes.Click+=delegate{EditRoutes(ui);};
        var import=ActionButton(ui,"导入",60);import.Click+=delegate{Transfer(ui,true);};
        var export=ActionButton(ui,"导出",60);export.Click+=delegate{Transfer(ui,false);};
        var theme=ActionButton(ui,Theme+" ▾",78);
        var menu=new ContextMenu();
        foreach(string value in new[]{"系统","浅色","深色"}){
            MenuAction(menu,value,()=>{
                if(Commit(ui,()=>Theme=value))Reopen(ui);else Refresh(ui);
            });
        }
        theme.ToolTip="外观主题";theme.Click+=delegate{menu.PlacementTarget=theme;menu.IsOpen=true;};
        Put(bar,find,6,4);Put(bar,add,106,4);Put(bar,routes,192,4);Put(bar,import,292,4);Put(bar,export,358,4);Put(bar,theme,424,4);
        Put(bar,Label("拖入 EXE 添加，拖动图标排序。设置自动保存，切换模式前请退出应用。",12,"#596482",498),8,50);
        panel.Children.Add(bar);
    }
    static void Populate(Window ui,bool manage,Action<string> launch){
        var panel=(WrapPanel)ui.FindName("Cards");
        var scroll=(ScrollViewer)ui.FindName("List");
        var root=(Canvas)ui.FindName("Root");
        var action=(Button)ui.FindName("Manage");
        action.Content=manage?"完成":"管理应用";
        ((TextBlock)ui.FindName("Heading")).Text=manage?"管理应用":"选择要启动的应用";
        double height=manage?Math.Min(402,84+Apps.Count*78):Apps.Count>2?362:184;
        height=Math.Min(height,Math.Max(180,SystemParameters.WorkArea.Height-225));
        double change=height-scroll.Height;
        ui.Height=height+208;root.Height=ui.Height-30;scroll.Height=height;
        if(ui.IsVisible)ui.Top=Math.Max(SystemParameters.WorkArea.Top,Math.Min(SystemParameters.WorkArea.Bottom-ui.Height,ui.Top-change/2));
        panel.Children.Clear();
        if(manage)Toolbar(ui,panel);
        foreach(var e in Apps){
            var box=new Canvas{Width=manage?494:242,Height=manage?68:160,ToolTip=e.Key,Background=Brushes.Transparent};
            int size=manage?32:54;
            var image=new Image{Source=Logo(e),Width=size,Height=size};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            if(Dark&&e.Key=="ChatGPT"&&e.Icon==""){
                image.Margin=new Thickness(3);
                Put(box,new Border{Background=Brushes.White,CornerRadius=new CornerRadius(10),Child=image},manage?10:16,15);
            }else Put(box,image,manage?13:19,18);
            var title=Label(e.Label,manage?15:21,"#18203A",manage?141:201);
            title.FontWeight=FontWeights.SemiBold;title.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
            Put(box,title,manage?55:22,manage?12:85);
            var state=Label(manage?(e.Mode==0?"原设置":e.Route.Name):"",12,"#68748B",manage?142:96);
            state.Tag=e;Put(box,state,manage?55:94,manage?37:21);
            if(!manage){
                var tile=ActionButton(ui,"",244);tile.Height=162;tile.Margin=new Thickness(5,8,5,8);
                tile.Content=box;
                System.Windows.Automation.AutomationProperties.SetName(tile,e.Label);
                Put(box,Label("↗",22,"#7883A4",32),200,17);
                string mode=e.Mode==0?Modes[0]:e.BuiltIn?"使用代理":Modes[e.Mode];
                if(e.Mode!=0&&Profiles.Count>1)mode+=" · "+e.Route.Name;
                var caption=Label(mode,13,e.Mode==0?"#68748B":"#594ACA",208);
                caption.ToolTip=e.Mode==0?"沿用系统和环境设置":e.Route.Address;
                Put(box,caption,23,121);
                tile.Click+=delegate{launch(e.Id);};
                tile.ContextMenu=EntryMenu(ui,e);
                panel.Children.Add(tile);continue;
            }
            var row=new Border{Background=Ink("#FEFFFFFF"),CornerRadius=new CornerRadius(13),Child=box,Margin=new Thickness(7,5,7,5)};
            row.ContextMenu=EntryMenu(ui,e);
            panel.Children.Add(row);DragHandle(ui,image,row,e);
            var modeButton=ActionButton(ui,e.BuiltIn&&e.Mode==2?"使用代理 ▾":Modes[e.Mode]+" ▾",150);
            modeButton.ToolTip="普通启动沿用原设置，Chromium 额外传递代理参数";
            modeButton.Click+=delegate{
                var menu=new ContextMenu();
                foreach(int index in e.BuiltIn?new[]{0,2}:new[]{0,1,2})
                    MenuAction(menu,Modes[index],()=>{Commit(ui,()=>e.Mode=index);Refresh(ui);});
                menu.PlacementTarget=modeButton;menu.IsOpen=true;
            };
            Put(box,modeButton,202,16);
            var edit=ActionButton(ui,"编辑",62);edit.Click+=delegate{EditApp(ui,e);};
            Put(box,edit,360,16);
            var more=ActionButton(ui,"•••",49);more.ToolTip="快捷方式、检测连接及移除";
            more.Click+=delegate{row.ContextMenu.PlacementTarget=more;row.ContextMenu.IsOpen=true;};
            Put(box,more,430,16);
        }
    }
}
