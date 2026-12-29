using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace StudyDrop {
// The two source tracks stay intact. The combined file uses their actual time ranges.
internal static class Bilingual {
    sealed class Cue {
        public long From,Until;
        public bool English;
        public string Text;
    }
    sealed class Change { public Cue Cue; public bool Start; }
    static long Millis(Match m,int i){
        return ((long.Parse(m.Groups[i].Value)*60+int.Parse(m.Groups[i+1].Value))*60+int.Parse(m.Groups[i+2].Value))*1000
            +int.Parse(m.Groups[i+3].Value.PadRight(3,'0'));
    }
    static string Stamp(long t){
        return (t/3600000).ToString("00")+":"+((t/60000)%60).ToString("00")+":"+((t/1000)%60).ToString("00")+","+(t%1000).ToString("000");
    }
    static IEnumerable<Cue> Parse(string file,bool en) {
        string text=File.ReadAllText(file,Encoding.UTF8).Replace("\r","").Trim('\ufeff','\n',' ');
        const string ts=@"(\d{1,4}):(\d\d):(\d\d)[,.](\d{1,3})";
        foreach(var block in Regex.Split(text,@"\n[ \t]*\n+")){
            var m=Regex.Match(block,@"(?m)^\s*"+ts+@"\s*-->\s*"+ts+@"[^\n]*\n");
            if(!m.Success)continue;
            long start=Millis(m,1),end=Millis(m,5);
            var body=Regex.Replace(block.Substring(m.Index+m.Length).Trim(),@"[ \t]*\n[ \t]*"," ");
            if(end>start && !string.IsNullOrWhiteSpace(body))yield return new Cue{From=start,Until=end,Text=body,English=en};
        }
    }
    static void Mark(SortedDictionary<long,List<Change>> ticks,long t,Cue cue,bool on){
        if(!ticks.ContainsKey(t))ticks[t]=new List<Change>();
        ticks[t].Add(new Change{Cue=cue,Start=on});
    }
    public static int Merge(string en,string zh,string output){
        var timeline=new SortedDictionary<long,List<Change>>();
        bool english=false,chinese=false;
        foreach(var cue in Parse(en,true).Concat(Parse(zh,false))){
            Mark(timeline,cue.From,cue,true);Mark(timeline,cue.Until,cue,false);
            if(cue.English)english=true;else chinese=true;
        }
        if(!english||!chinese)throw new InvalidDataException("一条字幕时间轴为空，已保留原字幕。");
        long last=-1;
        var active=new List<Cue>();var lines=new List<Cue>();
        foreach(var tick in timeline){
            if(last>=0 && tick.Key>last && active.Count>0){
                string text=string.Join("\r\n",active.OrderBy(t=>t.English?0:1).Select(t=>t.Text).Distinct());
                var prior=lines.LastOrDefault();
                if(prior!=null&&prior.Text==text&&prior.Until==last)prior.Until=tick.Key;
                else lines.Add(new Cue{From=last,Until=tick.Key,Text=text});
            }
            foreach(var change in tick.Value){
                if(change.Start)active.Add(change.Cue);else active.Remove(change.Cue);
            }
            last=tick.Key;
        }
        if(lines.Count==0)throw new InvalidDataException("没有可合并的字幕时间段。");
        using(var writer=new StreamWriter(output,false,new UTF8Encoding(true))){
            for(int i=0;i<lines.Count;i++){
                var line=lines[i];writer.WriteLine(i+1);writer.WriteLine(Stamp(line.From)+" --> "+Stamp(line.Until));
                writer.WriteLine(line.Text);writer.WriteLine();
            }
        }
        return lines.Count;
    }
}
}
