using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

class LeagueChinese {
    static readonly string riot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games");
    static string ProductFile(string id) { return Path.Combine(riot, "Metadata", id, id + ".product_settings.yaml"); }
    static readonly Regex block = new Regex(@"(?m)^settings:[ \t]*\r?\n(?:(?:[ \t]+[^\n]*|\r?)\n)*");
    static readonly Regex field = new Regex("(?m)^[ \\t]+locale:[ \\t]*[\"']?(?<value>[a-z]{2}_[A-Z]{2})[\"']?[ \\t]*(?:#[^\\r\\n]*)?\\r?$");
    static readonly Regex launchLocale = new Regex(@"--locale=(?<value>[a-z]{2}_[A-Z]{2})\b");
    static readonly Encoding bytes = Encoding.GetEncoding(28591);
    static bool SetLocale(string path, string target) {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
            if (f.Length > 1024*1024) throw new InvalidDataException("产品文件大小异常。");
            byte[] data = new BinaryReader(f).ReadBytes((int)f.Length);
            var sections = block.Matches(bytes.GetString(data));
            if (sections.Count != 1) throw new InvalidDataException("无法识别 settings 段。");
            var fields = field.Matches(sections[0].Value);
            if (fields.Count != 1) throw new InvalidDataException("无法唯一识别当前语言。");
            var value = fields[0].Groups["value"];
            if (value.Value == target) return false;
            f.Position = sections[0].Index + value.Index;
            f.Write(bytes.GetBytes(target), 0, 5);
            f.Flush();
            return true;
        }
    }
    static bool Playing() {
        foreach (var name in new[]{"League of Legends","TFTClient-Win64-Shipping"}) {
            var processes = Process.GetProcessesByName(name);
            foreach (var p in processes) p.Dispose();
            if (processes.Length > 0) return true;
        }
        return false;
    }
    static string[] Logs(string folder) {
        return folder != null && Directory.Exists(folder) ? Directory.GetFiles(folder, "*_LeagueClient.log") : new string[0];
    }
    static string Actual(string path) {
        using (var f = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(f)) {
            for (int i=0;i<500;i++) {
                string line=r.ReadLine();
                if (line==null) break;
                var match=launchLocale.Match(line);
                if (match.Success) return match.Groups["value"].Value;
            }
        }
        return null;
    }
    static void Sync(string[] paths, string target, string[] states) {
        for (int i=0;i<paths.Length;i++) {
            string name = i==0 ? "英雄联盟" : "独立 TFT";
            string state;
            try {
                bool changed=SetLocale(paths[i],target);
                state="产品语言 "+target;
                if (changed) states[i]=null;
            } catch (FileNotFoundException) { state="未找到产品设置，等待安装或更新。"; }
              catch (DirectoryNotFoundException) { state="未找到安装目录。"; }
              catch (IOException ex) { state="等待重试："+ex.Message; }
              catch (UnauthorizedAccessException) { state="无法访问产品设置，等待重试。"; }
              catch (InvalidDataException ex) { state=ex.Message; }
            if (states[i]!=state) Console.WriteLine(name+"  "+state);
            states[i]=state;
        }
    }
    static void Run() {
        string[] paths={ProductFile("league_of_legends.live"),ProductFile("teamfighttactics.live")};
        if (!paths.Any(File.Exists)) throw new FileNotFoundException("未找到英雄联盟或独立 TFT 的正式服产品设置。");
        string[] states=new string[paths.Length];
        const string target="zh_CN";
        string logs=null;
        try {
            var root=Regex.Match(File.ReadAllText(paths[0]),"(?m)^product_install_full_path:[ \\t]*\"([^\"\\r\\n]+)\"");
            if(root.Success) logs=Path.Combine(root.Groups[1].Value,@"Logs\LeagueClient Logs");
        } catch(IOException) { } catch(UnauthorizedAccessException) { }
        var records=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(riot,"RiotClientInstalls.json")));
        var client=Convert.ToString(records["rc_live"]);
        if (!File.Exists(client) || !string.Equals(Path.GetFileName(client),"RiotClientServices.exe",StringComparison.OrdinalIgnoreCase)) throw new FileNotFoundException("找不到 Riot 启动器。");
        if(Playing()) throw new InvalidOperationException("请在对局结束后使用。");
        var seen=new HashSet<string>(Logs(logs),StringComparer.OrdinalIgnoreCase);
        Sync(paths,target,states);
        Process.Start(new ProcessStartInfo(client){UseShellExecute=false}).Dispose();
        Console.WriteLine("正在同时监测英雄联盟和独立 TFT 的大陆简体中文设置。按 Q 退出。");
        bool busy=false;
        while(true) {
            if(Console.KeyAvailable && Console.ReadKey(true).Key==ConsoleKey.Q) return;
            if(!Playing()) {
                try {
                    Sync(paths,target,states);
                    foreach(var file in Logs(logs).Where(p=>!seen.Contains(p))) {
                        var actual=Actual(file);
                        if(actual==null) continue;
                        seen.Add(file);
                        Console.WriteLine(actual==target ? "新大厅的启动日志已确认语言参数为 "+actual+"。请检查大厅文字。" : "新大厅实际使用 "+actual+"。请从系统托盘退出 Riot，再正常打开并重试一次。");
                    }
                    busy=false;
                } catch(IOException ex) {
                    if(!busy) Console.WriteLine("暂时无法访问文件，将重试。"+ex.Message);
                    busy=true;
                }
            }
            Thread.Sleep(500);
        }
    }
    static int Main(string[] args) {
        try {
            if(args.Length==2 && args[0]=="--test-copy") {
                string copy=Path.GetFullPath(args[1]);
                if(!copy.EndsWith(".fixture",StringComparison.OrdinalIgnoreCase)) return 2;
                SetLocale(copy,"zh_CN"); return 0;
            }
            bool owner;
            using(var gate=new Mutex(true,@"Local\LeagueChineseSessionLauncher",out owner)) {
                if(!owner) throw new InvalidOperationException("已有一个中文启动助手窗口。");
                Run();
            }
            return 0;
        } catch(Exception ex) {
            Console.Error.WriteLine(ex.Message);
            if(args.Length==0) {Console.WriteLine("按回车退出。"); Console.ReadLine();}
            return 1;
        }
    }
}
