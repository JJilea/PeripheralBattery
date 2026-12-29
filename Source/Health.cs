using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class BatteryWindow {
 // Read the older files on demand, keeping only per-device totals and samples.
 DateTime archiveDay;
 bool scanning,archiveError;
 Dictionary<string,Discharge> archives=new Dictionary<string,Discharge>();
 async void ReadArchive(DateTime today){
   if(scanning)return;
   scanning=true;var source=journal;
   var result=new Dictionary<string,Discharge>();
   try{
     await Task.Run(()=>source.Scan(today.AddDays(-179),today.AddDays(-30),r=>Discharge.Feed(result,r)));
     archiveError=false;
   }catch{result.Clear();archiveError=true;}
   scanning=false;
   if(finished||source!=journal)return;
   archives=result;archiveDay=today;
   if(inHistory&&days==0)RenderHistory();
 }
 static TextBlock MessageLine(string text,double size,string color,int top){
   var t=T(text,size,color);t.TextWrapping=TextWrapping.Wrap;
   t.Margin=new Thickness(0,top,0,0);t.LineHeight=size*1.55;return t;
 }
 static string RunTime(double total){
   int minutes=(int)Math.Round(total,MidpointRounding.AwayFromZero);
   return minutes%60==0?minutes/60+" 小时":minutes/60+" 时 "+minutes%60+" 分";
 }
 static string CompareRuns(double current,double previous){
   int delta=(int)Math.Round((current/previous-1)*100,MidpointRounding.AwayFromZero);
   return delta==0?"与上次持平":"比上次"+(delta>0?"长 ":"短 ")+Math.Abs(delta)+"%";
 }
 void RenderHealth(DateTime now,List<Reading> all){
   if(archiveDay!=now.Date){
     history.Children.Add(Center(MessageLine("正在整理续航记录…",13,Muted,26)));
     ReadArchive(now.Date);return;
   }
   Discharge prior;
   var data=archives.TryGetValue(deviceId,out prior)?prior.Copy():new Discharge();
   foreach(var r in all)if(r.Id==deviceId&&r.Time<=now)data.Add(r);
   var runs=data.Runs.AsEnumerable().Reverse().Take(6).ToList();
   var card=Box("#1C2738",15);card.Padding=new Thickness(16,15,16,16);
   var inner=new StackPanel();card.Child=inner;history.Children.Add(card);
   var caption=new Grid();
   caption.Children.Add(AlignedLeft(T("每消耗 20% 电量的续航",13,White,true)));
   caption.Children.Add(End(T(archiveError?"仅近 30 天":"近 180 天",11.5,Muted)));
   inner.Children.Add(caption);
   if(runs.Count==0){
     var status=T("等待首次有效记录",19,Mint,true);status.Margin=new Thickness(0,14,0,6);
     inner.Children.Add(status);
     inner.Children.Add(MessageLine("记录两次后，就能比较相同耗电量下的使用时长。",12,Muted,0));
   }else{
     var hero=new Grid{Margin=new Thickness(0,8,0,11)};
     hero.Children.Add(AlignedLeft(T(RunTime(runs[0].Minutes),22,Mint,true)));
     var comparison=runs.Count>1?CompareRuns(runs[0].Minutes,runs[1].Minutes):"首次记录";
     hero.Children.Add(End(T(comparison,12.5,runs.Count>1&&runs[0].Minutes<runs[1].Minutes?Gold:Muted,true)));
     inner.Children.Add(hero);
     double max=runs.Max(x=>x.Minutes);
     for(int i=0;i<runs.Count;i++){
       var sample=runs[i];var row=new Grid{Height=30};
       var label=T(sample.Start.ToString("MM/dd"),12,Muted,false,true);
       row.ToolTip=sample.Start.ToString("yyyy/MM/dd HH:mm")+" 开始 · "+Math.Round(sample.Minutes)+" 分钟 / 20%";
       row.Children.Add(AlignedLeft(label));
       var bar=Bar(Math.Max(1,(int)Math.Round(sample.Minutes/max*100)),i==0?Mint:Sky);
       bar.Margin=new Thickness(52,0,102,0);bar.VerticalAlignment=VerticalAlignment.Center;bar.Height=8;
       row.Children.Add(bar);row.Children.Add(End(T(RunTime(sample.Minutes),12.5,i==0?Mint:White,true)));
       inner.Children.Add(row);
     }
   }
   var divider=Box("#324056",0);divider.Height=1;divider.Margin=new Thickness(0,13,0,12);inner.Children.Add(divider);
   var progress=new Grid();
   progress.Children.Add(AlignedLeft(T("本轮已记录的消耗",12,Muted)));
   progress.Children.Add(End(T(data.Progress+" / 20 个百分点",12,White,true)));
   inner.Children.Add(progress);
   var trail=Bar(data.Progress*100/Discharge.Target,Sky);trail.Margin=new Thickness(0,9,0,0);
   inner.Children.Add(trail);
   string next=data.Progress>0?"继续使用，还需记录 "+(20-data.Progress)+" 个百分点的消耗。":
      (data.WaitingForDrop?"已开始计时，等待电量下降。":"电量达到 95% 并停止充电后，开始新一轮记录。");
   inner.Children.Add(MessageLine(next,11.5,Muted,8));
   history.Children.Add(MessageLine("从 95% 或更高电量开始，按最初 20 个百分点的消耗折算时长。只计有效连接时间，最多显示最近 6 次。",11.5,Muted,10));
   history.Children.Add(MessageLine("使用强度和休眠会影响续航。趋势仅供参考，无法测出实际电池容量。",11.5,Faint,5));
   if(archiveError)history.Children.Add(MessageLine("较早的记录暂时无法读取。",11.5,Gold,6));
 }
}
