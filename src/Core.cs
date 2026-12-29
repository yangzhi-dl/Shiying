using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace StudyDrop {
using Map = Dictionary<string,object>;

internal static class Txt {
    public static string Get(Map obj,string key){
        object o; return obj!=null && obj.TryGetValue(key,out o) && o!=null ? Convert.ToString(o,CultureInfo.InvariantCulture) : "";
    }
    public static double N(Map obj,string key){
        double n;
        return double.TryParse(Get(obj,key),NumberStyles.Float,CultureInfo.InvariantCulture,out n) && !double.IsInfinity(n) && !double.IsNaN(n) ? n : 0;
    }
    public static Map Dict(Map obj,string key){
        object o; return obj!=null&&obj.TryGetValue(key,out o) ? o as Map : null;
    }
    public static IEnumerable<Map> Rows(Map obj, string key){
        object o;
        if(obj!=null && obj.TryGetValue(key,out o) && o is IEnumerable)
            foreach(object row in (IEnumerable)o) if(row is Map) yield return (Map)row;
    }
    public static string Size(double n) {
        if(n<1)return "大小未知";
        var units=new[]{"B","KB","MB","GB","TB"};
        int i=0;
        while(n>=1024 && i<4){n/=1024; i++;}
        return n.ToString(i>=3?"0.00":"0.#",CultureInfo.InvariantCulture)+" "+units[i];
    }
    public static string Time(double sec) {
        if(sec<=0 || sec>315360000)return "--:--";
        var t=TimeSpan.FromSeconds(Math.Round(sec));
        return (t.TotalHours>=1?((int)t.TotalHours).ToString()+":":"")+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00");
    }
    public static string Safe(string name, int limit) {
        var clean=Regex.Replace(name,@"[\x00-\x1f<>:""/\\|?*%]+"," ").Replace("\u202e","").Replace("\u202d","");
        clean=Regex.Replace(clean,@"\s+"," ").Trim();
        if(clean.Length>limit) clean=clean.Substring(0,limit);
        if(clean.Length>0&&char.IsHighSurrogate(clean[clean.Length-1]))clean=clean.Substring(0,clean.Length-1);
        clean=clean.Trim(' ','.');
        if(Regex.IsMatch(clean,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))clean="_"+clean;
        return clean.Length>0?clean:"Video";
    }
    public static bool Domain(string host,string suffix){
        return host.Equals(suffix,StringComparison.OrdinalIgnoreCase)||host.EndsWith("."+suffix,StringComparison.OrdinalIgnoreCase);
    }
    public static string Site(string h){
        if(Domain(h,"youtube.com")||Domain(h,"youtu.be")||Domain(h,"youtube-nocookie.com"))return "YouTube";
        if(Domain(h,"bilibili.com")||Domain(h,"b23.tv")||Domain(h,"bili2233.cn")||Domain(h,"bilibili.tv"))return "哔哩哔哩";
        if(Domain(h,"douyin.com")||Domain(h,"iesdouyin.com"))return "抖音";
        return "";
    }
    public static List<string> Extract(string raw){
        var links=new List<string>(); var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(Match m in Regex.Matches(raw,@"(?i)https?://[^\s<>""'，。；！、【】（）《》\u4e00-\u9fff]+")){
            string s=m.Value.TrimEnd(')',']','}',',','.','!',';',':','?','。','"');
            Uri u;
            if(s.Length>4096 || !Uri.TryCreate(s,UriKind.Absolute,out u) || u.UserInfo!="" || !u.IsDefaultPort)continue;
            string site=Site(u.IdnHost);
            if(site.Length==0)continue;
            if(site=="YouTube"){
                Match video=Regex.Match(u.Query,@"[?&]v=([a-zA-Z0-9_-]{11})(?:[&#]|$)");
                if(!video.Success)video=Regex.Match(u.AbsolutePath,@"^/(?:shorts/|live/|embed/)?([a-zA-Z0-9_-]{11})(?:/|$)");
                if(video.Success)s="https://www.youtube.com/watch?v="+video.Groups[1].Value;
            } else if(site=="抖音"){
                Match id=Regex.Match(u.PathAndQuery,@"(?:/video/|modal_id=|aweme_id=)(\d{8,})");
                if(id.Success)s="https://www.douyin.com/video/"+id.Groups[1].Value;
            }
            if(seen.Add(s))links.Add(s);
        }
        return links;
    }
    public static string Error(string raw){
        string s=raw??"";
        if(Regex.IsMatch(s,@"429|too many requests",RegexOptions.IgnoreCase))return "平台暂时限制了请求频率，请稍后重试。";
        if(Regex.IsMatch(s,@"cookies?|login required|sign in|log in|登录|bot detection",RegexOptions.IgnoreCase))return "平台需要登录或验证，当前公开链接无法直接获取。";
        if(Regex.IsMatch(s,@"private video|members.only|premium.only|paywall|VIP",RegexOptions.IgnoreCase))return "该内容需要额外访问权限，当前无法获取。";
        if(s.Contains("403"))return "平台拒绝访问 (403)，请稍后重新解析。";
        if(Regex.IsMatch(s,@"timed out|unable to download|connection|winerror 100|resolve|ssl:|certificate verify",RegexOptions.IgnoreCase))return "无法连接平台，请检查网络或系统代理后重试。";
        if(s.Contains("Unsupported URL"))return "无法识别此分享链接，请复制浏览器中的单条视频网址。";
        if(s.Contains("Requested format"))return "当前没有所选画质或格式，请调整设置重试。";
        if(s.Contains("No space left")||s.Contains("disk space"))return "磁盘空间不足，请更换保存位置。";
        var lines=s.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        s=lines.LastOrDefault(x=>x.Contains("ERROR:"))??lines.LastOrDefault()??"下载失败，请检查链接后重试。";
        s=Regex.Replace(s,@"https?://\S+","[链接]").Replace("ERROR: ","").Trim();
        return s.Length>210?s.Substring(0,210)+"…":s;
    }
}

internal class Options {
    public string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"英语资料");
    public string Format="MP4";
    public int Height=1080;
    public bool English=true, Chinese=true, Auto=true, Lower=true, Dual=false;
    public Options Copy(){return (Options)MemberwiseClone();}
}
internal class Track {
    public string Code;
    public bool Auto;
}
internal class StreamInfo {
    public string Id,Type,V,A;
    public int H;
    public double Bytes;
    public bool Video,Audio;
    public StreamInfo(Map f,double duration){
        Id=Txt.Get(f,"format_id"); Type=Txt.Get(f,"ext");
        V=Txt.Get(f,"vcodec"); A=Txt.Get(f,"acodec");
        int w=(int)Txt.N(f,"width"), h=(int)Txt.N(f,"height");
        H=w>0 && h>0?Math.Min(h,w):h;
        Video=V!="none"&&(V!=""||H>0||Type=="mp4"||Type=="webm");
        Audio=A!="none" && (A!="" || !Video || (V==""&&H==0) || Txt.Get(f,"audio_ext")!="none");
        Bytes=Txt.N(f,"filesize"); if(Bytes<=0) Bytes=Txt.N(f,"filesize_approx");
        if(Bytes<=0) Bytes=duration*Txt.N(f,"tbr")*125;
    }
}
internal class Choice {
    public string Selector,Problem;
    public int Height;
    public double Bytes;
    public string Quality {get{return Height>0 ? Height+"p":"原始画质";}}
}
internal class Clip {
    public string Id,Title,Thumb,Maker;
    public double Duration;
    public List<StreamInfo> Streams=new List<StreamInfo>();
    public List<Track> Captions=new List<Track>();
    public static Clip Parse(string data){
        var json=new JavaScriptSerializer{MaxJsonLength=64*1024*1024,RecursionLimit=150};
        var obj=json.Deserialize<Map>(data);
        if(obj==null || obj.ContainsKey("entries")) throw new Exception("请粘贴单条视频链接，可一次添加多条。");
        var status=Txt.Get(obj,"live_status");
        if(status=="is_live"||status=="is_upcoming"||Txt.Get(obj,"is_live")=="True")throw new Exception("暂不处理直播，请在直播结束后添加回放。");
        var c=new Clip{Id=Txt.Get(obj,"id"),Title=Txt.Get(obj,"title"),Duration=Txt.N(obj,"duration"),Thumb=Txt.Get(obj,"thumbnail"),Maker=Txt.Get(obj,"uploader")};
        if(string.IsNullOrWhiteSpace(c.Id))throw new Exception("平台未返回视频编号，请检查网址。");
        if(string.IsNullOrWhiteSpace(c.Title))c.Title=c.Id;
        if(c.Thumb.Length==0)c.Thumb=Txt.Rows(obj,"thumbnails").Select(t=>Txt.Get(t,"url")).LastOrDefault()??"";
        if(c.Maker=="")c.Maker=Txt.Get(obj,"channel");
        foreach(var f in Txt.Rows(obj,"formats")){
            if(Txt.Get(f,"has_drm")=="True" || Txt.Get(f,"protocol")=="mhtml" || Txt.Get(f,"url")=="") continue;
            var stream=new StreamInfo(f,c.Duration);
            if((stream.Audio||stream.Video)&&Regex.IsMatch(stream.Id,@"^[\w.-]+$"))c.Streams.Add(stream);
        }
        foreach(bool auto in new[]{false,true}){
            Map langs=Txt.Dict(obj,auto?"automatic_captions":"subtitles");
            if(langs==null)continue;
            foreach(string lang in langs.Keys) {
                if(!Regex.IsMatch(lang,@"^(?i:(?:ai[-_])?(?:en|zh|cmn|yue)(?:[-_][A-Za-z0-9]+)*)$"))continue;
                if(Txt.Rows(langs,lang).Any(t=>Txt.Get(t,"url")!=""||Txt.Get(t,"data")!=""))
                    c.Captions.Add(new Track{Code=lang,Auto=auto||lang.StartsWith("ai-",StringComparison.OrdinalIgnoreCase)});
            }
        }
        return c;
    }
    public Track Subtitle(bool english,bool allowAuto) {
        var preferred=english?new[]{"en-orig","en","en-us","en-gb","en-ca","en-au"}:
            new[]{"zh-hans","zh-cn","zh-hans-orig","zh","zh-orig","zh-hans-en","zh-sg","zh-hant","zh-tw","zh-hk","cmn","yue"};
        return Captions.Where(t=> (allowAuto||!t.Auto) && Regex.IsMatch(t.Code,english?@"^(ai[-_])?en($|[-_])":@"^(ai[-_])?(zh|cmn|yue)($|[-_])",RegexOptions.IgnoreCase))
         .OrderBy(t=>t.Auto?1:0).ThenBy(t=>{
            string key=Regex.Replace(t.Code.ToLowerInvariant().Replace('_','-'),"^ai-","");
            int i=Array.IndexOf(preferred,key);
            if(i>=0)return i;
            return key.StartsWith("zh-hans-")?6:50+key.Length;
         }).FirstOrDefault();
    }
    public Choice Pick(Options o) {
        var pick=new Choice();
        bool music=o.Format=="MP3", web=o.Format=="WebM";
        var audio=Streams.Where(t=>!t.Video&&t.Audio)
            .OrderBy(t=>(web?t.Type=="webm":t.Type=="m4a")?1:0).ThenBy(t=>t.Bytes).LastOrDefault();
        if(music){
            pick.Selector=audio==null?"ba/b":audio.Id;
            pick.Bytes=Duration*24000;return pick;
        }
        var vids=Streams.Where(t=>t.Video&&(t.Audio||audio!=null)).ToList();
        var candidates=vids.Where(t=>o.Height==0||(o.Lower?t.H<=o.Height:t.H==o.Height))
            .OrderBy(t=>t.H)
            .ThenBy(t=>web?(t.Type=="webm"?2:0):(t.V.StartsWith("avc")||t.V.Contains("264")?3:t.Type=="mp4"?2:0))
            .ThenBy(t=>t.Bytes).ToList();
        var v=candidates.LastOrDefault();
        if(v==null){
            if(vids.Count==0&&o.Lower&&Streams.Count==0){
                pick.Selector="bv*+ba/b";return pick;
            }
            var heights=vids.Where(t=>t.H>0).Select(t=>t.H).Distinct().OrderByDescending(h=>h).Take(6).Select(h=>h+"p");
            var levels=string.Join(" / ",heights);
            pick.Problem=vids.Count==0?"没有可用的视频和音频组合。":"没有匹配的画质。"+(levels.Length==0?"请选择最高画质。":"可选 "+levels);
            return pick;
        }
        pick.Height=v.H;
        pick.Selector=v.Id+(v.Audio?"":"+"+audio.Id);
        pick.Bytes=v.Bytes<=0?0:v.Bytes+(v.Audio?0:audio.Bytes);
        return pick;
    }
}
}
