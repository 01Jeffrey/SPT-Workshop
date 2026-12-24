using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Linq;
using System.Threading.Tasks;
namespace Harbor
{
    partial class App
    {
        static void Put(string path,string value="mock"){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value);}
        public static async void CheckUI(Application app)
        {
            var baseDir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            try{
                var root=Path.GetDirectoryName(baseDir);
                Fs.Check(Path.GetFileName(Path.GetDirectoryName(root))=="checks" &&
                    System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(root),@"\Asim-[a-f0-9]{8}\z") && baseDir.EndsWith(@"\app"),"Invalid test root");
                var game=Path.Combine(root,"fake-game");
                foreach(var file in new[]{"EscapeFromTarkov.exe",@"BepInEx\plugins\sptushonka\SPTushonka.Core.dll",@"BepInEx\config\BepInEx.cfg",
                         @"SPT_Runtime\user\profiles\0123456789abcdef01234567.json"})Put(Path.Combine(game,file));
                Directory.CreateDirectory(Path.Combine(game,@"SPT_Runtime\user\mods"));
                string run=Path.Combine(game,"SPT_Runtime");
                string log=Path.Combine(run,@"user\logs\spt\spt"+DateTime.Now.ToString("yyyyMMdd")+".log");
                Put(log,"[SPTStartupHostedService] webserver已于https://example.invalid启动\n");
                var ui=new App();ui.Init();
                Put(Path.Combine(run,@"user\mods\Existing\server.dll"));
                Put(Path.Combine(game,@"BepInEx\plugins\Existing\client.dll"));
                ui.B("Refresh").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ui.B("Filter4").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Fs.Check(ui.outside.Count==1 && ui.outside[0].P.Category=="双端" &&
                    ui.Find<System.Windows.Controls.StackPanel>("Rows").Children.Count==1 &&
                    !ui.e.Scan().Any(),"manual mod filter did not find an existing pair");
                ui.B("Filter0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                string config=Path.Combine(run,@"user\Launcher\LauncherSettings.json");
                Put(config,"{\"EnableGamePath\":true,\"GamePath\":\"C:\\\\old-game\"}");
                bool denied=false;try{ui.CheckLaunchPath();}catch(IOException){denied=true;}
                Fs.Check(denied,"different launcher game root accepted");
                Put(config,"{\"EnableGamePath\":false,\"GamePath\":\"C:\\\\old-game\"}");
                ui.CheckLaunchPath();
                Fs.Check(ui.e.Game==game && ui.verified && ui.B("Play").IsEnabled,"Mock game not ready");
                ui.B("Nav2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ui.B("Backup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for(int n=0;n<40 && ui.busy;n++)await Task.Delay(100);
                Fs.Check(ui.e.Points().Count==1 && ui.C("Points").Items.Count==1 && ui.B("Restore").IsEnabled,"Backup UI failed");
                ui.B("Nav0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ui.B("Play").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(450);
                var other=new Engine(Path.Combine(root,"other-app"),Path.Combine(root,"other-game"));
                Fs.Check(other.Running()=="","Unrelated server was not ignored");
                Fs.Check(ui.e.LocalServer() && ui.e.Running()=="Server","SPT.Server was not recognized as the active server");
                bool locked=false;try{ui.e.Idle();}catch(IOException){locked=true;}
                Fs.Check(locked && ui.starting && !ui.B("Import").IsEnabled,"Running game lock failed");
                string flag=Path.Combine(run,"launcher-observed.txt");
                for(int n=0;n<80 && !File.Exists(flag);n++)await Task.Delay(100);
                await Task.Delay(500);
                Fs.Check(File.Exists(flag) && File.ReadAllText(flag)=="ready" && !ui.starting,"Launch sequence failed");
                File.WriteAllText(Path.Combine(baseDir,"result.txt"),"PASS  launcher path mismatch / unrelated server ignored / WPF navigation / profile backup UI / busy lock / skipped stale log / mock server ready before mock launcher / SPT_Runtime working directory");
                app.Shutdown(0);
            }catch(Exception ex){File.WriteAllText(Path.Combine(baseDir,"result.txt"),ex.ToString());app.Shutdown(1);}
        }
    }
    class UiSmoke
    {
        [STAThread]
        public static int Main()
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Dispatcher.BeginInvoke(new Action(()=>App.CheckUI(app)));
            return app.Run();
        }
    }
}
