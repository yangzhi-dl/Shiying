using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Net;
using System.Windows.Media.Imaging;
using System.Windows.Media;

namespace Shiying {
using Map = Dictionary<string,object>;

internal static class Tools {
    public static readonly string Yt=Find("yt-dlp","yt-dlp.yt-dlp");
    public static readonly string FF=Find("ffmpeg","yt-dlp.FFmpeg");
    public static readonly string Probe=Find("ffprobe","yt-dlp.FFmpeg");
    public static readonly string Deno=Find("deno","DenoLand.Deno");
    public static string Check {
        get{
            var missing=new List<string>();
            if(Yt==null)missing.Add("yt-dlp"); if(FF==null||Probe==null)missing.Add("FFmpeg");
            if(Deno==null)missing.Add("Deno");
            return string.Join("、",missing);
        }
    }
    static string Find(string name,string package){
        string file=name+".exe";
        var paths=new List<string>();
        string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"AppData","Local","Microsoft","WinGet");
        paths.Add(Path.Combine(home,"Links"));
        try{
            string dir=Path.Combine(home,"Packages");
            if(Directory.Exists(dir))
            foreach(var root in Directory.GetDirectories(dir,package+"_*")){
                paths.Add(root);
                foreach(var sub in Directory.GetDirectories(root,"ffmpeg*"))paths.Add(Path.Combine(sub,"bin"));
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        foreach(var scope in new[]{EnvironmentVariableTarget.Process,EnvironmentVariableTarget.User,EnvironmentVariableTarget.Machine}){
            try{paths.AddRange((Environment.GetEnvironmentVariable("PATH",scope)??"").Split(';'));}
            catch(Exception){}
        }
        foreach(var p in paths){
            try{string dir=Environment.ExpandEnvironmentVariables(p.Trim(' ','"'));
                if(!Path.IsPathRooted(dir) || dir.StartsWith(@"\\")) continue;
                string target=Path.Combine(dir,file);if(File.Exists(target)) return target;
            }catch(Exception){}
        }
        return null;
    }

    public static string Arg(string a) {
        var b=new StringBuilder("\""); int back=0;
        foreach(char c in a){ if(c=='\\'){back++; continue;}
            if(c=='"'){b.Append('\\',back*2+1);}else b.Append('\\',back);
            b.Append(c); back=0;}
        return b.Append('\\',back*2).Append('"').ToString();
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a,string name);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job,uint exitcode);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    public static string Run(string exe,IEnumerable<string> args,string input,CancellationToken ct,Action<string> report,int timeout=0) {
        ct.ThrowIfCancellationRequested();
        if(exe==null)throw new Exception("缺少运行组件，请在使用说明中检查安装命令。");
        var utf=new UTF8Encoding(false);
        var start=new ProcessStartInfo(exe,string.Join(" ",args.Select(Arg))){
            UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,
            StandardOutputEncoding=utf,StandardErrorEncoding=utf,CreateNoWindow=true,
            WorkingDirectory=Path.GetDirectoryName(exe),WindowStyle=ProcessWindowStyle.Hidden};
        start.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
        using(var proc=Process.Start(start))
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            IntPtr job=CreateJobObject(IntPtr.Zero,null);
            bool bound=job!=IntPtr.Zero&&AssignProcessToJobObject(job,proc.Handle);
            if(timeout>0)limit.CancelAfter(TimeSpan.FromSeconds(timeout));
            try {
                using(limit.Token.Register(delegate {
                    try{
                        if(proc.HasExited)return;
                        if(bound&&TerminateJobObject(job,9))return;
                        string tool=Path.Combine(Environment.SystemDirectory,"taskkill.exe");
                        var si=new ProcessStartInfo(tool,"/T /F /PID "+proc.Id){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                        using(var stop=Process.Start(si)){stop.WaitForExit(2000);}
                        if(!proc.HasExited)proc.Kill();
                    }catch(Exception){try{if(!proc.HasExited)proc.Kill();}catch(Exception){}}
                })){
                    var err=proc.StandardError.ReadToEndAsync();
                    var output=Task.Run(delegate(){
                        string line; var buffer=new StringBuilder();
                        while((line=proc.StandardOutput.ReadLine())!=null) {
                            if(report!=null) report(line);
                            else if(buffer.Length<64*1024*1024)buffer.AppendLine(line);
                        }
                        return buffer.ToString();
                    });
                    try{
                        if(input!=null){
                            // A Windows yt-dlp build may read stdin using the OS code page. JSON escapes are encoding independent.
                            string ascii=Regex.Replace(input,@"[^\x00-\x7F]",m=>"\\u"+((int)m.Value[0]).ToString("x4"));
                            var bytes=utf.GetBytes(ascii);
                            proc.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                        }
                        proc.StandardInput.Close();
                    }catch(IOException){}
                    proc.WaitForExit();
                    string diagnostic=err.GetAwaiter().GetResult();
                    string data=output.GetAwaiter().GetResult();
                    ct.ThrowIfCancellationRequested();
                    if(limit.IsCancellationRequested)throw new Exception("请求超时，请检查网络后重试。");
                    if(proc.ExitCode!=0)throw new Exception(Txt.Error(diagnostic));
                    return data.Trim();
                }
            }finally{if(job!=IntPtr.Zero) CloseHandle(job);}
        }
    }
}
internal class Result {
    public string Path,Notice,Detail;
    public bool Partial;
}
internal class Engine {
    public static List<string> BaseArgs(){
        var a=new List<string>{"--ignore-config","--encoding","utf-8","--no-color","--no-playlist","--playlist-items","1","--no-warnings","--socket-timeout","22","--retries","3","--fragment-retries","3","--extractor-retries","2","--windows-filenames","--no-mtime"};
        if(Tools.FF!=null)a.AddRange(new[]{"--ffmpeg-location",Path.GetDirectoryName(Tools.FF)});
        if(Tools.Deno!=null)a.AddRange(new[]{"--js-runtimes","deno:"+Tools.Deno});
        return a;
    }
    public static string Resolve(string url,CancellationToken ct){
        Uri u=new Uri(url);
        if(!(u.Host=="v.douyin.com"||Txt.Domain(u.Host,"iesdouyin.com")))return url;
        try {
            for(int i=0;i<4;i++){
                ct.ThrowIfCancellationRequested();
                if(Txt.Site(u.IdnHost)!="抖音"||u.UserInfo!=""||!u.IsDefaultPort||!new[]{"http","https"}.Contains(u.Scheme))break;
                var m=Regex.Match(u.PathAndQuery,@"(?:/video/|modal_id=|aweme_id=)(\d{8,})");
                if(m.Success)return "https://www.douyin.com/video/"+m.Groups[1].Value;
                var req=(HttpWebRequest)WebRequest.Create(u);
                req.Method="GET";req.AllowAutoRedirect=false;req.Timeout=10000;req.ReadWriteTimeout=10000;
                req.UserAgent="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/130.0.0.0 Safari/537.36";
                using(ct.Register(req.Abort))using(var response=(HttpWebResponse)req.GetResponse()){
                    var next=response.Headers["Location"];if(string.IsNullOrWhiteSpace(next))break;u=new Uri(u,next);
                }
            }
        }catch(WebException){}catch(UriFormatException){}
        ct.ThrowIfCancellationRequested();return url;
    }
    public static string Inspect(string url,CancellationToken ct){
        var args=BaseArgs();
        args.AddRange(new[]{"--dump-single-json","--skip-download","--",Resolve(url,ct)});
        string raw=Tools.Run(Tools.Yt,args,null,ct,null,110);
        if(!raw.StartsWith("{"))throw new Exception("没有获取到视频信息，请检查链接是否公开。");
        return raw;
    }
    public static ImageSource Thumbnail(string link,CancellationToken ct) {
        try {
            Uri u;
            if(!Uri.TryCreate(link,UriKind.Absolute,out u) || (u.Scheme!="https"&&u.Scheme!="http") || !u.IsDefaultPort)return null;
            if(!new[]{"ytimg.com","youtube.com","hdslb.com","biliimg.com","bilibili.com","douyinpic.com","douyincdn.com","byteimg.com","douyin.com","pstatp.com","douyinstatic.com","snssdk.com"}.Any(x=>Txt.Domain(u.IdnHost,x)))return null;
            if(u.Scheme=="http")u=new UriBuilder(u){Scheme="https",Port=-1}.Uri;
            var r=(HttpWebRequest)WebRequest.Create(u);
            r.Timeout=7000;r.ReadWriteTimeout=7000;r.AllowAutoRedirect=false;r.UserAgent="Mozilla/5.0";
            if(Txt.Domain(u.Host,"hdslb.com"))r.Referer="https://www.bilibili.com/";
            using(ct.Register(r.Abort))using(var response=r.GetResponse())using(var stream=response.GetResponseStream())using(var data=new MemoryStream()){
                byte[] buf=new byte[16384];int n;
                while((n=stream.Read(buf,0,buf.Length))>0){ct.ThrowIfCancellationRequested();data.Write(buf,0,n);if(data.Length>5*1024*1024)return null;}
                data.Position=0;var img=new BitmapImage();img.BeginInit();img.DecodePixelWidth=320;img.CacheOption=BitmapCacheOption.OnLoad;
                img.StreamSource=data;img.EndInit();img.Freeze();return img;
            }
        }catch(Exception){return null;}
    }
    public static void ValidateFolder(string dir){
        if(!Path.IsPathRooted(dir)||dir.Length>165||!Regex.IsMatch(dir,@"^[A-Za-z]:\\"))throw new Exception("请选择较短的本地保存路径（不超过 165 个字符）。");
        Directory.CreateDirectory(dir);
    }
    public static string Verify(string path,bool music,CancellationToken ct){
        if(!File.Exists(path)||new FileInfo(path).Length<32)throw new Exception("没有生成完整的媒体文件，请重新尝试。");
        var raw=Tools.Run(Tools.Probe,new[]{"-v","error","-show_entries","stream=codec_type,width,height:format=duration,format_name","-of","json",path},null,ct,null,40);
        var info=new JavaScriptSerializer().Deserialize<Map>(raw);
        var streams=Txt.Rows(info,"streams").ToList();
        var v=streams.FirstOrDefault(s=>Txt.Get(s,"codec_type")=="video");
        if(!music&&v==null)throw new Exception("生成的文件缺少视频轨道。");
        if(music&&!streams.Any(s=>Txt.Get(s,"codec_type")=="audio"))throw new Exception("生成的文件缺少音轨。");
        var fmt=Txt.Get(Txt.Dict(info,"format"),"format_name").Split(',');
        if(!fmt.Contains(Path.GetExtension(path).TrimStart('.').ToLowerInvariant()))throw new Exception("输出文件格式异常，请切换格式后重试。");
        return music?"MP3":Txt.Get(v,"width")+" × "+Txt.Get(v,"height");
    }
    static string ProgressValue(double speed,double eta){
        return (speed>0?Txt.Size(speed)+"/s  ":"")+(eta>0?"剩余 "+Txt.Time(eta):"");
    }
    static double Num(string s){double n;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!double.IsNaN(n)&&!double.IsInfinity(n)?n:0;}
    internal static string StageRoot(string folder,string job){
        string current=Path.Combine(folder,".Shiying");
        // Resume an unfinished v1.0.0 job without moving any user files.
        string legacy=Path.Combine(folder,".StudyDrop");
        return !Directory.Exists(Path.Combine(current,job))&&Directory.Exists(Path.Combine(legacy,job))?legacy:current;
    }
    public static Result Fetch(string json,Clip clip,Options o,CancellationToken ct,Action<double,string> progress){
        var pick=clip.Pick(o);if(pick.Problem!=null)throw new Exception(pick.Problem);
        bool music=o.Format=="MP3";
        string ext=o.Format.ToLowerInvariant(),q=music?"MP3":pick.Height>0?pick.Height+"p":"source";
        ValidateFolder(o.Folder);
        string key=Txt.Safe(clip.Id,36);
        string suffix=" ["+key+"] ["+q+"]";
        int max=Math.Min(100,230-o.Folder.Length-suffix.Length);
        if(max<8)throw new Exception("目录过长，请换一个更短的保存位置。");
        string name=Txt.Safe(clip.Title,max)+suffix;
        string finalBase=Path.Combine(o.Folder,name);
        string final=finalBase+"."+ext;
        string job=key+"_"+q+"_"+ext;
        string stageRoot=StageRoot(o.Folder,job);
        string temp=Path.Combine(stageRoot,job);
        Directory.CreateDirectory(temp);
        string media=Path.Combine(temp,"media."+ext);
        var result=new Result{Path=final};
        var notes=new List<string>();var details=new List<string>();
        bool existed=File.Exists(final);
        if(!existed){
            progress(1,"正在连接下载源…");
            var a=BaseArgs();
            a.AddRange(new[]{"--load-info-json","-","--no-simulate","--continue","--no-overwrites","--no-write-subs","--no-write-auto-subs",
                "-P",temp,"-o","media.%(ext)s","-f",pick.Selector,"--newline","--progress","--progress-delta","0.4",
                "--progress-template","download:SD|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s|%(info.format_id)s",
                "--progress-template","postprocess:SDPOST|%(progress.status)s"});
            if(music)a.AddRange(new[]{"-x","--audio-format","mp3","--audio-quality","192K"});
            else if(ext=="mp4")a.AddRange(new[]{"--merge-output-format","mp4","--remux-video","mp4"});
            else a.AddRange(new[]{"--merge-output-format","mkv","--recode-video","webm"});
            double high=1;string[] ids=pick.Selector.Split('+');
            Tools.Run(Tools.Yt,a,json,ct,line=>{
                if(line.StartsWith("SDPOST|")||line.StartsWith("[Merger]")||line.StartsWith("[Video")||line.StartsWith("[ExtractAudio]")){
                    high=Math.Max(high,94);progress(high,"正在处理音视频…");return;
                }
                if(!line.StartsWith("SD|"))return;
                var v=line.Split('|');if(v.Length<7)return;
                double done=Num(v[1]),total=Num(v[2]);if(total<=0)total=Num(v[3]);
                double pct=total>0?Math.Min(1,done/total):0;
                bool second=ids.Length>1&&v[6]==ids[1];
                if(ids.Length>1)pct=second?.85+.15*pct:.85*pct;
                high=Math.Max(high,1+91*pct);
                progress(high,(music||second?"音频  ":"视频  ")+(total>0?Math.Round(done*100/total)+"%  ":"")+ProgressValue(Num(v[4]),Num(v[5])));
            });
            ct.ThrowIfCancellationRequested();
            progress(95,"正在检查媒体文件…");
            result.Detail=Verify(media,music,ct);
            if(!File.Exists(final))File.Move(media,final);
        } else {
            result.Detail=Verify(final,music,ct);notes.Add("已存在");
        }
        result.Detail+="  ·  "+Txt.Size(new FileInfo(final).Length);
        foreach(bool english in new[]{true,false}){
            if(!(english?o.English:o.Chinese))continue;
            ct.ThrowIfCancellationRequested();
            string label=english?"英":"中",shortName=english?"en":"zh";
            string ready=finalBase+"."+shortName+".srt";
            if(File.Exists(ready)&&new FileInfo(ready).Length>0){notes.Add(label+" ✓");continue;}
            var track=clip.Subtitle(english,o.Auto);
            if(track==null){notes.Add("无"+label+"字");details.Add((english?"英文":"中文")+"字幕未提供");continue;}
            string code=track.Code;
            progress(english?96:98,"正在保存"+(english?"英文":"中文")+(track.Auto?"自动":"")+"字幕…");
            try {
                var sub=BaseArgs();
                sub.AddRange(new[]{"--load-info-json","-","--skip-download","--no-overwrites","--write-subs","--sub-langs",Regex.Escape(code),"--sub-format","srt/vtt/best","--convert-subs","srt","-P",temp,"-o","sub-"+shortName+".%(ext)s"});
                if(track.Auto)sub.Add("--write-auto-subs");
                Tools.Run(Tools.Yt,sub,json,ct,null,100);
                string found=Path.Combine(temp,"sub-"+shortName+"."+code+".srt");
                if(!File.Exists(found)||new FileInfo(found).Length==0)throw new Exception("平台没有返回可用的 SRT 字幕。");
                if(!File.Exists(ready))File.Move(found,ready);
                else if(new FileInfo(ready).Length==0)throw new Exception("目标目录有同名空字幕，请检查。");
                notes.Add(label+(track.Auto?" 自动":" ✓"));details.Add((english?"英文":"中文")+"字幕 · "+code+(track.Auto?"（自动）":""));
            }catch(OperationCanceledException){throw;}
            catch(Exception ex){result.Partial=true;notes.Add(label+"字失败");details.Add((english?"英文":"中文")+"字幕失败 · "+Txt.Error(ex.Message));}
        }
        if(o.Dual&&o.English&&o.Chinese&&File.Exists(finalBase+".en.srt")&&File.Exists(finalBase+".zh.srt")){
            string merged=finalBase+".en-zh.srt";
            if(!File.Exists(merged)){
                try{
                    ct.ThrowIfCancellationRequested();
                    progress(99,"正在合并双语字幕…");
                    string tempSub=Path.Combine(temp,"bilingual.srt");
                    Bilingual.Merge(finalBase+".en.srt",finalBase+".zh.srt",tempSub);
                    File.Move(tempSub,merged);
                }catch(OperationCanceledException){throw;}
                catch(Exception ex){result.Partial=true;notes.Add("合并失败");details.Add("双语合并失败 · "+Txt.Error(ex.Message));}
            }
            if(File.Exists(merged)){notes.Add("双语 ✓");details.Add("双语字幕 · .en-zh.srt");}
        }
        result.Notice=string.Join("  ",notes);
        if(details.Count>0)result.Detail+="\n"+string.Join("\n",details);
        try{Directory.Delete(temp,false);Directory.Delete(stageRoot,false);}catch(IOException){}catch(UnauthorizedAccessException){}
        return result;
    }
}
}
