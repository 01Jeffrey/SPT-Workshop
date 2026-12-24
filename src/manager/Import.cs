using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace Harbor
{
    public class ChooseSide : Exception { }
    internal class InputFile { public string Path,Dest; public long Size; public Func<Stream> Open; }
    public partial class Engine
    {
        static readonly Regex Layout=new Regex(@"^(?:(?<outer>[^\\]+(?:\\[^\\]+)*)\\)?(?<route>BepInEx\\plugins|BepInEx\\config|user\\mods)\\(?<tail>.+)$",RegexOptions.IgnoreCase);
        static bool Note(string path)
        {
            return Regex.IsMatch(Path.GetFileName(path),@"^(read[ _-]?me|license|licence|changes|changelog|说明|安装说明|使用说明|更新日志)(?:[ ._-].*)?$",RegexOptions.IgnoreCase)
                || Regex.IsMatch(Path.GetExtension(path),@"^\.(md|txt|png|jpg|jpeg|pdf|webp|url)$",RegexOptions.IgnoreCase);
        }
        static void AddInput(List<InputFile> list,string path,long length,Func<Stream> open)
        {
            string rel=path.Replace('/','\\');
            foreach(var bit in rel.Split('\\'))Fs.Name(bit);
            Fs.Check(list.Count<15000 && length>=0 && length<=2147483648L,"单包最多 15000 个文件，单文件最大 2 GB。");
            Fs.Check(rel.Length<236,"压缩包内路径过长");
            if(rel.StartsWith("__MACOSX\\",StringComparison.OrdinalIgnoreCase) || Fs.CI.Equals(Path.GetFileName(rel),".DS_Store") || Fs.CI.Equals(Path.GetFileName(rel),"Thumbs.db"))return;
            list.Add(new InputFile{Path=rel,Size=length,Open=open});
        }
        void ReadFolder(string root,string dir,List<InputFile> list)
        {
            Fs.Guard(dir);
            foreach(var path in Directory.EnumerateFileSystemEntries(dir)){
                Fs.Exists(path);
                if(Directory.Exists(path)) ReadFolder(root,path,list);
                else AddInput(list,path.Substring(root.Length+1),new FileInfo(path).Length,()=>File.OpenRead(path));
            }
        }
        public Pack Import(string source,string manualSide=null)
        {
            Ready();
            string path=Path.GetFullPath(source).TrimEnd('\\');
            Fs.Guard(path);
            foreach(string excluded in new[]{Home,Game}){
                Fs.Check(!(path+"\\").StartsWith(excluded+"\\",StringComparison.OrdinalIgnoreCase)
                    && !(excluded+"\\").StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase),
                    "请从游戏和管理器之外的下载目录导入，不能把安装目录本身作为模组。");
            }
            var files=new List<InputFile>();
            if(Directory.Exists(path)){
                ReadFolder(path,path,files);string title=Path.GetFileName(path);
                if(Fs.CI.Equals(title,"BepInEx") || Fs.CI.Equals(title,"user"))
                    foreach(var f in files) f.Path=title+"\\"+f.Path;
                return Install(title,files,manualSide);
            }
            string ext=Path.GetExtension(path),titleFile=Path.GetFileNameWithoutExtension(path);
            if(Fs.CI.Equals(ext,".dll")){
                AddInput(files,Path.GetFileName(path),new FileInfo(path).Length,()=>File.OpenRead(path));
                return Install(titleFile,files,manualSide);
            }
            Fs.Check(Fs.CI.Equals(ext,".zip"),"请选择 ZIP、已解压的模组文件夹或 DLL。7z / RAR 请先自行解压。");
            using(var zip=ZipFile.OpenRead(path)){
                Fs.Check(zip.Entries.Count<=20000,"压缩包条目过多");
                foreach(var e in zip.Entries){
                    Fs.Check(((e.ExternalAttributes>>16)&0xF000)!=0xA000 && (e.ExternalAttributes & 0x400)==0,"不支持压缩包内的链接。");
                    if(e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")){
                        foreach(string bit in e.FullName.Substring(0,e.FullName.Length-1).Replace('/','\\').Split('\\')) Fs.Name(bit);
                        continue;
                    }
                    AddInput(files,e.FullName,e.Length,()=>e.Open());
                }
                return Install(titleFile,files,manualSide);
            }
        }
        Pack Install(string title,List<InputFile> files,string manualSide)
        {
            Fs.Name(title);
            Fs.Check(files.Any(f=>Fs.CI.Equals(Path.GetExtension(f.Path),".dll")),"没有找到 DLL。此版只接受含 DLL 的 SPT 5 模组，请检查版本。");
            Fs.Check(files.Sum(f=>f.Size)<=4294967296L,"模组总大小超过 4 GB，已停止。");
            bool standard=files.Any(f=>Layout.IsMatch(f.Path));
            if(!standard){
                foreach(var f in files){
                    Fs.Check(!Regex.IsMatch(f.Path,@"(^|\\)(SPT_Runtime|SPT_Data|user|BepInEx|EscapeFromTarkov_Data|GameAssembly\.dll|winhttp\.dll|version\.dll|doorstop_config\.ini|SPT\.Server\.dll|sptushonka[^\\]*)(\\|$)",RegexOptions.IgnoreCase),
                        "包含受保护的路径或不支持的安装结构："+f.Path);
                }
                if(manualSide==null)throw new ChooseSide();
                Fs.Check(manualSide=="client" || manualSide=="server","请选择正确的安装类型。");
            }
            var p=new Pack{Id=Fs.Id(),Title=title,Added=DateTime.Now.ToString("yyyy-MM-dd HH:mm")};
            var units=new Dictionary<string,Unit>(Fs.CI);
            var outputs=new HashSet<string>(Fs.CI);
            var rawTop=files.Where(f=>!Note(f.Path)).Select(f=>f.Path.Split('\\')[0]).Distinct(Fs.CI).ToList();
            bool wrapped=rawTop.Count==1 && files.Any(f=>f.Path.StartsWith(rawTop[0]+"\\",StringComparison.OrdinalIgnoreCase));
            var stage=Fs.Safe(Home,"Inbox\\"+p.Id);
            foreach(var f in files){
                string area,tail;
                if(standard){
                    var match=Layout.Match(f.Path);
                    if(!match.Success){if(Note(f.Path))continue;throw new IOException("包内有无法管理的文件，整包未导入。\n"+f.Path);}
                    var route=match.Groups["route"].Value;
                    area=Fs.CI.Equals(route,@"user\mods")?"server":Fs.CI.Equals(route,@"BepInEx\plugins")?"client":"config";
                    tail=match.Groups["tail"].Value;
                    if(!tail.Contains("\\") && Note(tail))continue;
                    if(area=="server" && !tail.Contains("\\"))throw new IOException("服务端文件须放在 user\\mods 下的独立模组文件夹中。\n"+tail);
                    if(area=="config")Fs.Check(Regex.IsMatch(tail,@"\.(cfg|json|ini|xml|yaml|yml|toml)$",RegexOptions.IgnoreCase),"不支持的配置文件："+tail);
                }else{
                    area=manualSide;
                    if(wrapped && !f.Path.Contains("\\") && Note(f.Path))continue;
                    tail=wrapped?f.Path:title+"\\"+f.Path;
                }
                Fs.Check(!Regex.IsMatch(tail,@"\.(exe|com|bat|ps1|cmd|psm1|js|vbs|scr|url|lnk|msi|hta|reg|sys|pif|wsf)$",RegexOptions.IgnoreCase),
                    "包含不支持的外部脚本或程序："+tail);
                string name=tail.Split('\\')[0]; CheckPart(area,name);
                f.Dest=area+"\\"+tail;
                Fs.Check(outputs.Add(f.Dest),"包内有同名路径："+tail);
                Fs.Safe(Game,Areas[area]+"\\"+tail);Fs.Safe(stage,"payload\\"+f.Dest);
                Fs.Safe(Package(p.Id),"payload\\"+f.Dest);
                var key=area+"\\"+name;
                if(!units.ContainsKey(key))units[key]=new Unit{Area=area,Name=name,Folder=tail.Contains("\\")};
                Fs.Check(units[key].Folder==tail.Contains("\\"),"文件和目录同名："+name);
                p.Size+=f.Size;p.Count++;
            }
            p.Parts=units.Values.ToList();
            Fs.Check(p.Parts.Count>0 && p.Parts.Count<=512,"模组顶层项目数量异常。");
            foreach(string area in p.Parts.Select(u=>u.Area).Distinct().Where(a=>a!="config"))
                Fs.Check(outputs.Any(v=>v.StartsWith(area+"\\") && v.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)),"此包有一端缺少 DLL，请核实模组版本。");
            Fs.Check(p.Parts.Any(u=>u.Area!="config"),"没有可安装的模组。");
            foreach(var row in Scan()){
                Fs.Check(!Fs.CI.Equals(row.P.Title,title) || !new HashSet<string>(row.P.Parts.Select(u=>u.Relative),Fs.CI).SetEquals(units.Keys),
                    "库中已有同名同路径的模组。更新前请先停用并归档旧版。");
            }
            Fs.Check(new DriveInfo(Path.GetPathRoot(Home)).AvailableFreeSpace > p.Size+67108864L,"剩余磁盘空间不足。");
            Fs.Guard(stage);Fs.Check(!Fs.Exists(stage),"导入目录已存在");
            Directory.CreateDirectory(stage);
            try{
                byte[] buf=new byte[131072];
                foreach(var f in files.Where(f=>f.Dest!=null)){
                    string dest=Fs.Safe(stage,"payload\\"+f.Dest);
                    Fs.Guard(dest);Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using(var input=f.Open())using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        long size=0;int n;
                        while((n=input.Read(buf,0,buf.Length))>0){size+=n;Fs.Check(size<=f.Size,"解压数据超出声明长度。");output.Write(buf,0,n);}
                        Fs.Check(size==f.Size,"文件内容不完整："+f.Path);
                    }
                }
                foreach(var u in p.Parts)u.Key=Fs.Identity(Fs.Safe(stage,"payload\\"+u.Relative));
                Fs.Write(Path.Combine(stage,"manifest.json"),p);
                Directory.Move(stage,Package(p.Id));
            }catch{
                // Only the unique, unpublished staging directory created above can be removed.
                try{Fs.Tree(stage);Directory.Delete(stage,true);}catch{}
                throw;
            }
            Log("导入并保持停用    "+p.Title+"    "+p.Category);return p;
        }
    }
}
