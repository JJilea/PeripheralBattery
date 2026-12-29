using System;
using System.Collections.Generic;
using System.Linq;

// A sample is an observed discharge, normalized to 20 percentage points.
// This is a runtime comparison, not a capacity or hardware health reading.
sealed class RunSample {
 public DateTime Start;
 public double Minutes;
}
sealed class Discharge {
 public const int NearFull=95, Target=20;
 public double Minutes;
 public int Points,Steps;
 public List<RunSample> Runs=new List<RunSample>();
 Reading previous;
 int floor,runSteps;
 double waiting,runMinutes;
 DateTime start;
 bool active;
 public int Progress { get; private set; }
 public bool WaitingForDrop {get{return active;}}
 public bool Ready {get{return Minutes>=60&&Points>=3&&Steps>=2;}}
 public double Estimate(int level){
   return level>0&&level<=100&&Ready?Minutes*level/Points:0;
 }
 public Discharge Copy(){
   var result=(Discharge)MemberwiseClone();
   result.Runs=new List<RunSample>(Runs);return result;
 }
 public static void Feed(Dictionary<string,Discharge> map,Reading point){
   Discharge data;
   if(!map.TryGetValue(point.Id,out data))map[point.Id]=data=new Discharge();
   data.Add(point);
 }
 void Reset(Reading r){
   floor=r.Power;waiting=0;runMinutes=0;Progress=0;runSteps=0;
   active=!r.Charging&&r.Power>=NearFull;start=r.Time;
 }
 public void Add(Reading r){
   var prev=previous;previous=r;
   if(prev==null||prev.Id!=r.Id||prev.Charging||r.Charging||r.Time<prev.Time||
      r.Power-floor>=3||prev.Power-r.Power>10){
     Reset(r);return;
   }
   if(!EnergyStats.Linked(prev,r)||r.Time==prev.Time){
     // No elapsed time or change is credited across a missing observation.
     if(Math.Abs(r.Power-prev.Power)>2)Reset(r);
     else if(r.Power!=prev.Power){waiting=0;floor=Math.Min(floor,r.Power);}
     return;
   }
   waiting+=(r.Time-prev.Time).TotalMinutes;
   int lost=floor-r.Power;
   if(lost<=0)return; // Ignore small upward fluctuations and their rollback.
   floor=r.Power;
   // Only count time through the last confirmed drop, not an unfinished plateau.
   Minutes+=waiting;Points+=lost;Steps++;
   if(active){
     runMinutes+=waiting;Progress+=lost;runSteps++;
     if(Progress>=Target){
       if(runMinutes>=60&&runSteps>=2){
         Runs.Add(new RunSample{Start=start,Minutes=runMinutes*Target/Progress});
       }
       active=false;Progress=0;
     }
   }
   waiting=0;
 }
 public static string Duration(double m){
   if(m<1)return "不到 1 分钟";
   int minutes=(int)Math.Max(1,Math.Round(m));
   if(minutes<60)return minutes+" 分钟";
   if(minutes<180&&minutes%60!=0)return minutes/60+" 时 "+minutes%60+" 分";
   int hours=(int)Math.Round(minutes/60.0,MidpointRounding.AwayFromZero);
   if(hours<48)return hours+" 小时";
   return hours/24+" 天"+(hours%24==0?"":" "+hours%24+" 小时");
 }
}

partial class BatteryWindow {
 readonly Dictionary<string,Discharge> recent=new Dictionary<string,Discharge>();
 void PrepareEstimates(Batch batch){
   recent.Clear();
   if(!batch.Items.Any(d=>d.Value>0&&!d.Charging))return;
   var now=DateTime.Now;
   foreach(var r in journal.Days(now))if(r.Time<=now)Discharge.Feed(recent,r);
 }
 string Remaining(Level d){
   if(d.Charging)return "充电中";
   if(d.Value<0)return d.Note;
   if(d.Value==0)return "电量已耗尽";
   Discharge stats;
   if(!recent.TryGetValue(BatteryJournal.IdFor(d.Key),out stats)||!stats.Ready)return "续航学习中";
   return "预计剩余 "+Discharge.Duration(stats.Estimate(d.Value));
 }
 string EstimateTip(Level d){
   if(d.Value<=0||d.Charging)return Remaining(d);
   Discharge stats;
   if(recent.TryGetValue(BatteryJournal.IdFor(d.Key),out stats)&&stats.Ready)
     return Remaining(d)+"\n根据近 30 天的放电速度估算，实际时长随使用强度变化。";
   return "续航学习中\n需要至少 1 小时的有效记录，且至少两次下降，累计消耗 3 个百分点。";
 }
}
