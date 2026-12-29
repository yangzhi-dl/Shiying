using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Net;
using Forms = System.Windows.Forms;
using System.Runtime.InteropServices;

[assembly:AssemblyTitle("拾影 StudyDrop")]
[assembly:AssemblyProduct("StudyDrop")]
[assembly:AssemblyDescription("本地视频下载与双语字幕工具")]
[assembly:AssemblyVersion("1.0.0.0")]

namespace StudyDrop {
internal enum Phase { Pending,Probing,Ready,Fetching,Failed,Done,Partial,Paused }
internal class Entry {
    public string Url,Site,Raw,Error;
    public Clip Clip;
    public Choice Plan;
    public Options Used;
    public DateTime Probed;
    public Result Result;
    public bool RetryRun,FailedInFetch;
    public Phase Phase=Phase.Pending;
    public Border View;
    public double Percent;
    public CancellationTokenSource Cover=new CancellationTokenSource();
    public Entry(string url){
        Url=url;Site=Txt.Site(new Uri(url).Host);
        View=(Border)Shell.Load("Row.xaml");View.DataContext=this;
        Set("Site",Site,Site=="YouTube"?"#C13F57":Site=="抖音"?"#19263D":"#188ABB");
        Find<Border>("Poster").Background=Shell.Color(Site=="YouTube"?"#FFF0F1":Site=="抖音"?"#E5EAF4":"#E2F6FF");
        Find<System.Windows.Shapes.Path>("Triangle").Fill=Shell.Color(Site=="YouTube"?"#EE8195":Site=="抖音"?"#627286":"#6FC0E8");
        Find<Grid>("Track").SizeChanged+=(s,e)=>Bar(Percent);
    }
    public T Find<T>(string name) where T:FrameworkElement {return (T)View.FindName(name);}
    void Set(string name,string value,string color=null){
        var t=Find<TextBlock>(name);t.Text=value;t.ToolTip=value;
        if(color!=null)t.Foreground=Shell.Color(color);
    }
    public void Bar(double percent){
        Percent=percent;
        Find<Border>("Fill").Width=Find<Grid>("Track").ActualWidth*Math.Min(1,Math.Max(0,percent/100));
    }
    public void Progress(double pct,string detail){
        Bar(pct);Set("State",Math.Floor(pct)+"%   ·   "+detail,"#285BDB");
    }
    public void Update(Options defaults){
        var o=Used??defaults;
        Set("VideoTitle",Clip==null?Url:Clip.Title);
        Find<TextBlock>("VideoTitle").ToolTip=(Clip==null?"":Clip.Title+"\n"+(Clip.Maker!=""?Clip.Maker+"\n":""))+Url;
        Set("Duration",Clip==null?"--:--":Txt.Time(Clip.Duration));
        string info="",note="等待解析",color="#7A8BA5",detail=null,icon="",tip="";
        bool active=Phase==Phase.Fetching||Phase==Phase.Probing;
        if(Clip!=null){
            Plan=Clip.Pick(o);
            info=o.Format+"   ·   "+(o.Format=="MP3"?"192 kbps":Plan.Problem==null?Plan.Quality:"待选画质");
            if(Plan.Bytes>0)info+="   ·   约 "+Txt.Size(Plan.Bytes);
            var en=Clip.Subtitle(true,o.Auto);var zh=Clip.Subtitle(false,o.Auto);
            detail=info+"\n"+(en==null?"无英文字幕":"英文 "+en.Code+(en.Auto?"（自动）":""))+"    "+(zh==null?"无中文字幕":"中文 "+zh.Code+(zh.Auto?"（自动）":""));
            if(o.Format=="WebM")detail+="\n若需转码，可能耗时较长。";
        }
        Set("Meta",info);
        Find<TextBlock>("Meta").ToolTip=detail;
        if(Phase==Phase.Probing){note="正在解析视频信息…";color="#335EDA";}
        if(Phase==Phase.Fetching){note="正在连接下载源…";color="#335EDA";}
        if(Phase==Phase.Ready){
            if(Plan.Problem!=null){note=Plan.Problem;color="#B06717";}
            else{
                var tags=new List<string>();
                var en=Clip.Subtitle(true,o.Auto);var zh=Clip.Subtitle(false,o.Auto);
                if(o.English)tags.Add(en==null?"无英文字幕":en.Auto?"英字（自动）":"英文字幕");
                if(o.Chinese)tags.Add(zh==null?"无中文字幕":zh.Auto?"中字（自动）":"中文字幕");
                bool lower=o.Format!="MP3"&&o.Height>0&&Plan.Height>0&&Plan.Height<o.Height;
                note=(lower?"已降至 "+Plan.Quality:"待下载")+(tags.Count>0?"   ·   "+string.Join("  /  ",tags):"");
                color=lower?"#B06717":"#315EE8";
                icon="\uE896";tip="只下载此项";
            }
        }
        if(Phase==Phase.Paused){note="已暂停，继续时会尝试断点续传";color="#99621D";}
        if(Phase==Phase.Failed){note="失败  ·  "+Error;color="#C14248";icon="\uE72C";tip="重试此项";}
        if(Phase==Phase.Done||Phase==Phase.Partial){
            bool partial=Phase==Phase.Partial;
            note=(partial?"视频已保存":"已完成")+(string.IsNullOrEmpty(Result.Notice)?"":"   ·   "+Result.Notice);
            color=partial?"#B06717":"#098764";
            icon=partial?"\uE72C":"\uE8B7";tip=partial?"重试缺少的字幕":"在文件夹中显示";
            Set("Meta",o.Format+"   ·   "+Result.Detail.Split('\n')[0]);
        }
        if(Phase!=Phase.Fetching||Percent<=0)Set("State",note,color);
        if(Result!=null)Find<TextBlock>("State").ToolTip=note+"\n"+Result.Detail+"\n"+Result.Path;
        Find<Grid>("Track").Visibility=(Phase==Phase.Fetching||Phase==Phase.Paused)&&Percent>0?Visibility.Visible:Visibility.Collapsed;
        var act=Find<Button>("Act");
        act.Content=icon;act.ToolTip=tip;act.Visibility=icon.Length>0?Visibility.Visible:Visibility.Collapsed;
        Find<Button>("Remove").IsEnabled=!active;
    }
}
internal partial class Shell {
    Window w;
    internal readonly List<Entry> queue=new List<Entry>();
    internal Options options=new Options();
    Entry active;
    CancellationTokenSource operation;
    bool pumping,downloading,pausing,paused,closing,updating;
    DateTime lastUpdate;
    static readonly Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
    internal static Brush Color(string hex){
        Brush b;if(!colors.TryGetValue(hex,out b)){b=(Brush)new BrushConverter().ConvertFromString(hex); b.Freeze();colors.Add(hex,b);} return b;
    }
    internal static object Load(string resource){
        using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))return XamlReader.Load(data);
    }
    internal T UI<T>(string name) where T:FrameworkElement{return (T)w.FindName(name);}
    Button B(string name){return UI<Button>(name);}
    TextBox Input {get{return UI<TextBox>("Input");}}
    ComboBox Quality {get{return UI<ComboBox>("Quality");}}
    StackPanel Items {get{return UI<StackPanel>("Items");}}
    public Shell(){
        w=(Window)Load("Main.xaml");
        w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-18);
        w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-16);
        using(var ico=Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
          if(ico!=null)w.Icon=BitmapFrame.Create(ico,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        var health=UI<TextBlock>("Health");string missing=Tools.Check;
        if(missing.Length>0){health.Text="缺少 "+missing;UI<System.Windows.Shapes.Ellipse>("HealthDot").Fill=Color("#E79528");}
        health.ToolTip=Description();
        Input.GotKeyboardFocus+=(s,e)=>{UI<Border>("InputFrame").BorderBrush=Color("#7396FE");UI<Border>("InputFrame").Background=Brushes.White;};
        Input.LostKeyboardFocus+=(s,e)=>{UI<Border>("InputFrame").BorderBrush=Color("#D7E0ED");UI<Border>("InputFrame").Background=Color("#F8FAFD");};
        Input.TextChanged+=(s,e)=>UpdateInput();
        Input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){e.Handled=true;Add(true);}};
        B("Paste").Click+=(s,e)=>{
            try{
                string value=Clipboard.ContainsText()?Clipboard.GetText():"";
                if(string.IsNullOrWhiteSpace(value)){Status("剪贴板里没有文字，请先复制视频链接。",true);return;}
                Input.AppendText((Input.Text.Length>0?"\r\n":"")+value.Trim());Input.CaretIndex=Input.Text.Length;
                Input.ScrollToEnd();Input.Focus();
            }catch(Exception){Status("暂时无法读取剪贴板，请手动按 Ctrl + V 粘贴。",true);}
        };
        B("ClearInput").Click+=(s,e)=>{Input.Clear();Input.Focus();};
        B("Parse").Click+=(s,e)=>Add(true);
        B("Start").Click+=(s,e)=>StartOrPause();
        B("Help").Click+=(s,e)=>Help();
        B("OpenDir").Click+=(s,e)=>Reveal(null);
        B("ChangeFolder").Click+=(s,e)=>FolderDialog();
        B("Reset").Click+=(s,e)=>Reset();
        B("ClearDone").Click+=(s,e)=>{
            foreach(var entry in queue.Where(t=>t.Phase==Phase.Done).ToArray())Remove(entry);
            Status("已清除完成记录，下载文件保留在本地。");
        };
        B("RetryAll").Click+=(s,e)=>{
            foreach(var row in queue.Where(t=>t.Phase==Phase.Failed||t.Phase==Phase.Partial))Retry(row);
            paused=false;Pump();
        };
        foreach(string id in new[]{"Mp4","Mp3","Webm"})UI<RadioButton>(id).Checked+=(s,e)=>Changed();
        foreach(string id in new[]{"Chinese","English","AutoSub","Lower","Dual"}){
            UI<CheckBox>(id).Checked+=(s,e)=>Changed();
            UI<CheckBox>(id).Unchecked+=(s,e)=>Changed();
        }
        Quality.SelectionChanged+=(s,e)=>Changed();
        w.Closing+=(s,e)=>{
            if(pumping && !closing && MessageBox.Show(w,"还有任务正在进行。退出后，重新添加相同链接可尝试续传。","退出拾影",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){
                e.Cancel=true;return;
            }
            closing=true;if(operation!=null)operation.Cancel();
            foreach(var row in queue)row.Cover.Cancel();
        };
        UI<Grid>("Empty").SizeChanged+=(s,e)=>{
            double h=e.NewSize.Height;
            var art=UI<Viewbox>("Art");art.Height=Math.Min(128,Math.Max(0,h-68));art.Visibility=h<98?Visibility.Collapsed:Visibility.Visible;
        };
        UpdateInput();Changed();
        if(missing.Length>0)Status("运行组件不完整，请点右上角“使用说明”。",true);
        else Status("支持多条链接，可以先解析，也可以直接开始下载。");
    }
    string Description(){return "yt-dlp     "+(Tools.Yt??"未找到")+"\nFFmpeg  "+(Tools.FF??"未找到")+"\nFFprobe  "+(Tools.Probe??"未找到")+"\nDeno       "+(Tools.Deno??"未找到");}
    void Help(){
        var dlg=new Window{Title="拾影  ·  使用说明",Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=544,Height=Math.Min(592,SystemParameters.WorkArea.Height-25),MinWidth=436,MinHeight=350,Background=Brushes.White,FontFamily=w.FontFamily,Foreground=Color("#243859"),ShowInTaskbar=false};
        var panel=new StackPanel{Margin=new Thickness(26,22,26,22)};
        Action<string,string> section=(heading,body)=>{
            panel.Children.Add(new TextBlock{Text=heading,FontWeight=FontWeights.DemiBold,FontSize=15,Margin=new Thickness(0,3,0,6)});
            panel.Children.Add(new TextBlock{Text=body,FontSize=13,TextWrapping=TextWrapping.Wrap,LineHeight=22,Foreground=Color("#50627F"),Margin=new Thickness(0,0,0,13)});
        };
        section("添加视频","支持 YouTube、哔哩哔哩和抖音的公开单条视频。可直接粘贴分享文字，按 Ctrl + Enter 解析。播放列表不会整批下载。");
        section("画质和格式","画质按短边匹配。关闭自动降档时，只保留匹配档位的任务。预计大小基于平台信息，转码后会变化。WebM 可能需要较长时间转码。");
        section("英语学习字幕","优先选择人工字幕，可以尝试平台提供的自动字幕或翻译。英文和中文分别为 .en.srt、.zh.srt，与媒体同目录。可选的 .en-zh.srt 按原时间轴合成，保留原字幕。无字幕时仍会保存视频。");
        section("暂停和续传","暂停会保留未完成的文件。退出后队列不会保存，重新添加同一个链接并使用相同的格式和目录，可尝试续传。清除队列记录不会删除文件。");
        section("平台限制","只下载你有权保存的内容。本工具不会读取浏览器登录信息。需要登录、验证、付费或有访问限制的视频和字幕可能不可用。");
        section("检查组件","在普通 PowerShell 中可执行以下命令。安装或更新后请重启拾影。");
        panel.Children.Add(new TextBox{IsReadOnly=true,Text="winget install --source winget --id yt-dlp.yt-dlp\nwinget upgrade --source winget --id yt-dlp.yt-dlp",BorderThickness=new Thickness(0),Padding=new Thickness(10),Background=Color("#F1F5FB"),FontFamily=new FontFamily("Consolas"),FontSize=13,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(new TextBlock{Text=Description(),FontSize=11,Foreground=Color("#6980A3"),Margin=new Thickness(0,14,0,0),TextWrapping=TextWrapping.Wrap});
        dlg.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        dlg.ShowDialog();
    }
    void Status(string text,bool error=false){
        var label=UI<TextBlock>("Status");label.Text=text;label.ToolTip=text;
        label.Foreground=Color(error?"#B34534":"#637590");UI<TextBlock>("StateIcon").Text=error?"\uE7BA":"\uE946";UI<TextBlock>("StateIcon").Foreground=label.Foreground;
    }
    void Reset(){
        updating=true;options=new Options();Quality.SelectedIndex=2;UI<RadioButton>("Mp4").IsChecked=true;
        foreach(var id in new[]{"English","Chinese","AutoSub","Lower"})UI<CheckBox>(id).IsChecked=true;
        UI<CheckBox>("Dual").IsChecked=false;updating=false;Changed();Status("已恢复 1080p MP4、中英文字幕和桌面英语资料目录。");
    }
    void Changed(){
        if(updating)return;
        options.Format=UI<RadioButton>("Mp3").IsChecked==true?"MP3":UI<RadioButton>("Webm").IsChecked==true?"WebM":"MP4";
        options.Height=int.Parse((string)((ComboBoxItem)Quality.SelectedItem).Tag);
        options.English=UI<CheckBox>("English").IsChecked==true;
        options.Chinese=UI<CheckBox>("Chinese").IsChecked==true;
        options.Auto=UI<CheckBox>("AutoSub").IsChecked==true;
        UI<CheckBox>("Dual").IsEnabled=options.English&&options.Chinese;
        options.Dual=options.English&&options.Chinese&&UI<CheckBox>("Dual").IsChecked==true;
        options.Lower=UI<CheckBox>("Lower").IsChecked==true;
        bool music=options.Format=="MP3";
        Quality.Visibility=UI<CheckBox>("Lower").Visibility=music?Visibility.Collapsed:Visibility.Visible;
        UI<Border>("AudioInfo").Visibility=UI<TextBlock>("AudioHint").Visibility=music?Visibility.Visible:Visibility.Collapsed;
        UI<TextBlock>("QualityLabel").Text=music?"音频码率":"视频画质";
        UI<TextBlock>("QualityInfo").Text=music?"仅音频":"按短边选择";
        UI<CheckBox>("AutoSub").IsEnabled=options.Chinese||options.English;
        UI<CheckBox>("Lower").IsEnabled=options.Height>0;
        UI<TextBlock>("Folder").Text=options.Folder;UI<TextBlock>("Folder").ToolTip=options.Folder;
        foreach(var row in queue.Where(x=>x.Phase==Phase.Ready||x.Phase==Phase.Paused))row.Update(options);
        UpdateControls();
    }
    void FolderDialog(){
        using(var d=new Forms.FolderBrowserDialog()){d.Description="选择下载文件夹";d.SelectedPath=Directory.Exists(options.Folder)?options.Folder:Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if(d.ShowDialog()!=Forms.DialogResult.OK)return;
            try{Engine.ValidateFolder(d.SelectedPath);options.Folder=d.SelectedPath;Changed();Status("保存目录已更改，已下载的文件不会移动。");}catch(Exception ex){Status(ex.Message,true);}
        }
    }
    void Reveal(string filepath){
        try{
            string args;
            if(filepath!=null&&File.Exists(filepath))args="/select,"+Tools.Arg(filepath);
            else{
                var folder=filepath==null?options.Folder:Path.GetDirectoryName(filepath);
                Engine.ValidateFolder(folder);args=Tools.Arg(folder);
            }
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),args){UseShellExecute=true});
        }catch(Exception ex){Status("无法打开保存位置。"+ex.Message,true);}
    }
    void UpdateInput(){
        bool any=!string.IsNullOrWhiteSpace(Input.Text);
        UI<TextBlock>("Hint").Visibility=any?Visibility.Hidden:Visibility.Visible;
        B("ClearInput").Visibility=any?Visibility.Visible:Visibility.Collapsed;
        int n=Txt.Extract(Input.Text).Count;
        UI<TextBlock>("LinkCount").Text=any?n+" 条链接":"";
    }
    internal void UpdateControls(){
        UI<TextBlock>("Count").Text=queue.Count.ToString();
        UI<Grid>("Empty").Visibility=queue.Count==0?Visibility.Visible:Visibility.Collapsed;
        B("ClearDone").IsEnabled=queue.Any(t=>t.Phase==Phase.Done);
        B("RetryAll").Visibility=queue.Any(t=>t.Phase==Phase.Failed||t.Phase==Phase.Partial)?Visibility.Visible:Visibility.Collapsed;
        B("RetryAll").IsEnabled=!pausing&&!paused;
        bool running=downloading||active!=null&&active.Phase==Phase.Fetching;
        UI<ScrollViewer>("OptionsPanel").IsEnabled=B("Reset").IsEnabled=!running&&!pausing&&!paused;
        int n=queue.Count(t=>(t.Phase==Phase.Ready&&t.Plan!=null&&t.Plan.Problem==null)||t.Phase==Phase.Paused||t.Phase==Phase.Pending||t.Phase==Phase.Probing);
        UI<TextBlock>("StartText").Text=pausing?"正在暂停…":running?"暂停下载":paused?"继续下载":n>0?"开始下载  ("+n+")":"开始下载";
        UI<TextBlock>("StartIcon").Text=running?"\uE769":paused?"\uE768":"\uE896";
        B("Start").ToolTip=running?"暂停当前任务并保留进度":"下载队列中的任务。未解析的链接会先自动解析。";
        B("Start").IsEnabled=!pausing;B("Parse").IsEnabled=!pausing;
    }
    internal Entry Create(string url){
        var row=new Entry(url);queue.Add(row);Items.Children.Add(row.View);
        row.Find<Button>("Remove").Click+=(s,e)=>Remove(row);
        row.Find<Button>("Act").Click+=(s,e)=>{
            if(row.Phase==Phase.Done){Reveal(row.Result.Path);return;}
            if(paused||pausing){Status("请先继续当前下载，再操作其他任务。");return;}
            if(row.Phase==Phase.Ready){row.RetryRun=true;Pump();return;}
            Retry(row);Pump();
        };
        row.Update(options);return row;
    }
    void Remove(Entry row){
        if(active==row)return;
        row.Cover.Cancel();row.Raw=null;queue.Remove(row);Items.Children.Remove(row.View);
        if(queue.Count==0)paused=false;UpdateControls();
    }
    void Retry(Entry row){
        row.RetryRun=row.FailedInFetch||row.Phase==Phase.Partial;
        if(row.Phase!=Phase.Partial)row.Used=null;
        row.Phase=Phase.Pending;row.Clip=null;row.Result=null;row.Raw=null;row.Error=null;row.Percent=0;row.Update(options);
    }
    bool Add(bool scan){
        if(Tools.Yt==null){Status("没有检测到 yt-dlp，请查看使用说明。",true);return false;}
        var links=Txt.Extract(Input.Text);
        if(links.Count==0){Status("请粘贴 YouTube、哔哩哔哩或抖音的完整视频链接。",true);Input.Focus();return false;}
        int n=0;
        foreach(var link in links){if(queue.Any(t=>t.Url==link))continue;Create(link);n++;}
        Input.Clear();UpdateControls();
        Status(n>0?"已添加 "+n+" 条链接，重复链接会自动跳过。":"这些链接已在队列中。");
        if(scan&&!paused)Pump();return true;
    }
    void StartOrPause(){
        if(pausing)return;
        if(downloading||active!=null&&active.Phase==Phase.Fetching){
            pausing=true;paused=true;downloading=false;UpdateControls();
            if(operation!=null)operation.Cancel();
            return;
        }
        if(Tools.Yt==null||Tools.Probe==null||Tools.FF==null){Status("缺少 "+Tools.Check+"，请查看使用说明。",true);return;}
        if(!paused&&!string.IsNullOrWhiteSpace(Input.Text)&&!Add(false))return;
        if(queue.Count==0){Status("请在上方粘贴一个或多个视频链接。",true);Input.Focus();return;}
        try{Engine.ValidateFolder(options.Folder);}catch(Exception ex){Status("无法写入保存位置。"+ex.Message,true);return;}
        if(paused)foreach(var row in queue.Where(t=>t.Phase==Phase.Paused)){row.Phase=Phase.Ready;row.Update(options);}
        paused=false;downloading=true;UpdateControls();Pump();
    }
    async void LoadCover(Entry row,string url){
        if(string.IsNullOrEmpty(url))return;
        try{
            var img=await Task.Run(()=>Engine.Thumbnail(url,row.Cover.Token));
            if(img!=null&&queue.Contains(row)&&row.Clip!=null&&row.Clip.Thumb==url){
                row.Find<Border>("Poster").Background=new ImageBrush(img){Stretch=Stretch.UniformToFill};
                row.Find<System.Windows.Shapes.Path>("Triangle").Visibility=Visibility.Hidden;
            }
        }catch(OperationCanceledException){}
    }
    void Advance(Entry row, double pct, string detail){
        if(active!=row||row.Phase!=Phase.Fetching||closing||pausing)return;
        row.Progress(pct,detail);row.Find<Grid>("Track").Visibility=Visibility.Visible;
        if((DateTime.Now-lastUpdate).TotalMilliseconds>320){
            lastUpdate=DateTime.Now;Status("正在下载  "+(queue.IndexOf(row)+1)+" / "+queue.Count+"    "+row.Clip.Title);
        }
    }
    async void Pump(){
        if(pumping||paused||closing)return;
        pumping=true;
        try{
            while(!paused&&!closing){
                var row=queue.FirstOrDefault(t=>t.Phase==Phase.Pending||(t.Phase==Phase.Ready&&(downloading||t.RetryRun)&&t.Plan!=null&&t.Plan.Problem==null));
                if(row==null)break;
                active=row;
                operation=new CancellationTokenSource();var token=operation.Token;
                bool fetch=row.Phase==Phase.Ready;
                try{
                    if(!fetch||(DateTime.UtcNow-row.Probed).TotalMinutes>15||row.Raw==null){
                        row.Phase=Phase.Probing;row.Update(options);UpdateControls();
                        Status("正在解析  "+(queue.IndexOf(row)+1)+" / "+queue.Count+"    "+row.Site);
                        string raw=await Task.Run(()=>Engine.Inspect(row.Url,token));token.ThrowIfCancellationRequested();
                        var clip=await Task.Run(()=>Clip.Parse(raw));token.ThrowIfCancellationRequested();
                        row.Raw=raw;row.Clip=clip;row.Probed=DateTime.UtcNow;row.Phase=Phase.Ready;row.Update(options);
                        LoadCover(row,clip.Thumb);UpdateControls();
                        continue;
                    }
                    row.Phase=Phase.Fetching;row.Used=row.Used??options.Copy();row.Update(options);UpdateControls();
                    row.View.BringIntoView();lastUpdate=DateTime.MinValue;
                    var p=new Progress<Tuple<double,string>>(x=>Advance(row,x.Item1,x.Item2));
                    var r=await Task.Run(()=>Engine.Fetch(row.Raw,row.Clip,row.Used,token,(percent,text)=>((IProgress<Tuple<double,string>>)p).Report(Tuple.Create(percent,text))));
                    row.Result=r;row.Phase=r.Partial?Phase.Partial:Phase.Done;row.Raw=null;row.RetryRun=false;row.FailedInFetch=false;
                }catch(OperationCanceledException){row.Phase=fetch&&row.Clip!=null?Phase.Paused:Phase.Pending;}
                catch(Exception ex){
                    if(token.IsCancellationRequested){row.Phase=fetch?Phase.Paused:Phase.Pending;}
                    else{row.Phase=Phase.Failed;row.FailedInFetch=fetch;row.Error=Txt.Error(ex.Message);row.Raw=null;row.RetryRun=false;}
                }finally{
                    operation.Dispose();operation=null;active=null;
                    row.Update(options);UpdateControls();
                }
            }
        }finally{
            bool requested=downloading;
            pumping=false;downloading=false;pausing=false;
            if(paused && !queue.Any(t=>t.Phase==Phase.Paused||t.Phase==Phase.Ready||t.Phase==Phase.Pending))paused=false;
            UpdateControls();
            int done=queue.Count(t=>t.Phase==Phase.Done||t.Phase==Phase.Partial);
            int bad=queue.Count(t=>t.Phase==Phase.Failed);int partial=queue.Count(t=>t.Phase==Phase.Partial);
            int ready=queue.Count(t=>t.Phase==Phase.Ready&&(t.Plan!=null&&t.Plan.Problem==null));
            int blocked=queue.Count(t=>t.Phase==Phase.Ready&&t.Plan!=null&&t.Plan.Problem!=null);
            if(paused)Status("已暂停，继续下载时会尝试保留已有进度。");
            else if(queue.Count==0)Status("准备就绪。");
            else if(queue.All(t=>t.Phase==Phase.Done)&&requested)Status("全部完成，已保存 "+done+" 项。可打开文件夹查看。");
            else Status("待下载 "+ready+"    ·    已保存 "+done+(partial>0?"（"+partial+" 项字幕不完整）":"")+(blocked>0?"    ·    请调整画质 "+blocked:"")+(bad>0?"    ·    失败 "+bad+"，悬停查看详情":""),bad>0||blocked>0||partial>0);
        }
    }
    [STAThread] public static int Main(string[] args){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        try{
            var app=new Application();var shell=new Shell();
#if PREVIEW
            return shell.Preview(args);
#else
            app.MainWindow=shell.w;return app.Run(shell.w);
#endif
        }catch(Exception e){
#if PREVIEW
            Console.WriteLine(e.ToString());
#else
            MessageBox.Show(e.GetBaseException().Message,"拾影 · 运行错误",MessageBoxButton.OK,MessageBoxImage.Error);
#endif
            return 1;
        }
    }
}
}
