using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

partial class Launcher {
    static void Assert(bool ok,string detail){
        if(!ok)throw new Exception(detail);
        Console.WriteLine("PASS "+detail);
    }
    static void Reject(Action action,string detail){
        try{action();}catch{Assert(true,detail);return;}
        throw new Exception(detail);
    }
    static void TestProxy(){
        var server=new TcpListener(IPAddress.Loopback,0);server.Start();
        var p=new Profile{Port=((IPEndPoint)server.LocalEndpoint).Port,Test="http://example.invalid/test"};
        try{
            Assert(PortReady(p,1500),"local TCP");
            using(server.AcceptTcpClient()){}
            foreach(int status in new[]{200,403}){
                var answer=Task.Run(()=>{
                    using(var client=server.AcceptTcpClient())
                    using(var stream=client.GetStream()){
                        stream.ReadTimeout=3000;
                        var input=new StreamReader(stream);
                        var line=input.ReadLine();
                        while(!String.IsNullOrEmpty(input.ReadLine())){}
                        var bytes=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" Test\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        stream.Write(bytes,0,bytes.Length);
                        return line;
                    }
                });
                Assert(Probe(p,p.Test,CancellationToken.None)==status&&answer.Result.Contains(p.Test),"HTTP proxy "+status);
            }
        }finally{server.Stop();}
        Assert(!PortReady(p,200),"closed port");
        Reject(()=>WaitProxy(p,new CancellationToken(true)),"cancel");
    }
    public static void TestAll(){
        Config=Path.Combine(Environment.CurrentDirectory,"apps.xml");
        string file=Path.Combine(Environment.CurrentDirectory,"Sample.exe");
        File.WriteAllText(Config,"<apps><app key=\"ChatGPT\" mode=\"0\"/><app key=\"Antigravity\" mode=\"2\"/><app key=\""+file+"\" mode=\"1\"/></apps>");
        LoadApps();
        Assert(Apps.Count==3&&Apps[0].Mode==0&&Apps[2].Mode==1&&Apps[2].Route.Port==10808,"legacy migration");
        var p=new Profile{Id=Guid.NewGuid().ToString("N"),Name="Office",Host="localhost",Port=7890,Test="https://example.org/"};
        p.Validate();Profiles.Add(p);
        var app=Apps[2];app.ProfileId=p.Id;app.Name="Example";app.Icon=Path.Combine(Environment.CurrentDirectory,"demo.png");
        using(var src=Resource("Mark.png"))using(var dest=File.Create(app.Icon))src.CopyTo(dest);
        Assert(LoadIcon(app.Icon)!=null,"custom icon");
        string id=app.Id;
        Reorder(app,Apps[0]);Theme="深色";SaveApps();LoadApps();
        app=Apps[0];
        Assert(app.Id==id&&app.Route.Address=="http://localhost:7890"&&app.Name=="Example"&&Theme=="深色"&&File.Exists(app.Icon),"profile, order, icon and theme");
        Assert(app.Route.Target("ChatGPT")==p.Test&&Profiles[0].Target(file)==""&&Profiles[0].Target("ChatGPT")=="https://chatgpt.com/","probe selection");
        var saved=SettingsXml();ParseSettings(saved,true);
        Assert(XNode.DeepEquals(saved,SettingsXml()),"export/import");
        Reject(()=>ParseSettings(XElement.Parse("<apps><app key='a' mode='x'/></apps>"),true),"bad import");
        Reject(()=>new Profile{Port=0}.Validate(),"bad port");
        Reject(()=>new Profile{Host="http://bad"}.Validate(),"bad host");
        Reject(()=>new Profile{Test="file:///x"}.Validate(),"bad URL");
        var mixed=SettingsXml();mixed.Add(new XElement("app",new XAttribute("key","bad")));
        Assert(ParseSettings(mixed,false)==1&&Apps.Count==3,"skip malformed row");
        app=Apps[0];app.Mode=2;SaveApps();
        WriteShortcut(Path.Combine(Environment.CurrentDirectory,"demo.lnk"),app);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(Path.Combine(Environment.CurrentDirectory,"demo.lnk"));
        var found=new System.Collections.Generic.Dictionary<string,Candidate>(StringComparer.OrdinalIgnoreCase);
        link.TargetPath=file;link.Save();
        ScanLinks(found,Environment.CurrentDirectory,false,CancellationToken.None);
        Assert(found.Count==0,"ignore shortcuts requiring arguments");
        string originalArgs=link.Arguments;
        link.Arguments="";link.Save();
        ScanLinks(found,Environment.CurrentDirectory,false,CancellationToken.None);
        Offer(found,file,"other","test");
        Assert(found.Count==1&&found[file].Matches("DEMO")&&found[file].Matches("sample.EXE"),"find by shortcut and file name, suppress duplicates");
        if(Environment.GetEnvironmentVariable("AIPL_DISCOVERY_SMOKE")=="1"){
            var existing=ExistingPaths();
            var results=Task.Run(()=>Discover(existing,CancellationToken.None)).Result;
            Assert(results.All(x=>File.Exists(x.Path)&&!existing.Contains(x.Path)),"discovery filters");
            foreach(var group in results.GroupBy(c=>c.Source))Console.WriteLine(group.Key+" "+group.Count());
        }
        string args=originalArgs;
        app.Mode=0;app.ProfileId="default";
        var pinned=SelectEntry(args.Split(' '));
        Assert(pinned.Id==id&&pinned.Mode==2&&pinned.Route.Port==7890&&app.Mode==0,"pinned shortcut");
        Assert(Matches("Sample.exe --proxy-server=http://localhost:7890",pinned,p)&&
            !Matches("Sample.exe --proxy-server=http://localhost:7891",pinned,p),"mode conflict");
        Assert(!Matches("Sample.exe --proxy-server=http://else:80",app,p),"foreign proxy flag");
        LoadApps();
        foreach(string theme in new[]{"浅色","深色"}){
            Theme=theme;
            var ui=CreateWindow();
            new System.Windows.Interop.WindowInteropHelper(ui).EnsureHandle();
            StackPanel body;
            var editor=Form(ui,"profile",out body);
            new System.Windows.Interop.WindowInteropHelper(editor).EnsureHandle();
            var nested=Form(editor,"test",out body);
            Assert(AddButton(editor,Buttons(body),"Close",90,nested.Close).Style!=null,"nested connection dialog "+theme);
            nested.Close();editor.Close();
            Populate(ui,true,x=>{});
            var panel=(WrapPanel)ui.FindName("Cards");
            Assert(panel.Children.Count==4&&panel.Children[1] is Border,"manager "+theme);
            Preview(ui,"test.png");
            string clicked="";
            Populate(ui,false,x=>clicked=x);
            ((Button)panel.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(panel.Children.Count==3&&clicked==id,"card binding "+theme);
            ui.Close();
        }
        Environment.SetEnvironmentVariable("HTTP_PROXY","original");
        Environment.SetEnvironmentVariable("NO_PROXY","internal");
        for(int mode=0;mode<3;mode++){
            var info=StartInfo(file,mode,p);
            if(mode!=0)Assert(info.EnvironmentVariables["HTTPS_PROXY"]==p.Address&&info.EnvironmentVariables["NO_PROXY"].EndsWith(",internal"),"environment");
            using(var child=Process.Start(info)){
                if(!child.WaitForExit(5000)||child.ExitCode!=0)throw new Exception("Sample failed");
            }
            string output=File.ReadAllText("result.txt");
            Assert(output.StartsWith(mode==0?"original":p.Address)&&output.Contains("--proxy-server="+p.Address)==(mode==2),"mode "+mode);
        }
        TestProxy();
        Apps[0].Mode=0;
        Assert(Run(Apps[0],false,s=>{},CancellationToken.None)=="","custom start");
        var self=new Entry{Key=typeof(Launcher).Assembly.Location,Mode=1};
        Reject(()=>Running(self,self.Key,p),"running instance cannot verify environment");
        Assert(ProcessState(Apps[0])=="","sample exited");
        Apps.RemoveAt(0);SaveApps();LoadApps();
        Assert(Apps.Count==2&&File.Exists(file),"remove preserves executable");
        File.WriteAllText(Config,"<apps>");
        LoadApps();
        Assert(Notice!=""&&Apps.Count==3&&Apps[0].Id==id,"backup recovery");
        SaveApps();Assert(ReadXml(Config+".bak").Name=="apps","repair keeps valid backup");
        File.WriteAllText(Config,"<apps>");
        File.WriteAllText(Config+".bak","?");
        LoadApps();
        Assert(Notice!=""&&Apps.Count==2&&Profiles.Count==1,"default recovery");
        foreach(string fileName in Directory.GetFiles(Environment.CurrentDirectory,"apps.xml.*.invalid"))File.Delete(fileName);
        Console.WriteLine("PASS");
    }
}
class Tests {
    [STAThread] static int Main(){
        try{Launcher.TestAll();return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
