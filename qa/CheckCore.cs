using System;
using System.Text;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Shiying;
class CheckCore{
 static void Assert(bool x,string msg){if(!x)throw new Exception("FAIL "+msg);Console.WriteLine("PASS "+msg);}
 static int Main(string[] args){
  Console.OutputEncoding=Encoding.UTF8;
  try{
   Assert(Tools.Check=="","dependencies"); Console.WriteLine(Tools.FF);
   var links=Txt.Extract("https://youtube.com/watch?v=aaaaaaaaaaa&list=123 https://youtu.be/aaaaaaaaaaa\n 2.77 复制打开抖音 https://v.douyin.com/xYzt123/ 99 https://b23.tv/xxx，https://www.bilibili.com/video/BV2X4?p=2\nhttps://evil.youtube.com.attacker.invalid/test");
   Assert(links.Count==4,"parse share text and remove duplicates");
   string input=File.ReadAllText(args[0],Encoding.UTF8);
   var inspect=Engine.BaseArgs();inspect.AddRange(new[]{"--dump-single-json","--skip-download","--load-info-json","-"});
   input=Tools.Run(Tools.Yt,inspect,input,CancellationToken.None,null,45);
   var clip=Clip.Parse(input);var opts=new Options{Folder=Path.GetFullPath(args[1]),Dual=true};
   string cacheTest=Path.Combine(opts.Folder,"cache-test");
   string current=Path.Combine(cacheTest,".Shiying"),old=Path.Combine(cacheTest,".StudyDrop");
   Directory.CreateDirectory(Path.Combine(old,"paused"));
   Assert(Engine.StageRoot(cacheTest,"new")==current,"new downloads use Shiying");
   Assert(Engine.StageRoot(cacheTest,"paused")==old,"resume a v1.0.0 download");
   Directory.CreateDirectory(Path.Combine(current,"paused"));
   Assert(Engine.StageRoot(cacheTest,"paused")==current,"prefer the current partial download");
   Assert(clip.Title.Contains("英语听力"),"UTF-8 stdout + reusing inspected JSON");
   var vertical=Clip.Parse(input.Replace("\"height\": 1080","\"height\": 1920").Replace("\"width\": 1920","\"width\": 1080"));
   Assert(vertical.Pick(opts).Height==1080,"portrait short edge");
   Assert(clip.Subtitle(true,true).Code=="en-US"&&clip.Subtitle(false,true).Code=="zh-Hans","manual priority / auto fallback");
   Assert(clip.Subtitle(false,false)==null,"no automatic subtitles");
   Assert(clip.Pick(opts).Selector=="137+140","1080p + audio");
   opts.Height=1440; Assert(clip.Pick(opts).Height==1080,"automatic lower");opts.Lower=false;Assert(clip.Pick(opts).Problem!=null,"exact quality");
   opts.Lower=true;opts.Height=1080;
   Action<double,string> report=(p,s)=>Console.WriteLine("{0:0.0} {1}",p,s);
   if (args.Length<3){
   var result=Engine.Fetch(input,clip,opts,CancellationToken.None,report);
   Console.WriteLine(result.Path+" | "+result.Notice+" | "+result.Detail);
   Assert(File.Exists(result.Path)&&!result.Partial&&File.Exists(Path.ChangeExtension(result.Path,"en.srt"))&&File.Exists(Path.ChangeExtension(result.Path,"zh.srt")),"MP4 + SRT files");
   string bilingual=Path.ChangeExtension(result.Path,"en-zh.srt");
   Assert(File.ReadAllText(bilingual).Contains("Good morning!\r\n早上好！"),"bilingual SRT in English / Chinese order");
   var retry=Engine.Fetch(input,clip,opts,CancellationToken.None,report);Assert(retry.Notice.Contains("已存在"),"safe duplicate");
   opts.Format="MP3";opts.Chinese=opts.English=false;
   var mp3=Engine.Fetch(input,clip,opts,CancellationToken.None,report);Assert(File.Exists(mp3.Path),"MP3");
   opts.Format="WebM"; opts.Height=720;
   var webm=Engine.Fetch(input,clip,opts,CancellationToken.None,report);Assert(File.Exists(webm.Path),"WebM");
   var broken=input.Replace("/zh.srt","/not-found.srt");
   var errorOpts=new Options{Folder=Path.Combine(opts.Folder,"suberror"),English=false};
   var errorResult=Engine.Fetch(broken,Clip.Parse(broken),errorOpts,CancellationToken.None,report);
   Assert(errorResult.Partial&&File.Exists(errorResult.Path),"subtitle error keeps verified video");
   var missing=Clip.Parse(input);missing.Captions.Clear();
   var missingOpts=new Options{Folder=Path.Combine(opts.Folder,"missing")};
   var missingResult=Engine.Fetch(input,missing,missingOpts,CancellationToken.None,report);
   Assert(!missingResult.Partial&&File.Exists(missingResult.Path)&&missingResult.Notice.Contains("无英字"),"missing subs are optional");
   }
   var slow=input.Replace("/video.mp4","/slow.mp4"); var pauseOpts=new Options{Folder=Path.Combine(opts.Folder,"pause"),English=false,Chinese=false};
   using(var stop=new CancellationTokenSource()){
       bool stopped=false;
       try{Engine.Fetch(slow,Clip.Parse(slow),pauseOpts,stop.Token,(p,s)=>{if(p>14&&p<65)stop.Cancel();});}
       catch(OperationCanceledException){stopped=true;}
       Assert(stopped&&Directory.EnumerateFiles(pauseOpts.Folder,"*.part",SearchOption.AllDirectories).Any(t=>new FileInfo(t).Length>0),"pause keeps partial");
   }
   var again=Engine.Fetch(slow,Clip.Parse(slow),pauseOpts,CancellationToken.None,report);
   Assert(File.Exists(again.Path),"continue finished");
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
