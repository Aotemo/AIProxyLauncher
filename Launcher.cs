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
[assembly:System.Reflection.AssemblyVersion("1.2.0.0")]

partial class Launcher {
    const int Port = 10808;
    const string Proxy = "http://127.0.0.1:10808";
    const string Flag = "--proxy-server=" + Proxy;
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

    static int Running(string name, bool proxy=true) {
        int pid = 0;
        string query = "SELECT ProcessId,CommandLine FROM Win32_Process WHERE SessionId=" +
            Session + " AND Name='" + name + ".exe'";
        using (var search = new ManagementObjectSearcher(query))
        using (var rows = search.Get()) {
            foreach (ManagementObject row in rows) {
                string line = (string)row["CommandLine"];
                if (String.IsNullOrEmpty(line)) throw new Exception("无法读取进程参数。");
                if (Regex.IsMatch(line, @"\s""?--(type[= ]|import=.*sidecar_sdk[/\\])")) continue;
                if (pid != 0) throw new Exception("检测到多个主进程，请稍后重试。");
                if (proxy != Regex.IsMatch(line, @"\s""?" + Regex.Escape(Flag) + @"""?(\s|$)"))
                    throw new Exception("当前实例与所选代理模式不同。请保存工作，完全退出该应用后重新启动。");
                pid = Convert.ToInt32(row["ProcessId"]);
            }
        }
        return pid;
    }

    static void WaitProxy() {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 10000) {
            using (var tcp = new TcpClient()) {
                try {
                    if (tcp.ConnectAsync(IPAddress.Loopback, Port).Wait(500) && tcp.Connected) return;
                } catch (AggregateException) {}
            }
            Thread.Sleep(350);
        }
        throw new Exception("代理端口未就绪，请启动 v2rayN 并检查 " + Proxy);
    }

    static int Probe(string name) {
        var req = (HttpWebRequest)WebRequest.Create(name == "ChatGPT" ?
            "https://chatgpt.com/" : "https://antigravity.google/");
        req.Proxy = new WebProxy(Proxy, false);
        req.AllowAutoRedirect = false;
        req.Timeout = 6000;
        req.ReadWriteTimeout = 6000;
        req.KeepAlive = false;
        HttpWebResponse response;
        try { response = (HttpWebResponse)req.GetResponse(); }
        catch (WebException ex) {
            response = ex.Response as HttpWebResponse;
            if (response == null) throw new Exception("代理 HTTPS 检测失败，" + ex.Message);
        }
        using (response) {
            int code = (int)response.StatusCode;
            if (code == 407) throw new Exception("代理需要身份验证。");
            return code;
        }
    }

    static void Open(string name, string exe, int pid, bool proxy) {
        if (pid != 0) {
            using (var process = Process.GetProcessById(pid)) {
                var hwnd = process.MainWindowHandle;
                if (hwnd != IntPtr.Zero) {
                    if (IsIconic(hwnd)) ShowWindowAsync(hwnd, 9);
                    SetForegroundWindow(hwnd);
                    return;
                }
            }
            if (name == "ChatGPT") {
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    @"shell:AppsFolder\" + Family + "!App");
                return;
            }
        }
        using (Process.Start(StartInfo(exe,proxy?2:0))) {}
        for (int i = 0; i < 15; i++) {
            Thread.Sleep(400);
            if (Running(name,proxy) != 0) return;
        }
        throw new Exception("未检测到主进程，请稍后确认是否已启动。");
    }
    static ProcessStartInfo StartInfo(string exe,int mode) {
        var info = new ProcessStartInfo(exe, mode==2 ? Flag + " --proxy-bypass-list=localhost;127.0.0.1;[::1]" : "");
        info.UseShellExecute = false;
        info.WorkingDirectory = Path.GetDirectoryName(exe);
        if(mode==0) return info;
        foreach (var key in new[]{"PROXY","HTTP_PROXY","HTTPS_PROXY","ALL_PROXY"})
            info.EnvironmentVariables[key] = Proxy;
        var old = info.EnvironmentVariables["NO_PROXY"];
        info.EnvironmentVariables["NO_PROXY"] = "localhost,127.0.0.1,::1,[::1]" +
            (String.IsNullOrEmpty(old) ? "" : "," + old);
        return info;
    }

    static string Run(string name, bool check) {
        try {
            var entry=Apps.First(x=>x.Key==name);
            if(!entry.BuiltIn) return RunCustom(entry,check);
            bool proxy=entry.Mode!=0;
            using (var mutex = new Mutex(false, @"Local\" + (name=="ChatGPT"?"ChatGPT":"AGY") + "-v2rayN-Launcher")) {
                try { if (!mutex.WaitOne(0)) return name + " 正在启动，请稍后重试。"; }
                catch (AbandonedMutexException) {}
                try {
                    string exe = Locate(name);
                    int pid = Running(name,proxy);
                    int status = 0;
                    if (proxy && (pid == 0 || check)) {
                        WaitProxy();
                        status = Probe(name);
                        pid = Running(name);
                    }
                    if (!check) Open(name,exe,pid,proxy);
                    if (check) Console.WriteLine(name + " HTTP " + status + " " + (pid==0?"Start":"Activate") + " " + exe);
                    if (status >= 400) return name + " 官网返回 HTTP " + status + "，访问可能受限。";
                    return "";
                } finally { mutex.ReleaseMutex(); }
            }
        } catch (Exception e) { return name + "  " + e.Message; }
    }


    [STAThread]
    static int Main(string[] args) {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        try {
            LoadApps();
            bool check = args.Contains("--check");
            string app = args.Contains("--chatgpt") ? "ChatGPT" : args.Contains("--agy") ? "Antigravity" : null;
            if (app==null && check) return 2;
            if (app==null) app=Choose(args.Contains("--preview"));
            if (app==null) return 0;
            string message=Run(app,check);
            if (message.Length==0) return 0;
            if(check) Console.Error.WriteLine(message);
            else MessageBox.Show(message,"AI Proxy Launcher",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } catch(Exception ex) {
            if(args.Length==0) MessageBox.Show(ex.Message,"AI Proxy Launcher");
            else Console.Error.WriteLine(ex.Message);
        }
        return 1;
    }
}
