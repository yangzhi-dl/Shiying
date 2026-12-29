using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Linq;
using System.Text;
using System.Collections.Generic;
namespace StudyDrop {
internal partial class Shell {
    static byte[] Render(FrameworkElement root,int width,int height,double scale=1){
        var dimensions=new Size(width,height);root.Measure(dimensions);
        root.Arrange(new Rect(dimensions));root.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        bmp.Render(root);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var m=new MemoryStream()){enc.Save(m);return m.ToArray();}
    }
    void Snap(string name,int width,int height){
        var root=UI<Grid>("Page");
        File.WriteAllBytes("qa/"+name+".png",Render(root,width,height));
    }
    void Icon(){
        var tile=UI<Grid>("Logo");
        var frames=new List<byte[]>();int[] sizes=new[]{16,24,32,48,64,128,256};
        foreach(int size in sizes){
            var box=new Border{Background=new VisualBrush(tile){Stretch=Stretch.Uniform}};
            frames.Add(Render(box,40,40,size/40.0));
        }
        using(var f=new BinaryWriter(File.Create("src/app.ico"))){
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((byte)0);f.Write((byte)0);
                f.Write((short)1);f.Write((short)32);f.Write(frames[i].Length);f.Write(offset);offset+=frames[i].Length;
            }
            foreach(var frame in frames)f.Write(frame);
        }
    }
    int Flow(string jsonFile,string folder){
        var dispatch=System.Windows.Threading.Dispatcher.CurrentDispatcher;
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        var t=DateTime.UtcNow;bool asked=false,resumed=false;
        var context=new System.Windows.Threading.DispatcherSynchronizationContext(dispatch);
        System.Threading.SynchronizationContext.SetSynchronizationContext(context);
        options.Folder=folder;
        Input.Text="https://youtu.be/aaaaaaaaaaa\nhttps://b23.tv/o123456";
        Add(false);
        string sample=File.ReadAllText(jsonFile);
        foreach(var item in queue){
            item.Raw=item==queue[0]?sample.Replace("/video.mp4","/missing.mp4"):sample.Replace("/video.mp4","/slow.mp4");
            item.Clip=Clip.Parse(item.Raw);
            item.Probed=DateTime.UtcNow;item.Phase=Phase.Ready;
            item.Update(options);
        }
        UI<CheckBox>("Dual").IsChecked=true;
        Snap("ready",1096,742);
        Action click=()=>B("Start").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        timer.Tick+=(s,e)=>{
            if((DateTime.UtcNow-t).TotalSeconds>65){if(operation!=null)operation.Cancel();frame.Continue=false;return;}
            if(!asked&&active==queue[1]&&active.Percent>14&&active.Percent<65){asked=true;click();}
            if(asked&&paused&&!pausing&&!pumping&&!resumed){resumed=true;click();}
            if(!pumping&&!paused)frame.Continue=false;
        };
        timer.Start();click();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        timer.Stop();Snap("complete",1096,742);
        foreach(var row in queue)Console.WriteLine(row.Phase+" "+row.Error+" / "+(row.Result==null?"":row.Result.Detail));
        if(!asked||!resumed||queue[0].Phase!=Phase.Failed||queue[1].Phase!=Phase.Done||!File.Exists(Path.ChangeExtension(queue[1].Result.Path,"en-zh.srt")))
            throw new Exception("UI workflow did not complete");
        B("ClearDone").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(queue.Count!=1||queue[0].Phase!=Phase.Failed)throw new Exception("clean finished failed");
        Console.WriteLine("PASS WPF download click, failure isolation, pause/resume, bilingual, clear done");
        return 0;
    }
    public int Preview(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Length==2)return Flow(args[0],args[1]);
        UI<TextBlock>("Folder").Text=@"桌面\英语资料";
        Snap("home",1096,742);
        Console.WriteLine(options.Folder+" | "+Tools.Check);
        var json=File.ReadAllText("qa/work/fixture.json");
        string[] urls={"https://www.youtube.com/watch?v=aaaaaaaaaaa","https://www.bilibili.com/video/BVtest","https://www.douyin.com/video/123456789123456789"};
        string[] titles={"Real English Conversations  |  At the coffee shop","英语听力训练 · 日常口语跟读（第一期）","旅行英语｜在机场这样说"};
        Input.Text=string.Join("\n",urls);Add(false);
        if(queue.Count!=3)throw new Exception("add failed");
        for(int i=0;i<queue.Count;i++){
            var e=queue[i];e.Clip=Clip.Parse(json);e.Clip.Title=titles[i];e.Clip.Duration=1234-499*i;
            e.Phase=Phase.Ready;e.Update(options);
        }
        var first=queue[0];first.Phase=Phase.Fetching;first.Percent=43;first.Update(options);
        first.Progress(43,"视频  55%   3.2 MB/s   剩余 00:14");
        downloading=true;UpdateControls();Status("正在下载  1 / 3    "+first.Clip.Title);
        Snap("list",1096,742);
        downloading=false;first.Phase=Phase.Failed;first.Error="测试错误";first.Update(options);UpdateControls();
        UI<RadioButton>("Mp3").IsChecked=true;
        Snap("small",900,580);
        if(options.Format!="MP3")throw new Exception("format");
        Reset();if(options.Height!=1080||options.Format!="MP4"||!options.Chinese||!options.English)throw new Exception("reset");
        Remove(queue[2]);
        Console.WriteLine("PASS WPF startup, batch input, MP3, reset, remove, render");return 0;
    }
}
}
