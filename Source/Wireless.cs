using System;
using System.Linq;
using System.Collections.Generic;
class Batch {
 public List<Level> Items=new List<Level>();
 public bool Adapter,Error;
}
static partial class Devices{
 static byte[] CloudRequest(Hid h,byte code,byte other){
   var request=new byte[62];request[0]=0x66;request[1]=code;
   if(!h.Send(request) && !h.AskOutput(request))return null;
   var r=h.Reply(680,x=>x.Length>=5 && x[0]==0x66 && (x[1]==code||x[1]==other));
   Trace("Cloud III",r);return r;
 }
 public static Level Cloud(Endpoint ep){
   var d=new Level("cloud","HyperX Cloud III Wireless","headset","2.4 GHz");
   using(var h=new Hid(ep)){
     var r=CloudRequest(h,0x89,0x0d);
     if(r==null||(r[2]==0&&r[3]==0)||r[4]>100){d.Note="请开启耳机后刷新";return d;}
     d.Value=r[4];
     var c=CloudRequest(h,0x8a,0x0c);
     d.Charging=c!=null&&(c[2]==1||c[2]==2);
   }
   return d;
 }

 static bool KeyboardAnswer(byte[] r){
   if(r.Length!=20 || r[0]!=0x13 || (r[1]&127)!=0x4a || r[5]<1 || r[5]>100)return false;
   int check=0;for(int i=0;i<19;i++)check+=r[i];
   return (byte)check==r[19] || (r[19]==0&&r[2]==1&&r[3]==0&&r[4]==2);
 }
 public static Level Keyboard(Endpoint ep){
   var d=new Level("key","无线键盘","keyboard","2.4 GHz");
   using(var h=new Hid(ep)){
     for(byte n=0;n<2;n++){
       var req=new byte[20];req[0]=0x13;req[1]=0x4a;req[2]=n;req[19]=(byte)(0x5d+n);
       if(!h.Send(req))break;
       var r=h.Reply(400,KeyboardAnswer);
       Trace("Keyboard",r);
       if(r==null)continue;
       d.Value=r[5];d.Charging=(r[6]>>4)==1;return d;
     }
   }
   d.Note="接收器已插入";
   return d;
 }
 public static List<Level> USB(){
   var items=new List<Level>();
   foreach(var e in Hid.List()){
     bool mouse=e.Vendor==0x046d&&e.Page==0xff00&&e.Usage==2&&e.Input==20&&e.Output==20;
     bool ear=e.Vendor==0x03f0&&e.Page==0xff13&&e.Usage==1&&e.Input==62&&e.Output==62;
     bool keys=e.Vendor==0x3554&&e.Page==0xff02&&e.Usage==2&&e.Input==20&&e.Output==20;
     if(!mouse&&!ear&&!keys)continue;
     try{
       var d=mouse?Logi(e):ear?Cloud(e):Keyboard(e);
       if(mouse&&!d.Name.Contains("罗技"))d.Name="罗技 "+d.Name;
       items.Add(d);
     }catch(Exception ex){
       if(Debug) Console.WriteLine(ex.Message);
       items.Add(new Level(mouse?"logi":ear?"cloud":"key",mouse?"罗技 LIGHTSPEED":ear?"HyperX Cloud III Wireless":"无线键盘",mouse?"mouse":ear?"headset":"keyboard","2.4 GHz"){Note="暂时无法读取"});
     }
   }
   return MergeInterfaces(items);
 }
 internal static List<Level> MergeInterfaces(List<Level> items){
   return items.GroupBy(d=>d.Key).Select(g=>g.OrderByDescending(x=>x.Value>=0).ThenByDescending(x=>x.Source=="USB").First()).OrderBy(d=>d.Kind=="mouse"?0:d.Kind=="keyboard"?1:2).ToList();
 }
}