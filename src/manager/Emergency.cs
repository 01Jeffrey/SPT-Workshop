using System;
using System.Threading;
using System.Windows.Forms;
using System.IO;
namespace Harbor
{
    static class EmergencyApp
    {
        [STAThread]
        public static int Main(string[] args)
        {
            const string title="SPT 应急停用";
            bool check=args.Length==1 && args[0]=="--check";
            try{
                bool owner;
                using(var mutex=new Mutex(true,@"Local\SPTLocalManager-48982",out owner)){
                    Fs.Check(owner,"请先关闭主程序。");
                    var e=Install.Open(AppDomain.CurrentDomain.BaseDirectory,check);
                    e.Validate();
                    if(check){e.Scan();return 0;}
                    e.Idle();
                    if(MessageBox.Show("要将本管理器启用的模组移回模组库吗？\n\n未完成的移动会先回退，无法确认归属的文件会跳过。不会回退存档，也不会清除模组运行后在其他位置产生的改动。\n\n请保持游戏、服务端和启动器关闭。",title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 0;
                    var result=e.Emergency();
                    MessageBox.Show(result,title,MessageBoxButtons.OK,result.Contains("跳过")?MessageBoxIcon.Warning:MessageBoxIcon.Information);
                    GC.KeepAlive(mutex);
                }
                return 0;
            }catch(OperationCanceledException){return 0;}catch(Exception ex){
                if(!check)MessageBox.Show(ex.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;
            }
        }
    }
}
