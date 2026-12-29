using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class BatteryWindow {
 static void Check(bool condition,string label){
   if(!condition)throw new Exception("Check failed: "+label);
 }
 static Reading ReadAt(DateTime at,int value,bool link=true,bool charging=false){
   return new Reading{Id=BatteryJournal.IdFor("t1"),Time=at,Power=value,Link=link,Charging=charging,Name="罗技 PRO X Wireless"};
 }
 static void SimulateRun(List<Reading> log,DateTime start,int count,int stepMinutes){
   log.Add(ReadAt(start.AddMinutes(-5),100,false,true));
   for(int n=0;n<=stepMinutes*count;n+=5)log.Add(ReadAt(start.AddMinutes(n),100-n/stepMinutes,n!=0));
 }
 void VerifyFeatures(List<string> notes){
   var saved=Options();
   LoadOptions(new[]{"2","0"});Check(interval==2&&!alertsOn&&quietOn,"legacy preferences");
   LoadOptions(new[]{"1","1","0"});Check(interval==1&&alertsOn&&!quietOn&&Options()[2]=="0","quiet toggle");
   LoadOptions(saved);Preferences();timer.Stop();
   var screen=new ScreenRect{x=-2560,y=-100,r=0,b=1340};
   var maximized=screen;maximized.b-=48;
   Check(CoversDisplay(screen,screen,"Game")&&!CoversDisplay(screen,screen,"WorkerW")&&
     !CoversDisplay(screen,screen,"Progman")&&!CoversDisplay(maximized,screen,"Window"),"fullscreen bounds");
   var warnedTest=new HashSet<string>();
   var level=new Level("t1","test","mouse","test"){Value=17};var devices=new[]{level};
   Check(Warnings(devices,warnedTest,true,false).Count==0&&warnedTest.Count==0,"pending");
   Check(Warnings(devices,warnedTest,false,false).Count==1&&Warnings(devices,warnedTest,false,false).Count==0,"delivered once");
   level.Charging=true;Warnings(devices,warnedTest,true,false);level.Charging=false;
   Check(warnedTest.Count==0,"charging re-arm");
   Warnings(devices,warnedTest,true,false);level.Value=64;
   Check(Warnings(devices,warnedTest,false,false).Count==0,"drop stale warning");
   level.Value=8;Check(Warnings(devices,warnedTest,false,true).Count==0&&Warnings(devices,warnedTest,false,false).Count==0,"silent login");
   notes.Add("PASS: fullscreen, desktop exclusion, delayed one-shot warning, charging, silent launch, preferences. Current fullscreen="+FullScreen());

   var time=DateTime.Today.AddDays(-4);var raw=new List<Reading>();
   SimulateRun(raw,time,4,20);
   var model=new Discharge();
   foreach(var r in raw)model.Add(r);
   Check(model.Ready&&model.Estimate(60)==1200&&model.Runs.Count==0&&model.Estimate(-1)==0,"forecast 60% at 3 pp/h");
   model.Add(ReadAt(time.AddMinutes(85),97));model.Add(ReadAt(time.AddMinutes(90),96));
   Check(model.Points==4&&model.Minutes==80,"rebound ignored");
   model.Add(ReadAt(time.AddMinutes(100),85));model.Add(ReadAt(time.AddMinutes(105),80,false));
   model.Add(ReadAt(time.AddMinutes(110),90,true,true));model.Add(ReadAt(time.AddMinutes(115),98,true,true));
   model.Add(ReadAt(time.AddMinutes(120),98));model.Add(ReadAt(time.AddMinutes(121),55));
   Check(model.Points==4&&model.Minutes==80&&model.Progress==0,"gap, charging, implausible step");
   var flat=new Discharge();for(int i=0;i<100;i++)flat.Add(ReadAt(time.AddMinutes(i),100));
   Check(!flat.Ready&&flat.Estimate(100)==0&&flat.Runs.Count==0,"no estimate from a flat line");
   notes.Add("PASS: runtime, flat battery, jitter, missing intervals, abrupt jumps, charging");

   var old=new List<Reading>();SimulateRun(old,time.AddDays(-40),20,20);
   var previous=new Discharge();foreach(var r in old)previous.Add(r);
   Check(previous.Runs.Count==1&&previous.Runs[0].Minutes==400,"first observed cycle");
   var replay=previous.Copy();var fresh=new List<Reading>();SimulateRun(fresh,time,20,15);
   foreach(var r in fresh)replay.Add(r);
   Check(previous.Runs.Count==1&&replay.Runs.Count==2&&replay.Runs[1].Minutes==300&&CompareRuns(300,400)=="比上次短 25%","comparison");
   var resumed=new Discharge();
   for(int i=0;i<=60;i++)resumed.Add(ReadAt(time.AddMinutes(5*i+(i>30?600:0)),100-i/3,i!=31));
   Check(resumed.Runs.Count==1&&resumed.Runs[0].Minutes==295,"no disconnected time counted");
   var below=new Discharge();for(int i=0;i<=60;i++)below.Add(ReadAt(time.AddMinutes(5*i),74-i/3));
   Check(below.Runs.Count==0,"low starting value");
   var store=new BatteryJournal(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
   var historyRows=store.Days(DateTime.Now);historyRows.AddRange(fresh);
   SimulateRun(historyRows,time.AddDays(1),20,20);SimulateRun(historyRows,time.AddDays(2),20,15);
   SimulateRun(historyRows,time.AddDays(3),7,15);
   archiveDay=DateTime.Today;archives[BatteryJournal.IdFor("t1")]=previous;
   journal=store;days=0;deviceId=BatteryJournal.IdFor("t1");
   var sample=new Batch();level.Name="罗技 PRO X Wireless";level.Source="LIGHTSPEED";level.Value=93;
   sample.Items.Add(level);
   sample.Items.Add(new Level("t2","无线键盘","keyboard","2.4 GHz"){Value=100});
   sample.Items.Add(new Level("t3","HyperX Cloud III Wireless","headset","USB"){Value=72,Charging=true});
   snapshot=sample;ShowBatch(sample);
   Check(Remaining(level).StartsWith("预计剩余")&&Remaining(sample.Items[1])=="续航学习中"&&Remaining(sample.Items[2])=="充电中","per-device display");
   Capture(main,456,"health-test.png");PaintQuick();Capture(frame,QuickWidth,"eta-test.png");
   deviceId=BatteryJournal.IdFor("t1");archives.Clear();historyRows.Clear();historyRows.AddRange(raw);
   RenderHistory();Capture(main,456,"learning-test.png");
   FlipHistory();Capture(main,456,"estimates-test.png");
   notes.Add("PASS: health history, normalization, 180-day boundary model, multiple devices, compact and detail screens");
 }
}
