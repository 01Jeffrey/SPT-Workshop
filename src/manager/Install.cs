using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace Harbor
{
    public class BindingInfo { public string game,build,identity; }
    public static class Install
    {
        internal const string Build="5.0.0-48982";
        internal static bool HasData(string root){
            foreach(string piece in new[]{"pending.json",@"Tuner\pending.json",@"Tuner\state.json","Library","Saves","Archive","Quarantine",@"Tuner\history"}){
                string path=Fs.Safe(root,piece);Fs.Guard(path);
                if(File.Exists(path) || (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any()))return true;
            }
            return false;
        }
        internal static string Pin(string root){
            string f=Fs.Safe(root,"installation.id");Fs.Guard(f);
            if(!File.Exists(f))return null;
            string key=Fs.Read<string>(f);
            Fs.Check(key!=null && Regex.IsMatch(key,@"\A[0-9A-F]{48}\z"),"安装标识不完整，请从原工具目录恢复 installation.id，避免混用历史记录。");
            return key;
        }
        internal static Engine ValidateAt(string root,string selected,string expected){
            Fs.Check(!String.IsNullOrWhiteSpace(selected) && Regex.IsMatch(selected,@"^[a-zA-Z]:[\\/]") &&
                !selected.Split('\\','/').Any(x=>x=="." || x==".."),"请选择完整的本地游戏路径。");
            var game=Path.GetFullPath(selected).TrimEnd('\\');
            Fs.Check(game.Length>2 && Directory.Exists(game),"原游戏目录找不到。若已改名或移动，请重新选择。");
            Fs.Check(new DriveInfo(Path.GetPathRoot(game)).DriveFormat=="NTFS","请将工具和游戏放到同一 NTFS 分区。");
            var engine=new Engine(root,game);engine.Validate();
            Fs.Check(expected==null || expected==engine.InstallKey,
                "这不是原来绑定的游戏目录。请选原安装移动后的目录。另一套游戏请单独解压一份干净的工具，以免混用存档和撤销记录。");
            return engine;
        }
        internal static void Save(Engine e){
            e.Validate();
            var pin=Pin(e.Home);
            Fs.Check(pin==null || pin==e.InstallKey || !HasData(e.Home),"安装标识不一致，请使用与存档和模组库对应的原目录。");
            string cfg=Fs.Safe(e.Home,"game.json");
            if(pin!=e.InstallKey)Fs.AtomicRecord(Fs.Safe(e.Home,"installation.id"),e.InstallKey);
            Fs.AtomicRecord(cfg,new BindingInfo{build=Build,game=e.Game,identity=e.InstallKey});
        }
        public static Engine Open(string basePath,bool check){
            var root=Path.GetFullPath(basePath).TrimEnd('\\');
            Fs.Check(root.Length>2,"请将工具解压到独立目录，不能直接放在磁盘根目录。");
            Fs.Guard(root);
            var cfg=Fs.Safe(root,"game.json");Fs.Guard(cfg);
            string pin=Pin(root),expected=pin;
            bool hasData=HasData(root);
            string error=null;
            if(Fs.Exists(cfg)){
                try{
                    var b=Fs.Read<BindingInfo>(cfg);
                    Fs.Check(b!=null && b.build==Build,"路径文件版本不匹配。");
                    if(!String.IsNullOrEmpty(b.identity)){
                        Fs.Check(Regex.IsMatch(b.identity,@"\A[0-9A-F]{48}\z"),"路径文件中的安装标识无效。");
                        if(expected==null)expected=b.identity;
                        Fs.Check(expected==b.identity,"安装标识与原目录不一致。");
                    }
                    var engine=ValidateAt(root,b.game,expected);
                    if(!check && (pin==null || b.identity==null))Save(engine);
                    return engine;
                }catch(Exception ex){if(check)throw;error=ex.Message;}
            }else Fs.Check(!check,"尚未选择游戏目录。");
            if(error!=null && MessageBox.Show(error+"\n\n重新定位同一套 SPT 游戏吗？取消不会更改原设置。","定位游戏目录",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)throw new OperationCanceledException();
            for(;;){
                using(var dialog=new OpenFileDialog{Title="选择同盘的 SPT 5.0.0 / 48982 游戏主程序",Filter="SPT 游戏主程序|EscapeFromTarkov.exe",CheckFileExists=true,Multiselect=false,RestoreDirectory=true}){
                    if(dialog.ShowDialog()!=DialogResult.OK)throw new OperationCanceledException();
                    try{
                        Fs.Check(Fs.CI.Equals(Path.GetFileName(dialog.FileName),"EscapeFromTarkov.exe"),"请选择游戏目录下的 EscapeFromTarkov.exe。");
                        var e=ValidateAt(root,Path.GetDirectoryName(dialog.FileName),hasData?expected:null);
                        if(hasData && expected==null){
                            Fs.Check(!File.Exists(e.Pending) && !e.TunerInterrupted && !e.Scan().Any(r=>r.Blocked),
                                "旧版记录无法核对，请先恢复原 game.json，或使用旧版完成中断操作。");
                            if(MessageBox.Show("旧版工具已有数据，但没有目录标识。请确认以下路径就是原安装目录。\n\n"+e.Game+
                                "\n\n选错目录可能混用还原记录。确定继续吗？","确认原安装",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                                throw new OperationCanceledException();
                        }
                        Save(e);return e;
                    }catch(OperationCanceledException){throw;}
                    catch(Exception ex){MessageBox.Show(ex.Message+"\n\n工具和游戏须在同一 NTFS 分区的不同文件夹内。请选择可写的短路径。","检查游戏安装",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                }
            }
        }
    }
}
