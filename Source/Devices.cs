using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

class Level {
 public string Name, Kind, Source, Key, Note;
 public int Value=-1;
 public bool Charging=false;
 public Level(string key,string label,string kind,string source){
   Key=key;Name=label;Kind=kind;Source=source;Note="尚未收到电量";
 }
 public override string ToString(){return Name+" | "+Source+" | "+Value+" | "+(Charging?"充电":Value<0?Note:"已读取");}
}
static partial class Devices {
 public static bool Debug=false;
 static void Trace(string what,byte[] b){
    if(Debug) Console.WriteLine(what+" "+(b==null?"no reply":BitConverter.ToString(b,0,Math.Min(20,b.Length))));
 }
 sealed class Logitech {
   Hid hid;
   int tag=4;
   byte index;
   public Logitech(Hid h,bool direct){hid=h;index=(byte)(direct?255:1);}
   byte[] Read(int feature,int fn,params byte[] data){
     if(++tag>14)tag=4;
     byte code=(byte)(fn*16+tag);
     var req=new byte[20]; req[0]=0x11;req[1]=index;req[2]=(byte)feature;req[3]=code;
     data.CopyTo(req,4);
     if(!hid.Send(req))return null;
     byte[] ans=hid.Reply(540,r=>r.Length>=8 && r[0]==0x11 && r[1]==index && ((r[2]==feature&&r[3]==code)||(r[2]==0xff&&r[3]==feature&&r[4]==code)));
     Trace(String.Format("HID++ {0:X2}/{1:X2}",feature,code),ans);
     if(ans==null||ans[2]==255)return null;
     return ans.Skip(4).ToArray();
   }
   int Find(ushort feature){var r=Read(0,0,(byte)(feature>>8),(byte)feature);return r==null?-1:r[0];}
   string Label(){
     int i=Find(5);if(i<1)return null;
     var len=Read(i,0);if(len==null||len[0]==0||len[0]>80)return null;
     var bytes=new List<byte>();
     while(bytes.Count<len[0]){var r=Read(i,1,(byte)bytes.Count);if(r==null || r.Length==0)return null;bytes.AddRange(r);}
     return Encoding.UTF8.GetString(bytes.Take(len[0]).ToArray()).Trim(' ','\0');
   }
   public void Sample(Level d){
     int i=Find(0x1004);
     if(i<0){d.Note="请唤醒设备后刷新";return;}
     if(i>0){
       var r=Read(i,1);
       if(r!=null && r.Length>=3 && r[0]>0 && r[0]<=100 && r[2]<=4){ d.Value=r[0]; d.Charging=(r[2]==1 || r[2]==2); }
     }
     if(d.Value<0 && (i=Find(0x1000))>0){
       var r=Read(i,0);
       if(r!=null && r.Length>=3 && r[0]>0 && r[0]<=100 && r[2]<=6){d.Value=r[0];d.Charging=r[2]==1||r[2]==2||r[2]==4;}
     }
     if(d.Value<0 && (i=Find(0x1f20))>0){
       var r=Read(i,0);
       if(r!=null && r.Length>=3 && (r[2]&1)==1)d.Note="仅报告电压";
     }
     if(d.Value<0 && (i=Find(0x1001))>0){var r=Read(i,0); if(r!=null)d.Note="仅报告电压";}
     string name=Label();
     if(!String.IsNullOrWhiteSpace(name))d.Name=name;
   }
 }
 public static Level Logi(Endpoint ep){
   bool direct=ep.Path.IndexOf("vid_046d&pid_c094",StringComparison.OrdinalIgnoreCase)>=0;
   var d=new Level("logi","罗技无线鼠标","mouse",direct?"USB":"LIGHTSPEED");
   using(var h=new Hid(ep))new Logitech(h,direct).Sample(d);
   return d;
 }
}