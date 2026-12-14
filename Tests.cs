using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
partial class Launcher {
 public static void TestAll(){
    string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
    Directory.CreateDirectory(folder);
    Config=Path.Combine(folder,"apps.xml");
    LoadApps();
    string file=Path.Combine(Environment.CurrentDirectory,"Sample.exe");
    Apps.Add(new Entry{Key=file,Mode=1});
    Apps[0].Mode=0;
    SaveApps();LoadApps();
    if(Apps.Count!=3||Apps[0].Mode!=0||Apps[2].Mode!=1)throw new Exception("Persistence");
    Window ui;
    using(var s=Resource("Chooser.xaml")) ui=(Window)System.Windows.Markup.XamlReader.Load(s);
    Populate(ui,true,x=>{});
    var panel=(WrapPanel)ui.FindName("Cards");
    var row=(Canvas)((Border)panel.Children[3]).Child;
    var combo=row.Children.OfType<ComboBox>().Single();
    if(combo.SelectedIndex!=1)throw new Exception("Selection");
    combo.SelectedIndex=2;
    LoadApps();
    if(Apps[2].Mode!=2)throw new Exception("Change");
    Populate(ui,false,x=>{});
    if(panel.Children.Count!=3)throw new Exception("Missing card");
    Environment.SetEnvironmentVariable("HTTP_PROXY","original");
    for(int mode=0;mode<3;mode++) {
        Apps[2].Mode=mode;
        File.Delete("result.txt");
        using(var child=Process.Start(StartInfo(file,mode))) {
            if(!child.WaitForExit(5000) || child.ExitCode!=0)throw new Exception("Test process failed");
        }
        for(int i=0;i<40&&!File.Exists("result.txt");i++)System.Threading.Thread.Sleep(80);
        System.Threading.Thread.Sleep(50);
        string output=File.ReadAllText("result.txt");
        Console.WriteLine(output);
        if(!output.StartsWith(mode==0?"original":Proxy)||output.Contains(Flag)!=(mode==2))throw new Exception("Launch options");
    }
    Populate(ui,true,x=>{});
    row=(Canvas)((Border)panel.Children[3]).Child;
    row.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    LoadApps();
    if(Apps.Count!=2 || !File.Exists(file))throw new Exception("Removal");
    File.Delete(Config);Directory.Delete(folder);
    Console.WriteLine("PASS");
 }
}
class Tests { [STAThread] static int Main(){try{Launcher.TestAll();return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}}}
