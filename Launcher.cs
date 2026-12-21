using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyTitle("AI Proxy Launcher")]
[assembly:System.Reflection.AssemblyVersion("1.3.2.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.3.2-preview")]

partial class Launcher {
    const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    static readonly int Session = Process.GetCurrentProcess().SessionId;
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);

    static string Locate(string name) {
        if (name == "ChatGPT") {
            using (var packages = Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")) {
                if (packages != null) {
                    foreach (var key in packages.GetSubKeyNames()
                        .Where(k => k.StartsWith("OpenAI.Codex_") && k.EndsWith("__2p2nqsd0c76g0"))
                        .OrderByDescending(k => new Version(k.Split('_')[1]))) {
                        using (var pkg = packages.OpenSubKey(key)) {
                            string root = pkg == null ? null : pkg.GetValue("PackageRootFolder") as string;
                            if (String.IsNullOrEmpty(root)) continue;
                            string path = Path.Combine(root, @"app\ChatGPT.exe");
                            if (File.Exists(path)) return path;
                        }
                    }
                }
            }
        } else {
            foreach (var folder in new[]{Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86}) {
                var root = Environment.GetFolderPath(folder);
                if (String.IsNullOrEmpty(root)) continue;
                if (folder == Environment.SpecialFolder.LocalApplicationData) root = Path.Combine(root,"Programs");
                var path = Path.Combine(root, @"antigravity\Antigravity.exe");
                if (File.Exists(path)) return path;
            }
        }
        throw new Exception("未找到桌面客户端，请先安装或检查安装位置。");
    }


    static string Resolve(Entry e){
        if(e.BuiltIn)return Locate(e.Key);
        if(!ValidPath(e.Key)||!File.Exists(e.Key))throw new Exception("应用已移动或不存在，请检查路径。");
        return e.Key;
    }
    static bool Matches(string line,Entry e,Profile route){
        bool hasFlag=Regex.IsMatch(line,@"\s""?--proxy-server[= ]",RegexOptions.IgnoreCase);
        if(e.Mode==0)return !hasFlag;
        return e.Mode==2&&Regex.IsMatch(line,@"\s""?--proxy-server="+Regex.Escape(route.Address)+@"""?(\s|$)",RegexOptions.IgnoreCase);
    }
    static int Running(Entry e,string exe,Profile route){
        int pid=0;
        foreach(var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){
            using(proc){
                try{if(proc.SessionId!=Session)continue;}catch(InvalidOperationException){continue;}
                using(var search=new ManagementObjectSearcher("SELECT ExecutablePath,CommandLine FROM Win32_Process WHERE ProcessId="+proc.Id))
                using(var rows=search.Get()){
                    foreach(ManagementObject row in rows){
                        string path=(string)row["ExecutablePath"],line=(string)row["CommandLine"];
                        if(path!=null&&!String.Equals(path,exe,StringComparison.OrdinalIgnoreCase))continue;
                        if(String.IsNullOrEmpty(line)||String.IsNullOrEmpty(path))throw new Exception("无法确认已有进程的路径或参数，请完全退出目标应用后重试。");
                        if(Regex.IsMatch(line,@"\s""?--(type[= ]|import=.*sidecar_sdk[/\\])"))continue;
                        if(pid!=0)throw new Exception("检测到多个主进程，请完全退出目标应用后重试。");
                        if(!Matches(line,e,route)||(!e.BuiltIn&&e.Mode==0))
                            throw new Exception("已有实例的代理模式不同或无法验证环境变量。请保存工作并完全退出目标应用。");
                        pid=proc.Id;
                    }
                }
            }
        }
        return pid;
    }
    static bool PortReady(Profile p,int timeout){
        var family=Uri.CheckHostName(p.Host)==UriHostNameType.IPv6?AddressFamily.InterNetworkV6:AddressFamily.InterNetwork;
        using(var tcp=new TcpClient(family)){
            try{return tcp.ConnectAsync(p.Host.Trim('[',']'),p.Port).Wait(timeout)&&tcp.Connected;}
            catch(AggregateException){return false;}
            catch(SocketException){return false;}
        }
    }
    static void WaitProxy(Profile p,CancellationToken cancel){
        var clock=Stopwatch.StartNew();
        do{
            cancel.ThrowIfCancellationRequested();
            if(PortReady(p,800))return;
        }while(!cancel.WaitHandle.WaitOne(350)&&clock.ElapsedMilliseconds<10000);
        cancel.ThrowIfCancellationRequested();
        throw new Exception("无法连接代理，请检查 "+p.Address);
    }
    static int Probe(Profile p,string url,CancellationToken cancel){
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Proxy=new WebProxy(p.Address,false);
        req.AllowAutoRedirect=false;
        req.Timeout=req.ReadWriteTimeout=6000;
        req.KeepAlive=false;
        using(cancel.Register(req.Abort)){
            try{using(var res=(HttpWebResponse)req.GetResponse())return (int)res.StatusCode;}
            catch(WebException ex){
                cancel.ThrowIfCancellationRequested();
                using(var res=ex.Response as HttpWebResponse){
                    if(res==null)throw new Exception("代理连接检测失败，"+ex.Message);
                    return (int)res.StatusCode;
                }
            }
        }
    }
    static ProcessStartInfo StartInfo(string exe,int mode,Profile p){
        var info=new ProcessStartInfo(exe,mode==2?"--proxy-server="+p.Address+" --proxy-bypass-list=localhost;127.0.0.1;[::1]":"");
        info.UseShellExecute=false;
        info.WorkingDirectory=Path.GetDirectoryName(exe);
        if(mode==0)return info;
        foreach(var key in new[]{"PROXY","HTTP_PROXY","HTTPS_PROXY","ALL_PROXY"})info.EnvironmentVariables[key]=p.Address;
        var old=info.EnvironmentVariables["NO_PROXY"];
        info.EnvironmentVariables["NO_PROXY"]="localhost,127.0.0.1,::1,[::1]"+(String.IsNullOrEmpty(old)?"":","+old);
        return info;
    }
    static void Open(Entry e,string exe,int pid,Profile p){
        if(pid!=0){
            using(var process=Process.GetProcessById(pid)){
                var hwnd=process.MainWindowHandle;
                if(hwnd!=IntPtr.Zero){
                    if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);
                    SetForegroundWindow(hwnd);return;
                }
            }
            if(e.Key=="ChatGPT"){
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    @"shell:AppsFolder\"+Family+"!App");return;
            }
            if(!e.BuiltIn)throw new Exception("应用正在后台运行，请从托盘打开或完全退出。");
        }
        using(var child=Process.Start(StartInfo(exe,e.Mode,p))){
            if(!e.BuiltIn){
                if(child.WaitForExit(450)&&child.ExitCode!=0)throw new Exception("应用提前退出，退出码 "+child.ExitCode);
                return;
            }
        }
        for(int i=0;i<15;i++){Thread.Sleep(400);if(Running(e,exe,p)!=0)return;}
        throw new Exception("未检测到主进程，请确认是否已启动。");
    }
    static string Run(Entry e,bool check,Action<string> progress,CancellationToken cancel){
        try{
            var route=e.Route;
            progress("正在检查应用和已有进程…");
            string exe=Resolve(e);
            string key=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(exe.ToUpperInvariant())).Replace('/','_');
            using(var mutex=new Mutex(false,@"Local\AIProxyLauncher-"+(key.Length<220?key:e.Id))){
                try{if(!mutex.WaitOne(0))throw new Exception("正在启动，请稍后重试。");}catch(AbandonedMutexException){}
                try{
                    int pid=Running(e,exe,route);
                    var watch=Stopwatch.StartNew();
                    string result="普通启动";
                    if(e.Mode!=0){
                        progress("正在连接 "+route.Address+"…");
                        WaitProxy(route,cancel);
                        result="端口可用";
                        string url=route.Target(e.Key);
                        if(url!=""){
                            progress("正在检测 "+new Uri(url).Host+"…");
                            int status=Probe(route,url,cancel);
                            result="HTTP "+status;
                            if(status>=400)throw new Exception(result+" · "+watch.ElapsedMilliseconds+" ms，检测网址访问受限，请检查代理或更换检测网址。");
                        }
                        pid=Running(e,exe,route);
                    }
                    if(check)Console.WriteLine(e.Label+" "+result+" "+watch.ElapsedMilliseconds+" ms "+(pid==0?"Start":"Activate")+" "+exe);
                    else{
                        progress(pid==0?"正在启动…":"正在激活已有窗口…");
                        cancel.ThrowIfCancellationRequested();
                        Open(e,exe,pid,route);
                    }
                    return "";
                }finally{mutex.ReleaseMutex();}
            }
        }catch(OperationCanceledException){return "已取消启动。";}
        catch(Exception ex){string msg=e.Label+" · "+ex.Message;Log(msg);return msg;}
    }
    static string Arg(string[] args,string name){
        int i=Array.IndexOf(args,name);
        if(i<0)return null;
        if(i+1>=args.Length)throw new Exception("参数不完整。");
        return args[i+1];
    }
    static Entry SelectEntry(string[] args){
        string id=args.Contains("--chatgpt")?"chatgpt":args.Contains("--agy")?"agy":Arg(args,"--entry");
        if(id==null)return null;
        var original=Apps.FirstOrDefault(a=>a.Id==id);
        if(original==null)throw new Exception("应用已移除，请重新创建快捷方式。");
        var e=original.Copy();
        if(args.Contains("--mode"))e.Mode=Int32.Parse(Arg(args,"--mode"));
        if(e.Mode<0||e.Mode>2||(e.BuiltIn&&e.Mode==1))throw new Exception("模式无效。");
        if(args.Contains("--profile")&&e.Mode!=0)e.ProfileId=Arg(args,"--profile");
        if(!Profiles.Any(p=>p.Id==e.ProfileId))throw new Exception("代理配置已移除，请重新创建快捷方式。");
        return e;
    }
    static EventWaitHandle Wake;
    [STAThread]
    static int Main(string[] args){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        bool check=args.Contains("--check");
        try{
            if(args.Length==0){
                bool first;
                using(Wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\AIProxyLauncher-Settings",out first)){
                    if(!first){Wake.Set();return 0;}
                    LoadApps();Choose(false);return 0;
                }
            }
            if(args.Contains("--preview")&&args.Contains("--sample")){
                ParseSettings(new System.Xml.Linq.XElement("apps"),false);
                Theme=args.Contains("--dark")?"深色":"浅色";
            }else LoadApps();
            var app=SelectEntry(args);
            if(app==null){
                if(args.Contains("--preview")&&!check){Choose(true);return 0;}
                return 2;
            }
            string message=Run(app,check,s=>{},CancellationToken.None);
            if(message=="")return 0;
            if(check)Console.Error.WriteLine(message);
            else MessageBox.Show(message,"AI Proxy Launcher",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }catch(Exception ex){
            Log(ex.Message);
            if(check||args.Contains("--preview"))Console.Error.WriteLine(ex.Message);
            else MessageBox.Show(ex.Message,"AI Proxy Launcher");
        }
        return 1;
    }
}
