using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

// Connected WinRT endpoints only. The PnP layer supplies the Windows-reported
// percentage on a sibling interface for some classic headsets.
static class Radio {
 [StructLayout(LayoutKind.Sequential)] struct Prop {
   public Guid Group; public uint Id;
   public Prop(string group,uint id){Group=new Guid(group);Id=id;}
 }
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_ID_List_Size(out int count,string filter,int flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_ID_List(string filter,[Out] char[] result,int length,int flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Locate_DevNode(out uint node,string instance,int flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_DevNode_Property(uint node,ref Prop key,out int type,[Out] byte[] value,ref int bytes,int flags);
 static readonly Prop Container=new Prop("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C",2);
 static readonly Prop Charge=new Prop("49CD1F76-5626-4B17-A4E8-18B4AA1A2213",11);
 static readonly Prop Percent=new Prop("104EA319-6EE2-4701-BD47-8DDBF425BBE5",2);
 static byte[] Get(uint n,Prop key){
   byte[] data=new byte[16];int count=data.Length,kind;
   if(CM_Get_DevNode_Property(n,ref key,out kind,data,ref count,0)!=0||count<1||count>16)return null;
   Array.Resize(ref data,count);return data;
 }
 internal static int Decode(byte[] p){
   if(p==null||!(p.Length==1||p.Length==2||p.Length==4)||p[0]>100||p.Skip(1).Any(b=>b!=0))return -1;
   return p[0];
 }
 static readonly Regex Locator=new Regex(@"(?i)(?:^|[\\_&])(?:DEV_)?([0-9A-F]{12})(?=$|[\\_&])");
 class Node {public string Addr; public Guid Box; public int Pct; public bool Charging;}
 static List<Node> WindowsBatteries(){
   var nodes=new List<Node>(); int length;
   if(CM_Get_Device_ID_List_Size(out length,null,0x100)!=0||length<2 || length>5000000)return nodes;
   char[] data=new char[length+256];
   if(CM_Get_Device_ID_List(null,data,data.Length,0x100)!=0)return nodes;
   foreach(string id in new string(data).Split('\0')){
     if(!id.StartsWith("BTH",StringComparison.OrdinalIgnoreCase)&&!id.StartsWith("HID\\",StringComparison.OrdinalIgnoreCase))continue;
     uint n; if(CM_Locate_DevNode(out n,id,0)!=0)continue;
     var group=Get(n,Container);var match=Locator.Match(id);
     nodes.Add(new Node{Addr=match.Success?match.Groups[1].Value.ToUpperInvariant():"",Box=group!=null&&group.Length==16?new Guid(group):Guid.Empty,Pct=Decode(Get(n,Percent)),Charging=Decode(Get(n,Charge))==1});
   }
   return nodes;
 }
 static async Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> op){
   try{
     for(int n=0;op.Status==Windows.Foundation.AsyncStatus.Started;n++){
       if(n>=62){op.Cancel();throw new TimeoutException();}
       await Task.Delay(36).ConfigureAwait(false);
     }
     return op.GetResults();
   }finally{try{op.Close();}catch{}}
 }
 static async Task<int> Gatt(string id){
   using(var dev=await Wait(BluetoothLEDevice.FromIdAsync(id))){
     if(dev==null||dev.ConnectionStatus!=BluetoothConnectionStatus.Connected)return -1;
     var service=await Wait(dev.GetGattServicesForUuidAsync(new Guid("0000180f-0000-1000-8000-00805f9b34fb")));
     if(service.Status!=GattCommunicationStatus.Success)return -1;
     var readings=new List<int>();
     foreach(var s in service.Services){
       using(s){
         var chars=await Wait(s.GetCharacteristicsForUuidAsync(new Guid("00002a19-0000-1000-8000-00805f9b34fb")));
         if(chars.Status!=GattCommunicationStatus.Success)continue;
         foreach(var c in chars.Characteristics){
           if((c.CharacteristicProperties&GattCharacteristicProperties.Read)==0)continue;
           var read=await Wait(c.ReadValueAsync(BluetoothCacheMode.Uncached));
           if(read.Status!=GattCommunicationStatus.Success||read.Value==null||read.Value.Length!=1)continue;
           using(var stream=DataReader.FromBuffer(read.Value)){
             int v=stream.ReadByte();if(v<=100)readings.Add(v);
           }
         }
       }
     }
     return readings.Count>0?readings.Min():-1;
   }
 }
 static string Kind(string name){
   var n=name.ToLowerInvariant();
   if(Regex.IsMatch(n,"mouse|鼠标|trackball"))return "mouse";
   if(Regex.IsMatch(n,"keyboard|键盘|keychron|keys"))return "keyboard";
   if(Regex.IsMatch(n,"buds|耳机|headset|airpod|headphone|wh-|wf-|freeclip|earphone"))return "headset";
   return "bluetooth";
 }
 static async Task Collect(Batch batch,bool le,List<Node> nodes,Dictionary<string,Level> map){
   var selector=le?BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected):BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
   var list=await Wait(DeviceInformation.FindAllAsync(selector,new string[]{"System.Devices.Aep.DeviceAddress","System.Devices.ContainerId","System.Devices.Aep.IsConnected","System.Devices.ChargingState"}));
   foreach(var info in list){
     try{
       object property=null; info.Properties.TryGetValue("System.Devices.Aep.DeviceAddress",out property);
       string addr=Regex.Replace(Convert.ToString(property),"[^a-fA-F0-9]","").ToUpperInvariant();
       if(addr.Length!=12){
         var matches=Regex.Matches(info.Id,@"(?i)(?:[0-9a-f]{2}:){5}[0-9a-f]{2}");
         addr=matches.Count>0?matches[matches.Count-1].Value.Replace(":","").ToUpperInvariant():"";
       }
       object boxObj; Guid box;info.Properties.TryGetValue("System.Devices.ContainerId",out boxObj);
       Guid.TryParse(Convert.ToString(boxObj),out box);
       if(box==Guid.Empty && addr.Length==12)box=nodes.Where(p=>p.Addr==addr&&p.Box!=Guid.Empty).Select(p=>p.Box).FirstOrDefault();
       var key=box!=Guid.Empty?"bt:"+box.ToString():"bt:"+(addr.Length==12?addr:info.Id);
       string name=String.IsNullOrWhiteSpace(info.Name)?"蓝牙设备":info.Name.Trim();
       Level previous;
       if(map.TryGetValue(key,out previous)&&previous.Value>=0)continue;
       var d=new Level(key,name,Kind(name),le?"蓝牙 LE":"蓝牙"){Note="已连接 · 未提供电量"};
       var level=nodes.Find(p=>p.Pct>=0 && ((addr.Length==12&&p.Addr==addr)||(box!=Guid.Empty&&p.Box==box)));
       if(level!=null)d.Value=level.Pct;
       if(le&&d.Value<0&&info.Pairing.IsPaired)try{d.Value=await Gatt(info.Id);}catch{}
       object ch; int code;
       d.Charging=nodes.Any(p=>p.Charging&&((addr.Length==12&&p.Addr==addr)||(box!=Guid.Empty&&p.Box==box)))||
         (info.Properties.TryGetValue("System.Devices.ChargingState",out ch)&&int.TryParse(Convert.ToString(ch),out code)&&code==1);
       map[key]=d;
     }catch{batch.Error=true;}
   }
 }
 internal static bool TestEnumeration=false;
 public static async Task<Batch> Check(){
   var batch=new Batch();
   try{
     batch.Adapter=(await Wait(BluetoothAdapter.GetDefaultAsync()))!=null;
   }catch{batch.Error=true;}
   if(!batch.Adapter&&!batch.Error&&!TestEnumeration)return batch;
   var nodes=WindowsBatteries();var map=new Dictionary<string,Level>();
   foreach(var le in new[]{false,true}){
     try{await Collect(batch,le,nodes,map);}catch{batch.Error=true;}
   }
   batch.Items.AddRange(map.Values);return batch;
 }
}