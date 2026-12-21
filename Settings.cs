using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Collections.Generic;

partial class Launcher {
    class Profile {
        public string Id="default", Name="默认", Host="127.0.0.1", Test="";
        public int Port=10808;
        public string Address {get{return "http://"+Host+":"+Port;}}
        public string Target(string key) {
            return Test!=""?Test:key=="ChatGPT"?"https://chatgpt.com/":
                key=="Antigravity"?"https://antigravity.google/":"";
        }
        public override string ToString(){return Name;}
        public void Validate(){
            Uri uri;
            if(!ValidId(Id)||String.IsNullOrWhiteSpace(Name)||Name.Length>32||
               Uri.CheckHostName(Host)==UriHostNameType.Unknown||Port<1||Port>65535)
                throw new Exception("检查配置名称、主机名及端口（1–65535）。主机不含协议。");
            if(Uri.CheckHostName(Host)==UriHostNameType.IPv6)Host="["+Host.Trim('[',']')+"]";
            if(Test!=""&&(!Uri.TryCreate(Test,UriKind.Absolute,out uri)||
                (uri.Scheme!="https"&&uri.Scheme!="http")||uri.UserInfo!=""))
                throw new Exception("检测地址需为完整的 HTTP 或 HTTPS 网址，不能含登录信息。");
        }
    }
    class Entry {
        public string Key, Id=Guid.NewGuid().ToString("N"), Name="", Icon="", ProfileId="default";
        public int Mode;
        public bool BuiltIn {get{return Key=="ChatGPT" || Key=="Antigravity";}}
        public string Label {get{return Name!=""?Name:BuiltIn?Key:Path.GetFileNameWithoutExtension(Key);}}
        public Profile Route {get{return Profiles.Single(p=>p.Id==ProfileId);}}
        public Entry Copy(){return (Entry)MemberwiseClone();}
    }
    static List<Entry> Apps=new List<Entry>();
    static List<Profile> Profiles=new List<Profile>();
    static string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AIProxyLauncher","apps.xml");
    static string[] Modes={"普通启动","代理 · 环境变量","代理 · Chromium"};
    static string Notice="",Theme="系统";
    static bool Recovering;
    static bool ValidId(string id){Guid g;return id=="default"||Guid.TryParseExact(id,"N",out g);}
    static bool LocalFile(string path){
        return !String.IsNullOrEmpty(path)&&path.Length>3&&Char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\'&&path.IndexOf(':',2)<0;
    }
    static bool ValidPath(string path) {
        return LocalFile(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
            && !String.Equals(Path.GetFullPath(path),typeof(Launcher).Assembly.Location,StringComparison.OrdinalIgnoreCase);
    }
    static void Log(string message){
        try{
            string dir=Path.GetDirectoryName(Config);
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"launcher.log");
            if(File.Exists(file)&&new FileInfo(file).Length>524288)File.WriteAllText(file,"");
            File.AppendAllText(file,DateTime.Now.ToString("s")+" "+message+Environment.NewLine);
        }catch{}
    }
    static XElement ReadXml(string path){
        using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4000000}))
            return XElement.Load(reader);
    }
    static Entry Builtin(string key){
        return new Entry{Key=key,Mode=2,Id=key=="ChatGPT"?"chatgpt":"agy"};
    }
    static int ParseSettings(XElement root,bool strict){
        string version=(string)root.Attribute("version")??"1";
        if(root.Name!="apps"||(version!="1"&&version!="2"))
            throw new Exception("无法识别配置格式。");
        if(strict&&(!root.Elements("app").Any()||root.Elements().Any(x=>x.Name!="app"&&x.Name!="profile")))
            throw new Exception("未找到应用列表或配置格式不正确。");
        var routes=new List<Profile>();
        var entries=new List<Entry>();
        int bad=0;
        foreach(var x in root.Elements("profile")){
            try{
                var p=new Profile{Id=(string)x.Attribute("id"),Name=(string)x.Attribute("name"),
                    Host=(string)x.Attribute("host"),Port=(int)x.Attribute("port"),Test=(string)x.Attribute("test")??""};
                p.Validate();
                if(routes.Any(a=>a.Id==p.Id||a.Name==p.Name))throw new Exception("代理配置重复。");
                routes.Add(p);
            }catch{bad++;}
        }
        if(!routes.Any(p=>p.Id=="default")){
            if(root.Elements("profile").Any()||(string)root.Attribute("version")=="2")throw new Exception("默认代理配置无效。");
            routes.Add(new Profile());
        }
        foreach(var x in root.Elements("app")){
            try{
                var e=new Entry{Key=(string)x.Attribute("key"),Mode=(int)x.Attribute("mode"),
                    ProfileId=(string)x.Attribute("profile")??"default",Name=(string)x.Attribute("name")??"",Icon=(string)x.Attribute("icon")??""};
                if(e.BuiltIn)e.Id=Builtin(e.Key).Id;
                else{
                    if(!ValidPath(e.Key))throw new Exception();
                    e.Key=Path.GetFullPath(e.Key);
                    e.Id=(string)x.Attribute("id")??e.Id;
                    if(!ValidId(e.Id)||e.Id=="default")throw new Exception();
                }
                if(e.Mode<0||e.Mode>2||e.Name.Length>48||!routes.Any(p=>p.Id==e.ProfileId)||
                    entries.Any(a=>a.Id==e.Id||String.Equals(a.Key,e.Key,StringComparison.OrdinalIgnoreCase)))throw new Exception();
                if(e.Icon!=""&&(!LocalFile(e.Icon)||!new[]{".ico",".png",".jpg",".jpeg"}.Contains(Path.GetExtension(e.Icon).ToLowerInvariant())))throw new Exception();
                if(e.BuiltIn&&e.Mode==1)e.Mode=2;
                entries.Add(e);
            }catch{bad++;}
        }
        if((strict&&bad>0)||(entries.Count==0&&root.Elements().Any(x=>x.Name!="profile")))throw new Exception("配置中有无效条目。");
        foreach(string key in new[]{"ChatGPT","Antigravity"})if(!entries.Any(e=>e.Key==key))entries.Add(Builtin(key));
        string theme=(string)root.Attribute("theme");
        Theme=theme=="深色"||theme=="浅色"?theme:"系统";
        Profiles=routes;Apps=entries;
        return bad;
    }
    static void LoadApps(){
        Notice="";Recovering=false;
        if(!File.Exists(Config)&&!File.Exists(Config+".bak")){ParseSettings(new XElement("apps"),false);return;}
        try{
            int bad=ParseSettings(ReadXml(Config),false);
            if(bad>0){
                Notice="已跳过 "+bad+" 条无效设置。原配置保留在设置目录。";
                Log(Notice);
                PreserveInvalid();
            }
        }catch(Exception ex){
            Log(ex.Message);
            try{ParseSettings(ReadXml(Config+".bak"),true);Notice="配置损坏，已载入上一份备份。";}
            catch{ParseSettings(new XElement("apps"),false);Notice="配置损坏，已载入默认设置。";}
            PreserveInvalid();
        }
    }
    static void PreserveInvalid(){
        Recovering=true;
        try{
            string copy=Config+"."+File.GetLastWriteTimeUtc(Config).Ticks+".invalid";
            if(File.Exists(Config)&&!File.Exists(copy))File.Copy(Config,copy);
        }catch(Exception ex){Log(ex.Message);}
    }
    static XElement SettingsXml(){
        return new XElement("apps",new XAttribute("version",2),new XAttribute("theme",Theme),
            Profiles.Select(p=>new XElement("profile",new XAttribute("id",p.Id),new XAttribute("name",p.Name),
                new XAttribute("host",p.Host),new XAttribute("port",p.Port),new XAttribute("test",p.Test))),
            Apps.Select(a=>new XElement("app",new XAttribute("key",a.Key),new XAttribute("id",a.Id),
                new XAttribute("mode",a.Mode),new XAttribute("profile",a.ProfileId),new XAttribute("name",a.Name),new XAttribute("icon",a.Icon))));
    }
    static void SaveApps(){
        Directory.CreateDirectory(Path.GetDirectoryName(Config));
        string tmp=Config+"."+Guid.NewGuid()+".tmp";
        try {
            SettingsXml().Save(tmp);
            if(File.Exists(Config)){
                File.Replace(tmp,Config,Recovering?null:Config+".bak");
            }
            else File.Move(tmp,Config);
            Recovering=false;
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
}
