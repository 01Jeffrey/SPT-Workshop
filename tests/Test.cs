using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
namespace Harbor
{
    static class Test
    {
        static int count=0;
        static void ok(bool yes,string msg){if(!yes)throw new Exception(msg);Console.WriteLine("PASS  "+msg);count++;}
        static void no(Action action,string msg){try{action();}catch(IOException){ok(true,msg);return;}throw new Exception("Not blocked: "+msg);}
        static void put(string path,string data="demo"){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,data);}
        static string zip(string path,params string[] names){
            using(var z=ZipFile.Open(path,ZipArchiveMode.Create))foreach(var name in names){
                var file=z.CreateEntry(name);using(var sw=new StreamWriter(file.Open()))sw.Write("data-"+name);
            }
            return path;
        }
        public static void Main(){
            var here=AppDomain.CurrentDomain.BaseDirectory;
            var temp=Fs.Safe(here,"test-"+Fs.Id().Substring(0,8));
            Fs.Check(!Fs.Exists(temp),"test folder exists");
            Directory.CreateDirectory(temp);
            try{
            string g=temp+"\\fake",h=temp+"\\mgr";
            foreach(var path in new[]{@"SPT_Runtime\Server.exe",@"SPT_Runtime\Launcher.exe","EscapeFromTarkov.exe",
                @"BepInEx\plugins\sptushonka\SPTushonka.Core.dll",@"BepInEx\config\BepInEx.cfg"})put(g+"\\"+path);
            foreach(string dir in Engine.Areas.Values)Directory.CreateDirectory(g+"\\"+dir);
            var e=new Engine(h,g);e.Ready();
            Func<string[]> tree=()=>Directory.GetFiles(g,"*",SearchOption.AllDirectories).OrderBy(x=>x).Select(x=>x+":"+Fs.Digest(x)).ToArray();
            var baseline=tree();
            string path1=zip(temp+"\\Dual.zip","root/SPT_Runtime/user/mods/Storm/A.dll","root/BepInEx/plugins/Snow.dll","root/BepInEx/config/Test.cfg","readme.md");
            var p=e.Import(path1);
            var ids=new[]{p.Id};
            ok(p.Parts.Count==3 && !e.Scan()[0].Active && baseline.SequenceEqual(tree()),"mixed import stays outside game");
            e.FailAt=2;
            no(()=>e.Change(ids,true),"injected failure");
            ok(!e.Interrupted && !e.Scan().Single().Active && baseline.SequenceEqual(tree()),"automatic rollback preserves initial bytes");
            e.FailAt=-1;e.Change(ids,true);
            ok(e.Scan()[0].Active && e.External(e.Scan()).Count==0 && File.Exists(g+@"\SPT_Runtime\user\mods\Storm\A.dll"),"server/client/config deployment");
            var part=p.Parts.Single(x=>x.Area=="client");
            var file=e.Target(part);
            ok(Fs.Identity(file)==part.Key,"same file on disk after enable");
            no(()=>e.Retire(p.Id,true),"active archive refused");
            var q=e.Import(zip(temp+"\\Conflict.zip","BepInEx/plugins/Snow.dll"));
            no(()=>e.Change(new[]{q.Id},true),"conflicting mod blocked");
            File.Move(file,file+".old");put(file,"foreign");
            no(()=>e.Change(ids,false),"replaced file not removed");
            ok(File.ReadAllText(file)=="foreign","foreign file unchanged");
            File.Delete(file);File.Move(file+".old",file);
            put(g+@"\SPT_Runtime\user\mods\Storm\new.json","user");
            e.Change(ids,false);ok(File.Exists(e.Stored(p,p.Parts.Single(x=>x.Area=="server"))+"\\new.json") && baseline.SequenceEqual(tree()),"config travels with mod and game returns to baseline");
            var op=new Journal{Label="test",Steps=p.Parts.Select(u=>new Step{PackId=p.Id,Key=u.Key,Relative=u.Relative,Enable=true}).ToList()};
            Fs.Write(e.Pending,op);File.Move(e.Stored(p,part),file);
            var next=new Engine(h,g);
            no(()=>next.Ready(),"interrupted transaction locks changes");next.Recover();
            ok(!next.Interrupted && baseline.SequenceEqual(tree()),"resume rollback across process restarts");
            e.Retire(p.Id,true);ok(e.Scan().Count==1,"archive without delete");
            e.Retire(p.Id,false);ok(e.Scan().Count==2,"restore archived mod");
            no(()=>e.Import(zip(temp+"\\bad.zip","BepInEx/plugins/../x.dll")),"ZIP traversal blocked");
            no(()=>e.Import(zip(temp+"\\core.zip","BepInEx/plugins/SPTushonka/X.dll")),"bundled components protected");
            no(()=>e.Import(zip(temp+"\\cfg.zip","BepInEx/plugins/X.dll","BepInEx/config/BepInEx.cfg")),"core configuration protected");
            no(()=>e.Import(zip(temp+"\\extra.zip","BepInEx/plugins/X.dll","GameAssembly.dll")),"unsupported extra files rejected");
            no(()=>e.Import(zip(temp+"\\same.zip","BepInEx/plugins/Foo.dll","BepInEx/plugins/foo.dll")),"case insensitive collision");
            no(()=>e.Import(zip(temp+"\\script.zip","BepInEx/plugins/Foo.dll","BepInEx/plugins/start.exe")),"embedded executables blocked");
            no(()=>e.Import(zip(temp+"\\abs.zip","C:/outside.dll")),"absolute paths rejected");
            no(()=>e.Import(g),"game folder rejected as input");
            var raw=temp+"\\Standalone.dll";put(raw);
            bool asked=false;try{e.Import(raw);}catch(ChooseSide){asked=true;}ok(asked,"loose DLL needs manual choice");
            var r=e.Import(raw,"client");put(temp+@"\Folder\user\mods\Blue\Blue.dll");
            var b=e.Import(temp+@"\Folder");
            e.Change(new[]{p.Id,r.Id,b.Id},true);
            ok(e.Scan().Count(x=>x.Active)==3,"loose DLL, folder and ZIP enabled together");
            e.Change(e.Scan().Where(x=>x.Active).Select(x=>x.P.Id),false);
            ok(tree().SequenceEqual(baseline),"return all managed mods to library");
            e.Change(ids,true);
            File.Move(file,file+".old");put(file,"foreign");
            string report=e.Emergency();
            ok(File.ReadAllText(file)=="foreign" && report.Contains("跳过") && p.Parts.Where(x=>x.Area!="client").All(x=>Fs.Exists(e.Stored(p,x))),"emergency mode withdraws verified parts only");
            File.Delete(file);File.Move(file+".old",file);
            e.Emergency();
            ok(tree().SequenceEqual(baseline) && e.Scan().All(x=>!x.Blocked && !x.Active),"emergency mode recovers remaining partial deployment");
            ok(e.Emergency().Contains(" 0 ") && tree().SequenceEqual(baseline),"repeated emergency action is inert");
            var name="0123456789abcdef01234567.json"; var save=Path.Combine(e.ProfileDir,name);
            put(save,"one");var snap=e.Backup(name,"test");
            ok(e.Backup(name,"test").Id==snap.Id && e.Points().Count==1,"identical save deduplicated");
            put(save,"two");e.RestoreSave(snap.Id);
            ok(File.ReadAllText(save)=="one" && e.Points().Count==2,"manual save restore preserves later progress");
            e.RestoreSave(e.Points().Single(x=>x.Id!=snap.Id).Id);
            ok(File.ReadAllText(save)=="two","undo save restore");
            put(e.Saves+"\\"+snap.Id+"\\"+name,"bad");
            no(()=>e.RestoreSave(snap.Id),"corrupted save backup blocked");
            ok(File.ReadAllText(save)=="two","save unchanged on failed check");
            Console.WriteLine(count+" checks passed");
            }finally{
            if(Path.GetDirectoryName(temp)==here.TrimEnd('\\') && Path.GetFileName(temp).StartsWith("test-")){Fs.Tree(temp);Directory.Delete(temp,true);}
            }
        }
    }
}
