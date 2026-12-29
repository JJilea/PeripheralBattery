using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Controls;

partial class BatteryWindow {
 bool quietOn=true;
 readonly TextBlock quietValue=T("开",12,Mint,true);
 [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder buf,int count);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out ScreenRect rect);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [StructLayout(LayoutKind.Sequential)] struct MonitorData {
   public int size;
   public ScreenRect screen,work;
   public uint flags;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorData data);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out ScreenRect rect,int size);
 static bool CoversDisplay(ScreenRect w,ScreenRect m,string kind){
   if(kind=="Progman"||kind=="WorkerW"||kind=="Shell_TrayWnd"||kind=="Shell_SecondaryTrayWnd")return false;
   return m.r>m.x&&m.b>m.y&&w.x<=m.x+1&&w.y<=m.y+1&&w.r>=m.r-1&&w.b>=m.b-1;
 }
 static bool FullScreen(){
   try{
     int state;
     if(SHQueryUserNotificationState(out state)==0&&state==3)return true; // Exclusive Direct3D
     IntPtr hwnd=GetForegroundWindow();
     if(hwnd==IntPtr.Zero||hwnd==GetShellWindow()||IsIconic(hwnd))return false;
     var monitor=new MonitorData{size=Marshal.SizeOf(typeof(MonitorData))};
     if(!GetMonitorInfo(MonitorFromWindow(hwnd,2),ref monitor))return false;
     var name=new StringBuilder(128);GetClassName(hwnd,name,name.Capacity);
     ScreenRect rect;
     // Exclude invisible resizing borders on maximized windows.
     if(DwmGetWindowAttribute(hwnd,9,out rect,Marshal.SizeOf(typeof(ScreenRect)))!=0&&!GetWindowRect(hwnd,out rect))return false;
     return CoversDisplay(rect,monitor.screen,name.ToString());
   }catch{return false;}
 }
 void ToggleQuiet(){quietOn=!quietOn;Preferences();Save();}
 void LoadOptions(string[] prefs){
   int n;
   if(prefs.Length>=2&&int.TryParse(prefs[0],out n)&&n>=0&&n<seconds.Length){
     interval=n;alertsOn=prefs[1]!="0";quietOn=prefs.Length<3||prefs[2]!="0";
   }
 }
 string[] Options(){return new[]{interval.ToString(),alertsOn?"1":"0",quietOn?"1":"0"};}
 // Do not consume a pending warning in fullscreen. Preserve silent launch semantics.
 static List<Level> Warnings(IEnumerable<Level> devices,HashSet<string> seen,bool quiet,bool startup){
   var pending=new List<Level>();
   foreach(var d in devices){
     if(quiet&&!startup&&!d.Charging&&d.Value<=20)continue;
     if(ShouldWarn(d,seen)&&!startup)pending.Add(d);
   }
   return pending;
 }
}
