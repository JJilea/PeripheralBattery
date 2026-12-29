using System;
using System.Text;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.IO;

sealed class Reading {
 public string Id,Name;
 public DateTime Time;
 public int Power;
 public bool Charging,Link;
 public string Save(){
   return String.Join("\t",Time.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),Id,Name,Power.ToString(CultureInfo.InvariantCulture),Charging?"1":"0",Link?"1":"0");
 }
 public static Reading Parse(string line){
   string[] f=line.Split('\t');
   DateTime time;int level;
   if(f.Length!=6 || !DateTime.TryParseExact(f[0],"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out time)
     ||!int.TryParse(f[3],out level)||level<0||level>100||f[1].Length!=16||f[2].Length<1||
     !(f[4]=="1"||f[4]=="0")||!(f[5]=="1"||f[5]=="0"))return null;
   return new Reading{Time=time,Id=f[1],Name=f[2],Power=level,Charging=f[4]=="1",Link=f[5]=="1"};
 }
}
sealed class EnergyStats {
 public int Used,Gain;
 public double Minutes;
 public List<Reading> Changes=new List<Reading>();
 public static bool Linked(Reading a,Reading b){
   return a!=null && a.Id==b.Id && b.Link && b.Time>=a.Time && (b.Time-a.Time).TotalMinutes<=6;
 }
 public static EnergyStats Sum(List<Reading> rows){
   var stats=new EnergyStats();Reading prev=null;
   foreach(var r in rows){
     bool link=Linked(prev,r);
     if(link){
       stats.Minutes+=(r.Time-prev.Time).TotalMinutes;
       int diff=r.Power-prev.Power;
       if(diff<0&&!prev.Charging&&!r.Charging)stats.Used-=diff;
       if(diff>0&&(prev.Charging||r.Charging))stats.Gain+=diff;
     }
     if(!link||prev.Power!=r.Power||prev.Charging!=r.Charging)stats.Changes.Add(r);
     prev=r;
   }
   return stats;
 }
}
sealed class BatteryJournal {
 public readonly string Folder;
 public bool Error;
 private DateTime firstDay;
 private List<Reading> cached=new List<Reading>();
 private Dictionary<string,Reading> connected=new Dictionary<string,Reading>();
 public BatteryJournal(string dir){Folder=dir;}
 public static string IdFor(string key){
    using(var hash=System.Security.Cryptography.SHA256.Create()){
      return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key)),0,8).Replace("-","");
    }
 }
 string FileFor(DateTime day){return Path.Combine(Folder,day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+".tsv");}
 public void ClearContinuity(){connected.Clear();}
 public void Record(IEnumerable<Level> devices,DateTime now){
   var save=new List<Reading>();var next=new Dictionary<string,Reading>();
   foreach(var dev in devices){
     if(dev.Value<0 || dev.Value>100)continue;
     string id=IdFor(dev.Key);if(next.ContainsKey(id))continue;
     Reading prev;
     var point=new Reading{Time=now,Id=id,Power=dev.Value,Charging=dev.Charging,Name=dev.Name.Replace('\r',' ').Replace('\t',' ').Replace('\n',' ').Trim()};
     if(connected.TryGetValue(id,out prev)){
       point.Link=prev.Time<=now&&(now-prev.Time).TotalMinutes<=6;
       if(point.Link && now.Date==prev.Time.Date && (now-prev.Time).TotalSeconds<25 && prev.Power==point.Power && point.Charging==prev.Charging){next[id]=prev;continue;}
     }
     save.Add(point);next[id]=point;
   }
   try{
     if(save.Count>0){
       Directory.CreateDirectory(Folder);
       string file=FileFor(now);
       using(var writer=new StreamWriter(file,true,new UTF8Encoding(true))){
         if(writer.BaseStream.Length==0)writer.WriteLine("本地时间\t设备标识\t设备名称\t电量百分比\t充电中\t与上条连续");
         foreach(var point in save)writer.WriteLine(point.Save());
       }
       if(firstDay==now.Date.AddDays(-29))cached.AddRange(save);
     }
     Error=false;connected=next;
   }catch{Error=true;connected.Clear();firstDay=DateTime.MinValue;}
 }
 public void Scan(DateTime first,DateTime last,Action<Reading> add){
   for(DateTime day=first.Date;day<=last.Date;day=day.AddDays(1)){
     string path=FileFor(day);if(!File.Exists(path))continue;
     foreach(var line in File.ReadLines(path,Encoding.UTF8)){
       var entry=Reading.Parse(line);if(entry!=null&&entry.Time.Date==day)add(entry);
     }
   }
 }
 public List<Reading> Days(DateTime now){
   DateTime start=now.Date.AddDays(-29);
   if(firstDay==start)return cached;
   var data=new List<Reading>();
   try{
     Scan(start,now,data.Add);
     firstDay=start;cached=data;
   }catch{Error=true;return data;}
   return cached;
 }
}