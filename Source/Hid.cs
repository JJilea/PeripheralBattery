using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Threading;
using System.Diagnostics;

sealed class Endpoint {
 internal string Path, Product;
 internal int Vendor, Page, Usage, Input, Output, Feature;
 public override string ToString(){return String.Format("{0:x4} {1} page={2:x4} usage={3:x4} in={4} out={5} feat={6}",Vendor,Product,Page,Usage,Input,Output,Feature);}
}
sealed class Hid : IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct Iface { public int Size; public Guid Type; public int Flags; public IntPtr Reserved; }
 [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g,string e,IntPtr window,int flags);
 [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,IntPtr d,ref Guid g,int i,ref Iface info);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,ref Iface info,IntPtr detail,int len,out int bytes,IntPtr dev);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr sa,int open,uint flags,IntPtr temp);
 [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr p);
 [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
 [DllImport("hid.dll",CharSet=CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h,StringBuilder s,int len);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p,[Out] ushort[] caps);
 [DllImport("hid.dll")] static extern bool HidD_SetOutputReport(SafeFileHandle h,byte[] b,int len);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,IntPtr b,int len,IntPtr count,IntPtr o);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(SafeFileHandle h,IntPtr b,int len,IntPtr count,IntPtr o);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h,IntPtr o,out int count,bool wait);
 [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h,IntPtr o);
 static readonly IntPtr bad=new IntPtr(-1);
 public static List<Endpoint> List(){
   Guid g;HidD_GetHidGuid(out g);var result=new List<Endpoint>();
   IntPtr set=SetupDiGetClassDevs(ref g,null,IntPtr.Zero,18); if(set==bad)return result;
   IntPtr mem=Marshal.AllocHGlobal(4096);
   try{
     Iface i=new Iface();i.Size=Marshal.SizeOf(i);
     for(int ix=0;SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref g,ix,ref i);ix++){
       int need; Marshal.WriteInt32(mem,IntPtr.Size==8?8:6);
       if(!SetupDiGetDeviceInterfaceDetail(set,ref i,mem,4096,out need,IntPtr.Zero)) continue;
       string path=Marshal.PtrToStringUni(IntPtr.Add(mem,4));
       string id=path.ToLowerInvariant();
       int vid=id.Contains("vid_03f0&pid_0fcc")?0x03f0:(id.Contains("vid_046d&pid_c547")||id.Contains("vid_046d&pid_c094"))?0x046d:id.Contains("vid_3554&pid_fa09")?0x3554:0;
       if(vid==0) continue;
       using(var h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
         IntPtr p;if(h.IsInvalid || !HidD_GetPreparsedData(h,out p))continue;
         try{
           ushort[] caps=new ushort[64]; if(HidP_GetCaps(p,caps)!=0x110000 || caps[1]<0xff00) continue;
           var sb=new StringBuilder(126);HidD_GetProductString(h,sb,252);
           result.Add(new Endpoint{Path=path,Vendor=vid,Product=sb.ToString(),Page=caps[1],Usage=caps[0],Input=caps[2],Output=caps[3],Feature=caps[4]});
         }finally{HidD_FreePreparsedData(p);}
       }
     }
   }finally{Marshal.FreeHGlobal(mem);SetupDiDestroyDeviceInfoList(set);}
   return result;
 }
 readonly SafeFileHandle handle;
 public readonly Endpoint Info;
 public Hid(Endpoint e){
   Info=e;
   handle=CreateFile(e.Path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
   if(handle.IsInvalid)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
 }
 public void Dispose(){handle.Dispose();}
 int Transfer(byte[] bytes,bool send,int timeout){
   if(bytes.Length==0 || bytes.Length>512)return 0;
   using(var done=new EventWaitHandle(false,EventResetMode.ManualReset)){
     IntPtr o=Marshal.AllocHGlobal(32);IntPtr mem=Marshal.AllocHGlobal(bytes.Length);
     try{
       for(int n=0;n<32;n+=4)Marshal.WriteInt32(o,n,0);
       Marshal.WriteIntPtr(o,24,done.SafeWaitHandle.DangerousGetHandle());
       if(send)Marshal.Copy(bytes,0,mem,bytes.Length);
       bool ok=send?WriteFile(handle,mem,bytes.Length,IntPtr.Zero,o):ReadFile(handle,mem,bytes.Length,IntPtr.Zero,o);
       if(!ok && Marshal.GetLastWin32Error()!=997)return 0;
       if(!ok && !done.WaitOne(timeout))CancelIoEx(handle,o);
       int count;if(!GetOverlappedResult(handle,o,out count,true)||count<1||count>bytes.Length)return 0;
       if(!send)Marshal.Copy(mem,bytes,0,count);return count;
     }finally{Marshal.FreeHGlobal(o);Marshal.FreeHGlobal(mem);}
   }
 }
 public bool Send(byte[] packet){
   if(Info.Output<packet.Length || Info.Output>512)return false;
   Array.Resize(ref packet,Info.Output);
   return Transfer(packet,true,400)==packet.Length;
 }
 public byte[] Reply(int timeout,Predicate<byte[]> matches){
   Stopwatch s=Stopwatch.StartNew();int wait;
   while((wait=timeout-(int)s.ElapsedMilliseconds)>0){
     var b=new byte[Info.Input];int read=Transfer(b,false,wait);
     if(read<1)break;Array.Resize(ref b,read);
     if(matches(b))return b;
   }
   return null;
 }
 public bool AskOutput(byte[] b){return b.Length==Info.Output && HidD_SetOutputReport(handle,b,b.Length);}
}