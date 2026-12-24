// Test fixture only. No networking and no reference to the installed game.
using System;
using System.IO;
using System.Threading;
using System.Reflection;
class Fixture
{
    static int Main()
    {
        var runtime=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        if(!runtime.EndsWith(@"\fake-game\SPT_Runtime") || runtime!=Environment.CurrentDirectory)return 1;
        var signal=Path.Combine(runtime,"launcher-observed.txt");
        if(Path.GetFileName(Assembly.GetExecutingAssembly().Location).EndsWith("Launcher.exe")){
            File.WriteAllText(signal,File.Exists("ready.flag")?"ready":"early");return 0;
        }
        Thread.Sleep(1550);
        File.WriteAllText("ready.flag","ok");
        string file=Path.Combine(runtime,@"user\logs\spt\spt"+DateTime.Now.ToString("yyyyMMdd")+".log");
        File.AppendAllText(file,"[SPTStartupHostedService] webserver已于https://example.invalid启动\n");
        for(int i=0;i<100 && !File.Exists(signal);i++) Thread.Sleep(100);
        return 0;
    }
}
