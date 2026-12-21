using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class Launcher {
    class Candidate {
        public string Name,Path,Source;
        public bool Matches(string term){
            return Name.IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0||
                Path.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
    static void Offer(Dictionary<string,Candidate> found,string path,string title,string source){
        if(String.IsNullOrWhiteSpace(path))return;
        path=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if(!ValidPath(path))return;
        path=Path.GetFullPath(path);
        if(found.ContainsKey(path)||!File.Exists(path))return;
        string stem=Path.GetFileNameWithoutExtension(path);
        if(System.Text.RegularExpressions.Regex.IsMatch(stem,@"^(unins(tall)?\d*|setup|update|updater|msiexec)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase))return;
        found.Add(path,new Candidate{Name=String.IsNullOrWhiteSpace(title)?stem:title,Path=path,Source=source});
    }
    static void ScanLinks(Dictionary<string,Candidate> found,string folder,bool recursive,CancellationToken stop){
        if(String.IsNullOrEmpty(folder)||!Directory.Exists(folder))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try{
            var pending=new Stack<string>();pending.Push(folder);
            while(pending.Count>0&&!stop.IsCancellationRequested){
                string dir=pending.Pop();
                try{
                    if(recursive)foreach(string child in Directory.GetDirectories(dir))
                        if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)pending.Push(child);
                    foreach(string file in Directory.GetFiles(dir,"*.lnk")){
                        if(stop.IsCancellationRequested)return;
                        try{
                            dynamic link=shell.CreateShortcut(file);
                            try{
                                if(String.IsNullOrWhiteSpace((string)link.Arguments))
                                    Offer(found,(string)link.TargetPath,Path.GetFileNameWithoutExtension(file),recursive?"开始菜单":"桌面");
                            }finally{Marshal.ReleaseComObject(link);}
                        }catch(COMException){}
                        catch(ArgumentException){}
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }finally{Marshal.ReleaseComObject(shell);}
    }
    static List<Candidate> Discover(HashSet<string> existing,CancellationToken stop){
        var found=new Dictionary<string,Candidate>(StringComparer.OrdinalIgnoreCase);
        foreach(var proc in Process.GetProcesses()){
            using(proc){
                try{
                    if(proc.SessionId==Session&&proc.MainWindowHandle!=IntPtr.Zero)
                        Offer(found,proc.MainModule.FileName,proc.MainModule.FileVersionInfo.FileDescription,"运行中");
                }catch{}
            }
        }
        foreach(var special in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms,
            Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
            if(stop.IsCancellationRequested)return new List<Candidate>();
            try{
                ScanLinks(found,Environment.GetFolderPath(special),special==Environment.SpecialFolder.Programs||
                    special==Environment.SpecialFolder.CommonPrograms,stop);
            }catch(Exception ex){Log("快捷方式 "+ex.Message);}
        }
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
            try{
                using(var root=RegistryKey.OpenBaseKey(hive,view))
                using(var paths=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths")){
                    if(paths==null)continue;
                    foreach(string key in paths.GetSubKeyNames()){
                        if(stop.IsCancellationRequested)return new List<Candidate>();
                        try{
                            using(var app=paths.OpenSubKey(key))
                                if(app!=null)Offer(found,app.GetValue(null) as string,null,"已注册");
                        }catch{}
                    }
                }
            }catch(Exception ex){Log("App Paths "+ex.Message);}
        }
        return found.Values.Where(c=>!existing.Contains(c.Path)).OrderByDescending(c=>c.Source=="运行中").ThenBy(c=>c.Name).ToList();
    }
    static void FindApps(Window ui){
        StackPanel body;
        var dlg=Form(ui,"查找应用",out body);dlg.Width=570;
        var search=Field(body,"按应用名称、EXE 文件名或路径搜索","");
        var status=Label("正在查找本机应用…",13,"#596482",470);
        status.Margin=new Thickness(0,10,0,6);body.Children.Add(status);
        var list=new StackPanel();
        body.Children.Add(new ScrollViewer{Content=list,Height=Math.Min(326,Math.Max(130,SystemParameters.WorkArea.Height-340)),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Hint(body,"只添加选中的 EXE。找不到时，先打开目标应用再刷新，或手动选择文件。");
        var bar=Buttons(body);
        var selected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results=new List<Candidate>();
        var add=AddButton(ui,bar,"添加所选",128,()=>dlg.DialogResult=true);
        add.IsEnabled=false;
        Action render=()=>{
            list.Children.Clear();
            foreach(var c in results.Where(x=>x.Matches(search.Text.Trim()))){
                var details=new StackPanel();
                details.Children.Add(Label(c.Name+"  ·  "+c.Source,14,"#18203A",445));
                details.Children.Add(Label(c.Path,12,"#596482",445));
                var box=new CheckBox{Content=details,ToolTip=c.Path,IsChecked=selected.Contains(c.Path),
                    Margin=new Thickness(4,5,0,5),VerticalContentAlignment=VerticalAlignment.Center};
                box.Click+=delegate{
                    if(box.IsChecked==true)selected.Add(c.Path);else selected.Remove(c.Path);
                    add.Content="添加所选 ("+selected.Count+")";add.IsEnabled=selected.Count>0;
                };
                list.Children.Add(box);
            }
            status.Text="找到 "+list.Children.Count+" 个应用，已过滤列表中的路径";
        };
        var cancel=new CancellationTokenSource();
        Button refresh=null;
        Action scan=async ()=>{
            refresh.IsEnabled=search.IsEnabled=add.IsEnabled=false;
            selected.Clear();list.Children.Clear();add.Content="添加所选";
            status.Text="正在查找本机应用…";
            try{
                var existing=ExistingPaths();
                results=await Task.Run(()=>Discover(existing,cancel.Token));
                if(dlg.IsVisible){render();search.IsEnabled=true;search.Focus();}
            }catch(Exception ex){status.Text="查找失败，请刷新或手动选择文件。";Log(ex.Message);}
            finally{refresh.IsEnabled=true;}
        };
        refresh=AddButton(ui,bar,"刷新",78,scan);
        AddButton(ui,bar,"选择 EXE",104,()=>{dlg.Close();PickFiles(ui);});
        AddButton(ui,bar,"取消",78,dlg.Close);
        search.TextChanged+=delegate{render();};
        dlg.Loaded+=delegate{scan();};
        bool confirmed=dlg.ShowDialog()==true;
        cancel.Cancel();
        if(confirmed)AddFiles(ui,selected.ToArray());
    }
}
