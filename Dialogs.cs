using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.Win32;

partial class Launcher {
    static Window Form(Window owner,string title,out StackPanel body){
        body=new StackPanel{Margin=new Thickness(22,14,22,18)};
        var dlg=new Window{Owner=owner,Title=title,Width=454,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            FontFamily=owner.FontFamily,FontSize=14,Background=Ink("#FAFBFF"),Foreground=Ink("#18203A"),
            MaxHeight=SystemParameters.WorkArea.Height-25,ShowInTaskbar=false,
            Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        dlg.Resources["Tile"]=owner.FindResource("Tile");
        dlg.KeyDown+=(s,a)=>{if(a.Key==System.Windows.Input.Key.Escape)dlg.Close();};
        return dlg;
    }
    static void Hint(StackPanel body,string text){
        body.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Ink("#596482"),
            FontSize=13,Margin=new Thickness(0,9,0,5)});
    }
    static TextBox Field(StackPanel body,string label,string value){
        Hint(body,label);
        var field=new TextBox{Text=value,Padding=new Thickness(7,5,7,5),Background=Ink("#FEFFFFFF"),
            Foreground=Ink("#18203A"),BorderBrush=Ink("#DCE2F3")};
        body.Children.Add(field);return field;
    }
    static StackPanel Buttons(StackPanel body){
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,0)};
        body.Children.Add(bar);return bar;
    }
    static Button AddButton(Window ui,StackPanel bar,string label,double width,Action click){
        var btn=ActionButton(ui,label,width);btn.Margin=new Thickness(0,0,7,0);
        btn.Click+=delegate{click();};bar.Children.Add(btn);return btn;
    }
    static void EditApp(Window ui,Entry e){
        StackPanel body;var dlg=Form(ui,"编辑应用",out body);
        var name=Field(body,"显示名称（留空恢复原名）",e.Name);name.MaxLength=48;
        var icon=Field(body,"本地图标路径（留空恢复默认）",e.Icon);
        var bar=Buttons(body);
        AddButton(ui,bar,"选择图标",100,()=>{
            var pick=new OpenFileDialog{Filter="图片|*.ico;*.png;*.jpg;*.jpeg"};
            if(pick.ShowDialog(dlg)==true)icon.Text=pick.FileName;
        });
        AddButton(ui,bar,"恢复图标",100,()=>icon.Text="");
        Hint(body,"启动模式");
        var modes=e.BuiltIn?new[]{0,2}:new[]{0,1,2};
        var mode=new ComboBox{ItemsSource=modes.Select(i=>Modes[i]).ToArray(),SelectedIndex=Array.IndexOf(modes,e.Mode),Padding=new Thickness(7)};
        body.Children.Add(mode);
        Hint(body,"代理配置");
        var routes=new ComboBox{ItemsSource=Profiles,SelectedItem=e.Route,Padding=new Thickness(7)};
        routes.ToolTip="普通启动时不使用代理配置。";
        body.Children.Add(routes);
        Hint(body,"普通启动沿用原有环境。更改代理后请完全退出应用再启动。");
        Hint(body,e.Key);
        bar=Buttons(body);
        AddButton(ui,bar,"保存",100,()=>{
            string path=icon.Text.Trim();
            if(path!=""&&path!=e.Icon){
                try{
                    if(!LocalFile(path)||!new[]{".png",".ico",".jpeg",".jpg"}.Contains(Path.GetExtension(path).ToLowerInvariant()))throw new Exception();
                    LoadIcon(path);
                }catch{MessageBox.Show(dlg,"请选择可读取的本地 ICO、PNG 或 JPG 图片。");return;}
            }
            Commit(dlg,()=>{
                e.Name=name.Text.Trim();e.Icon=path;e.Mode=modes[mode.SelectedIndex];
                e.ProfileId=((Profile)routes.SelectedItem).Id;
            });
            dlg.Close();
        });
        AddButton(ui,bar,"取消",90,dlg.Close);
        dlg.ShowDialog();Refresh(ui);
    }
    static async void TestRoute(Window owner,Profile p,string key){
        StackPanel body;var dlg=Form(owner,"测试连接 · "+p.Name,out body);
        string url=p.Target(key);
        Hint(body,p.Address+"\n"+(url==""?"仅检测 TCP 端口":url));
        var status=new TextBlock{Text="连接中…",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)};
        body.Children.Add(status);
        var close=AddButton(owner,Buttons(body),"取消",95,dlg.Close);
        using(var cancel=new CancellationTokenSource()){
            Task<string> task=Task.Run(()=>{
                var clock=System.Diagnostics.Stopwatch.StartNew();
                try{
                    if(!PortReady(p,2500))throw new Exception("端口不可用");
                    int code=url==""?0:Probe(p,url,cancel.Token);
                    return (code==0?"端口可用，未检测网站":(code>=400?"访问受限":"连接成功")+" · HTTP "+code)+" · "+clock.ElapsedMilliseconds+" ms";
                }catch(Exception ex){return ex.Message+" · "+clock.ElapsedMilliseconds+" ms";}
            });
            dlg.Loaded+=async delegate{
                string result=await task;
                if(dlg.IsVisible){status.Text=result;close.Content="关闭";}
            };
            dlg.ShowDialog();cancel.Cancel();await task;
        }
    }
    static void EditRoutes(Window ui){
        StackPanel body;var dlg=Form(ui,"代理设置",out body);
        Hint(body,"选择配置或新增 · 每个应用可在「编辑」中单独选择");
        var choose=new ComboBox{ItemsSource=Profiles.Select(x=>x.Name).Concat(new[]{"＋ 新建配置"}).ToArray(),Padding=new Thickness(7)};
        body.Children.Add(choose);
        var name=Field(body,"配置名称","");
        name.MaxLength=32;
        var host=Field(body,"HTTP 代理主机（不含协议和端口）","");
        var port=Field(body,"端口","");
        var test=Field(body,"检测网址（可选）","");
        Hint(body,"留空时内置应用检测各自官网，其他应用只检测端口。填写网址后，所有使用此配置的应用都会检测该网址。");
        Profile current=null;
        Func<Profile> read=()=>{
            int n;if(!Int32.TryParse(port.Text,out n))throw new Exception("端口必须为数字。");
            var p=new Profile{Id=current.Id,Name=name.Text.Trim(),Host=host.Text.Trim(),Port=n,Test=test.Text.Trim()};
            p.Validate();
            if(Profiles.Any(x=>x.Id!=p.Id&&x.Name==p.Name))throw new Exception("配置名称已存在。");
            return p;
        };
        var bar=Buttons(body);
        AddButton(ui,bar,"保存",83,()=>{
            try{
                var p=read();
                Commit(dlg,()=>{int i=Profiles.IndexOf(current);if(i<0)Profiles.Add(p);else Profiles[i]=p;});
                dlg.Close();
            }catch(Exception ex){MessageBox.Show(dlg,ex.Message);}
        });
        AddButton(ui,bar,"测试连接",102,()=>{
            try{TestRoute(dlg,read(),"");}catch(Exception ex){MessageBox.Show(dlg,ex.Message);}
        });
        var remove=AddButton(ui,bar,"删除",80,()=>{
            if(Apps.Any(e=>e.ProfileId==current.Id)){MessageBox.Show(dlg,"此配置仍被应用引用，请先在编辑应用中切换。");return;}
            Commit(dlg,()=>Profiles.Remove(current));dlg.Close();
        });
        AddButton(ui,bar,"取消",80,dlg.Close);
        choose.SelectionChanged+=delegate{
            current=choose.SelectedIndex==Profiles.Count?new Profile{Id=Guid.NewGuid().ToString("N"),Name=""}:Profiles[choose.SelectedIndex];
            name.Text=current.Name;host.Text=current.Host;port.Text=current.Port.ToString();test.Text=current.Test;
            remove.IsEnabled=current.Id!="default"&&Profiles.Contains(current);
        };
        choose.SelectedIndex=Profiles.FindIndex(p=>p.Id=="default");
        dlg.ShowDialog();Refresh(ui);
    }
    static void Transfer(Window ui,bool import){
        try{
            if(!import){
                var save=new SaveFileDialog{Filter="配置文件|*.xml",FileName="AIProxyLauncher.xml"};
                if(save.ShowDialog(ui)==true){
                    if(String.Equals(save.FileName,Config,StringComparison.OrdinalIgnoreCase))throw new Exception("请另选导出路径。");
                    SettingsXml().Save(save.FileName);
                }
                return;
            }
            var pick=new OpenFileDialog{Filter="配置文件|*.xml"};
            if(pick.ShowDialog(ui)!=true)return;
            var xml=ReadXml(pick.FileName);
            var old=SettingsXml();
            string summary;
            try{
                ParseSettings(xml,true);
                summary=String.Join("\n",Profiles.Select(p=>p.Name+"  "+p.Address+"  "+p.Test).Concat(Apps.Select(e=>e.Label+"  "+e.Key)));
            }finally{ParseSettings(old,true);Refresh(ui);}
            StackPanel body;var dlg=Form(ui,"导入设置",out body);
            Hint(body,"将替换当前配置。请确认应用路径、代理和检测网址来自可信来源。导入不会启动应用。");
            body.Children.Add(new TextBox{Text=summary,IsReadOnly=true,Height=185,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var bar=Buttons(body);
            AddButton(ui,bar,"确认导入",108,()=>dlg.DialogResult=true);
            AddButton(ui,bar,"取消",90,dlg.Close);
            if(dlg.ShowDialog()==true){
                if(Commit(ui,()=>ParseSettings(xml,true)))Reopen(ui);else Refresh(ui);
            }
        }catch(Exception ex){MessageBox.Show(ui,ex.Message);}
    }
    static string ShortcutArgs(Entry e){
        return "--entry "+e.Id+" --mode "+e.Mode+" --profile "+e.ProfileId;
    }
    static void WriteShortcut(string file,Entry e){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(file);
        link.TargetPath=typeof(Launcher).Assembly.Location;
        link.Arguments=ShortcutArgs(e);
        link.WorkingDirectory=Path.GetDirectoryName(typeof(Launcher).Assembly.Location);
        link.Description=e.Label+" · "+Modes[e.Mode]+" · "+e.Route.Name;
        link.IconLocation=(e.Icon.EndsWith(".ico",StringComparison.OrdinalIgnoreCase)?e.Icon:Resolve(e))+",0";
        link.Save();
    }
    static void Shortcut(Window ui,Entry e){
        try{
            string name=e.Label+" - "+(e.Mode==0?Modes[0]:e.Route.Name);
            foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
            string dir=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string file=Path.Combine(dir,name+".lnk");
            for(int i=2;File.Exists(file);i++)file=Path.Combine(dir,name+" ("+i+").lnk");
            SaveApps(); // Persist IDs assigned during legacy migration before pinning them.
            WriteShortcut(file,e);
            MessageBox.Show(ui,"已创建 "+Path.GetFileName(file)+"\n"+Modes[e.Mode]+" · "+e.Route.Name);
        }catch(Exception ex){MessageBox.Show(ui,ex.Message);}
    }
}
