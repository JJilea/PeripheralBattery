using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Gdi=System.Drawing;
using Forms=System.Windows.Forms;
using System.Text;

partial class BatteryWindow{
 readonly TextBlock alertValue=T("开",12,Mint,true);
 readonly DispatcherTimer timer=new DispatcherTimer();
 bool working,finished;
 bool firstSilentRead;
 static bool SignalExisting(bool silent){return !silent;}
 static bool AllowBanner(bool firstSilentRead,int count){return !firstSilentRead && count>0;}
 bool alertsOn=true;
 int interval=0;
 int[] seconds={60,120,300,0};
 string[] labels={"每分钟刷新","每 2 分钟刷新","每 5 分钟刷新","手动刷新"};
 readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
 Gdi.Icon current;
 readonly HashSet<string> warned=new HashSet<string>();
 readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeripheralBattery","preferences.txt");
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 static Gdi.Icon TrayPicture(int val){
   using(var img=new Gdi.Bitmap(64,64))
   using(var draw=Gdi.Graphics.FromImage(img))
   using(var font=new Gdi.Font("Segoe UI",val==100?31:42,Gdi.FontStyle.Bold,Gdi.GraphicsUnit.Pixel))
   using(var fmt=new Gdi.StringFormat{Alignment=Gdi.StringAlignment.Center,LineAlignment=Gdi.StringAlignment.Center}){
     draw.Clear(Gdi.Color.Transparent);draw.SmoothingMode=Gdi.Drawing2D.SmoothingMode.AntiAlias;
     draw.TextRenderingHint=Gdi.Text.TextRenderingHint.AntiAliasGridFit;
     var color=val<0?"#C8D7EC":val<=20?"#FF987B":"#64E8BD";
     using(var bg=new Gdi.SolidBrush(Gdi.ColorTranslator.FromHtml(color)))
       draw.FillEllipse(bg,0,0,64,64);
     draw.DrawString(val<0?"–":val.ToString(),font,Gdi.Brushes.Black,new Gdi.RectangleF(-6,-2,76,65),fmt);
     var handle=img.GetHicon();
     try{using(var icon=Gdi.Icon.FromHandle(handle))return (Gdi.Icon)icon.Clone();}
     finally{DestroyIcon(handle);}
   }
 }
 void UpdateIcon(int v,string tip){
   var next=TrayPicture(v);var old=current;tray.Icon=next;current=next;
   if(old!=null)old.Dispose();
   tray.Text=tip.Length>62?tip.Substring(0,61)+"…":tip;
 }
 void Preferences(){
   timer.Stop();if(seconds[interval]>0){timer.Interval=TimeSpan.FromSeconds(seconds[interval]);timer.Start();}
   intervalText.Text=labels[interval];alertValue.Text=alertsOn?"开":"关";alertValue.Foreground=B(alertsOn?Mint:Faint);
   quietValue.Text=quietOn?"开":"关";quietValue.Foreground=B(quietOn?Mint:Faint);
 }
 void Save(){
   try{Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllLines(config,Options());}catch{}
 }
 void TogglePin(){Topmost=!Topmost;pin.Content=Glyph("pin",Topmost?Mint:Muted,17);pin.ToolTip=Topmost?"取消置顶":"窗口置顶";}
 void ToggleAlert(){alertsOn=!alertsOn;warned.Clear();Preferences();Save();}
 void NextInterval(){interval=(interval+1)%seconds.Length;Preferences();Save();}
 public void Reveal(){
   if(finished)return;
   HideQuick();Show();WindowState=WindowState.Normal;Activate();
   if(Left+Width<0 || Top+Height<0 || Left>SystemParameters.VirtualScreenWidth || Top>SystemParameters.VirtualScreenHeight){Left=100;Top=80;}
 }
 void StartTray(){
   try{
    if(File.Exists(config)){
      LoadOptions(File.ReadAllLines(config));
    }
   }catch{}
   timer.Tick+=(s,e)=>Update();Preferences();
   var menu=new Forms.ContextMenuStrip();
   menu.Items.Add("打开完整窗口",null,(s,e)=>Reveal());
   menu.Items.Add("刷新电量",null,(s,e)=>Update());
   menu.Items.Add(new Forms.ToolStripSeparator());
   menu.Items.Add("退出",null,(s,e)=>ExitPanel());
   tray.ContextMenuStrip=menu;tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)ToggleQuick();};
   tray.BalloonTipClicked+=(s,e)=>Reveal();
   UpdateIcon(-1,"正在读取电量");tray.Visible=true;
 }
 void ShutdownTray(){
   finished=true;timer.Stop();tray.Visible=false;
   if(tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Dispose();
   tray.Dispose();if(current!=null)current.Dispose();
 }
 internal static bool ShouldWarn(Level d,HashSet<string> seen){
   if(d.Charging||d.Value>20){seen.Remove(d.Key);return false;}
   return d.Value>=0 && seen.Add(d.Key);
 }
 static int Lowest(IEnumerable<Level> items){
   return items.Where(x=>x.Value>=0).Select(x=>x.Value).DefaultIfEmpty(-1).Min();
 }
 void Report(Batch batch){
   snapshot=batch;lastRead=DateTime.Now;journal.Record(batch.Items,lastRead);ShowBatch(batch);
   var valid=batch.Items.Where(d=>d.Value>=0).OrderBy(d=>d.Value).ToList();
   string text=String.Join("\n",valid.Select(d=>d.Name+" "+d.Value+"%"+(d.Charging?" 充电中":"")));
   UpdateIcon(Lowest(batch.Items),valid.Count==0?"外设电量 · 暂无读数":text);
   if(alertsOn){
     bool muted=quietOn&&valid.Any(d=>d.Value<=20&&!d.Charging&&!warned.Contains(d.Key))&&FullScreen();
     var low=Warnings(valid,warned,muted,firstSilentRead);
     if(AllowBanner(firstSilentRead,low.Count))tray.ShowBalloonTip(4500,"外设电量偏低",String.Join("\n",low.Select(d=>d.Name+" 剩余 "+d.Value+"%")),Forms.ToolTipIcon.Warning);
   }
   firstSilentRead=false;
   UpdateLayout();
   if(IsVisible&&Top+ActualHeight>SystemParameters.WorkArea.Bottom&&Top>=0)Top=Math.Max(0,SystemParameters.WorkArea.Bottom-ActualHeight-10);
 }
 static async Task<Batch> ReadAll(){
   var wire=Task.Run(()=>Devices.USB());
   var blue=Task.Run(async()=>await Radio.Check().ConfigureAwait(false));
   var batch=new Batch();
   await Task.WhenAny(Task.WhenAll((Task)wire,(Task)blue),Task.Delay(9500)).ConfigureAwait(false);
   if(blue.Status==TaskStatus.RanToCompletion)batch=blue.Result;else batch.Error=true;
   if(wire.Status==TaskStatus.RanToCompletion)batch.Items.AddRange(wire.Result);
   return batch;
 }
 async void Update(){
   if(working||finished)return;
   working=true;refresh.IsEnabled=false;stamp.Text="正在读取…";if(quick!=null){quickRefresh.IsEnabled=false;quickTime.Text="更新中";}
   try{
     Batch b=await ReadAll();
     if(!finished)Report(b);
   }catch{
     if(!finished){snapshot=new Batch{Error=true};journal.ClearContinuity();ShowBatch(snapshot);stamp.Text="读取失败，请刷新";UpdateIcon(-1,"暂时无法读取");}
   }finally{working=false;refresh.IsEnabled=true;if(!finished&&quick!=null&&quick.IsVisible)PaintQuick();}
 }
 void Verify(){
   Radio.TestEnumeration=true;
   Preferences();timer.Stop();
   var b=ReadAll().GetAwaiter().GetResult();
   ShowBatch(b);
   main.Measure(new Size(456,Double.PositiveInfinity));int height=(int)Math.Ceiling(main.DesiredSize.Height);
   main.Arrange(new Rect(0,0,456,height));main.UpdateLayout();
   RenderTargetBitmap png=new RenderTargetBitmap(684,(int)Math.Ceiling(height*1.5),144,144,PixelFormats.Pbgra32);
   png.Render(main);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(png));
   using(var output=File.Create("preview.png"))encoder.Save(output);
   var notes=b.Items.Select(d=>d.ToString()).ToList();
   notes.Add("BT adapter: "+b.Adapter+" / error: "+b.Error);
   notes.Add("tray lowest: "+Lowest(b.Items));
   if(b.Error||b.Items.Count==0)notes.Add("Review adapter status");
   StartTray();timer.Stop();UpdateIcon(Lowest(b.Items),"外设电量验证");
   if(!tray.Visible||current==null||tray.ContextMenuStrip.Items.Count!=4)throw new Exception("tray startup");
   var live=ReadAll().GetAwaiter().GetResult();
   notes.Add("Second sample: "+string.Join(", ",live.Items.Select(x=>x.Name+" "+x.Value)));
   var seen=new HashSet<string>();var test=new Level("test","test","bluetooth","test");
   if(ShouldWarn(test,seen))throw new Exception("unknown reported as zero");
   test.Value=20;if(!ShouldWarn(test,seen)||ShouldWarn(test,seen))throw new Exception("low warning");
   test.Value=70;ShouldWarn(test,seen);test.Value=0;if(!ShouldWarn(test,seen))throw new Exception("rearm");
   test.Charging=true;if(ShouldWarn(test,seen))throw new Exception("charging");
   if(Radio.Decode(new byte[]{0})!=0 || Radio.Decode(new byte[]{101})!=-1 || Radio.Decode(null)!=-1 || Radio.Decode(new byte[]{70,0,0,0})!=70)throw new Exception("BT decode");
   foreach(var num in new[]{-1,0,20,100,Lowest(b.Items)})using(var ico=TrayPicture(num)){if(ico.Width<=0)throw new Exception("icon");}
   ShowBatch(new Batch()); if(items.Children.Count!=1||Lowest(new Level[0])!=-1||count.Text!="已读取 0 / 0")throw new Exception("empty reset");
   notes.Add("PASS: low/unknown/charge/re-arm/empty reset/BT percentage and tray icons");
   if(SignalExisting(true)||!SignalExisting(false)||AllowBanner(true,1)||!AllowBanner(false,1)||AllowBanner(false,0))throw new Exception("silent launch regression");
   notes.Add("PASS: silent first sample, duplicate silent launch and manual opening");
   VerifyQuick(b,notes);
   VerifyHistory(notes);
   VerifyFeatures(notes);
   File.WriteAllLines("test.txt",notes,Encoding.UTF8);
 }
 [STAThread] static int Main(string[] args){
   bool check=args.Length==1&&args[0]=="--verify";
   bool silent=args.Contains("--tray");
   try{
     bool first;
     using(var mutex=new Mutex(true,@"Local\PeripheralBattery-Panel-19AF",out first))
     using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PeripheralBattery-Panel-19AF-show")){
       if(!first&&!check){if(SignalExisting(silent))signal.Set();return 0;}
       var app=new Application();
       var w=new BatteryWindow();
       if(check){w.Verify();w.ShutdownTray();return 0;}
       var reg=ThreadPool.RegisterWaitForSingleObject(signal,(o,t)=>{if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(w.QuickFromShortcut));},null,-1,false);
       app.MainWindow=w;app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
       app.Startup+=(s,e)=>w.LaunchPanel(silent);
       app.Exit+=(s,e)=>{if(!w.finished)w.ShutdownTray();};
       try{return app.Run();}finally{reg.Unregister(null);}
     }
   }catch(Exception ex){if(check)File.WriteAllText("test.txt",ex.ToString());else if(!silent) MessageBox.Show("启动失败，请重新打开。\n"+ex.Message,"外设电量");return 1;}
 }
}