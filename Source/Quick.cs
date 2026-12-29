using System;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Gdi=System.Drawing;

partial class BatteryWindow {
 [StructLayout(LayoutKind.Sequential)] struct IconIdentifier {
   public uint size;
   public IntPtr hwnd;
   public uint id;
   public Guid guid;
 }
 [StructLayout(LayoutKind.Sequential)] struct ScreenRect { public int x,y,r,b; }
 [DllImport("shell32.dll")]static extern int Shell_NotifyIconGetRect(ref IconIdentifier icon,out ScreenRect rect);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 const int QuickWidth=324;
 Window quick;
 Border frame;
 StackPanel rows;
 TextBlock quickTime;
 Button quickRefresh;
 Batch snapshot;
 DateTime lastRead=DateTime.MinValue;
 readonly Stopwatch lastDismiss=new Stopwatch();

 // This program uses the framework NotifyIcon. Ask the shell for this icon's
 // bounds, falling back to the pointer if a framework field is unavailable.
 bool LocateIcon(out Gdi.Rectangle location){
   location=Gdi.Rectangle.Empty;
   try{
     BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
     var fields=typeof(Forms.NotifyIcon).GetFields(flags);
     var id=fields.FirstOrDefault(x=>x.Name.TrimStart('_').Equals("id",StringComparison.OrdinalIgnoreCase));
     var wnd=fields.FirstOrDefault(x=>typeof(Forms.NativeWindow).IsAssignableFrom(x.FieldType));
     if(id==null||wnd==null)return false;
     var notify=new IconIdentifier{size=(uint)Marshal.SizeOf(typeof(IconIdentifier)),hwnd=((Forms.NativeWindow)wnd.GetValue(tray)).Handle,id=Convert.ToUInt32(id.GetValue(tray))};
     ScreenRect r;
     int status=Shell_NotifyIconGetRect(ref notify,out r);
     if(status<0||r.r<=r.x||r.b<=r.y)return false;
     location=Gdi.Rectangle.FromLTRB(r.x,r.y,r.r,r.b);
     return status==0;
   }catch{return false;}
 }
 FrameworkElement TinyRow(Level d){
   bool ok=d.Value>=0;
   string shade=d.Charging?Mint:!ok?Faint:d.Value<=20?"#FF987B":d.Value<=40?"#FFCE80":d.Kind=="headset"?"#8DBBFF":d.Kind=="keyboard"?"#C0A8FF":Mint;
   var grid=new Grid{Height=ok?61:48};
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(43)});
   grid.ColumnDefinitions.Add(new ColumnDefinition());
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(64)});
   var tile=Box("#1C"+shade.Substring(1),10);tile.Height=34;tile.Width=34;
   tile.Child=PowerGlyph(d,shade,true);grid.Children.Add(AlignedLeft(tile));
   var box=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var name=T(d.Name,13,ok?White:Muted,true);name.TextTrimming=TextTrimming.CharacterEllipsis;
   box.Children.Add(name);
   if(ok){
     var time=T(Remaining(d),11,d.Charging?Gold:Muted);time.Margin=new Thickness(0,1,0,0);
     box.Children.Add(time);
     var gauge=Bar(d.Value,shade);gauge.Height=4;gauge.Margin=new Thickness(0,5,0,0);box.Children.Add(gauge);
   }else{
     var message=T(d.Charging?"充电中":d.Note,10.5,Faint);message.Margin=new Thickness(0,1,0,0);
     message.TextTrimming=TextTrimming.CharacterEllipsis;box.Children.Add(message);
   }
   Grid.SetColumn(box,1);grid.Children.Add(box);
   var indicator=Row();
   indicator.Children.Add(ok?T(d.Value.ToString()+"%",17.5,shade,true,true):T("未读到",12,Faint));
   Grid.SetColumn(indicator,2);grid.Children.Add(End(indicator));
   grid.ToolTip=d.Name+" · "+d.Source+" · "+(ok?d.Value.ToString()+"%":d.Note)+(ok?"\n"+EstimateTip(d):"");
   return grid;
 }
 void BuildQuick(){
   if(quick!=null)return;
   quick=new Window{
    Title="外设电量速览", ShowInTaskbar=false,WindowStyle=WindowStyle.None,
    AllowsTransparency=true,Background=Brushes.Transparent,WindowStartupLocation=WindowStartupLocation.Manual,
    Topmost=true,ResizeMode=ResizeMode.NoResize,Width=QuickWidth,SizeToContent=SizeToContent.Height,
    FontFamily=UI,UseLayoutRounding=true,SnapsToDevicePixels=true
   };
   TextOptions.SetTextFormattingMode(quick,TextFormattingMode.Display);
   frame=Box("#111B2B",17);frame.BorderBrush=B("#394659");frame.BorderThickness=new Thickness(1);
   frame.Padding=new Thickness(15,10,15,10);
   var stack=new StackPanel();frame.Child=stack;quick.Content=frame;
   var head=new Grid();var left=Row();left.Children.Add(Glyph("battery",Mint,20,2.1));
   left.Children.Add(Spaced(T("外设电量",14,White,true),8));
   quickTime=T("",11.5,Faint,false,true);
   left.Children.Add(Spaced(quickTime,9));
   head.Children.Add(AlignedLeft(left));
   var actions=Row();
   quickRefresh=Clickable(Glyph("refresh",Muted,16,2),"刷新电量（F5）",()=>Update());
   quickRefresh.Width=28;quickRefresh.Height=28;quickRefresh.Padding=new Thickness(5);
   actions.Children.Add(quickRefresh);
   var label=Row();label.Children.Add(T("详情",12,"#C0D3EB"));label.Children.Add(Spaced(Glyph("arrow","#C0D3EB",12,2),3));
   var details=Clickable(label,"打开完整窗口",()=>{HideQuick();Reveal();},"#223249");
   details.Height=27;details.Padding=new Thickness(8,3,8,3);actions.Children.Add(Spaced(details,4));
   head.Children.Add(End(actions));stack.Children.Add(head);
   var line=Box("#2B394F",0);line.Height=1;line.Margin=new Thickness(0,8,0,4);stack.Children.Add(line);
   rows=new StackPanel();
   stack.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Min(346,Math.Max(115,SystemParameters.WorkArea.Height-130))});
   quick.SizeChanged+=(s,e)=>{if(quick.IsVisible&&!finished)PositionQuick();};
   quick.Deactivated+=(s,e)=>{if(quick.IsVisible&&!finished){lastDismiss.Restart();quick.Hide();}};
   quick.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)HideQuick();else if(e.Key==Key.F5)Update();};
   quick.Closing+=(s,e)=>{if(!finished){e.Cancel=true;HideQuick();}};
 }
 void PaintQuick(){
   if(quick==null)return;
   quickRefresh.IsEnabled=!working;
   quickTime.Text=working?"更新中":lastRead==DateTime.MinValue?"":lastRead.ToString("HH:mm");
   rows.Children.Clear();
   if(snapshot==null||snapshot.Items.Count==0){
     var msg=T(snapshot==null?"正在读取设备…":snapshot.Error?"读取失败，请刷新":"暂未检测到无线外设",13,Muted);
     msg.Margin=new Thickness(0,16,0,14);rows.Children.Add(Center(msg));
   }else foreach(var item in snapshot.Items.OrderBy(i=>i.Value<0?1:0))rows.Children.Add(TinyRow(item));
   if(quick.IsVisible)PositionQuick();
 }
 static Gdi.Point Place(Gdi.Rectangle area,Gdi.Point pt,int w,int h,int gap){
   int x=Math.Max(area.Left+gap,Math.Min(pt.X-w/2,area.Right-w-gap));
   int y=pt.Y<area.Top?area.Top+gap:area.Bottom-h-gap;
   if(pt.X<area.Left||pt.X>=area.Right)y=Math.Min(area.Bottom-h-gap,pt.Y-h/2);
   return new Gdi.Point(x,Math.Max(area.Top+gap,y));
 }
 Gdi.Point anchor;
 void PositionQuick(){
   var hwnd=new WindowInteropHelper(quick).Handle;if(hwnd==IntPtr.Zero)return;
   var area=Forms.Screen.FromPoint(anchor).WorkingArea;
   double scale=Math.Max(1.0,GetDpiForWindow(hwnd)/96.0);
   frame.Measure(new Size(QuickWidth,Double.PositiveInfinity));
   var pt=Place(area,anchor,(int)Math.Ceiling(QuickWidth*scale),(int)Math.Ceiling(frame.DesiredSize.Height*scale),(int)Math.Ceiling(9*scale));
   SetWindowPos(hwnd,IntPtr.Zero,pt.X,pt.Y,0,0,0x0015);
 }
 void HideQuick(){ if(quick!=null&&quick.IsVisible)quick.Hide(); }
 void ToggleQuick(){
   if(finished)return;
   if(quick!=null&&quick.IsVisible){HideQuick();return;}
   if(lastDismiss.IsRunning&&lastDismiss.ElapsedMilliseconds<310){lastDismiss.Reset();return;}
   OpenQuick(true);
 }
 void OpenQuick(bool fromMouse){
   if(finished)return;
   BuildQuick();
   Gdi.Rectangle icon;
   bool found=LocateIcon(out icon);
   if(found || (!fromMouse&&!icon.IsEmpty))anchor=new Gdi.Point(icon.Left+icon.Width/2,icon.Top+icon.Height/2);
   else if(fromMouse)anchor=Forms.Cursor.Position;
   else{var a=Forms.Screen.PrimaryScreen.WorkingArea;anchor=new Gdi.Point(a.Right-100,a.Bottom);}
   PaintQuick();
   if(!quick.IsVisible){
     quick.Opacity=0;
     quick.Show();quick.UpdateLayout();PositionQuick();
     quick.Opacity=1;
   }
   quick.Activate();SetForegroundWindow(new WindowInteropHelper(quick).Handle);
   quick.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(quick.IsVisible)PositionQuick();}));
   if(!working&&(DateTime.Now-lastRead).TotalSeconds>30)Update();
 }
 public void QuickFromShortcut(){OpenQuick(false);}
 void LaunchPanel(bool silent){
   firstSilentRead=silent;
   StartTray();Update();
   if(!silent)QuickFromShortcut();
 }
 void ExitPanel(){
   if(finished)return;ShutdownTray();
   if(quick!=null)quick.Close();
   Application.Current.Shutdown();
 }
 void VerifyQuick(Batch batch,System.Collections.Generic.List<string> notes){
   snapshot=batch;lastRead=DateTime.Now;PrepareEstimates(batch);BuildQuick();PaintQuick();
   frame.Measure(new Size(QuickWidth,Double.PositiveInfinity));
   int height=(int)Math.Ceiling(frame.DesiredSize.Height);
   frame.Arrange(new Rect(0,0,QuickWidth,height));frame.UpdateLayout();
   var png=new RenderTargetBitmap(QuickWidth*2,height*2,192,192,PixelFormats.Pbgra32);png.Render(frame);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(png));
   using(var f=File.Create("quick.png"))encoder.Save(f);
   if(rows.Children.Count!=Math.Max(1,batch.Items.Count))throw new Exception("quick row count");
   Gdi.Rectangle icon;bool exact=LocateIcon(out icon);
   notes.Add("Tray position "+icon+" exact="+exact);
   foreach(int left in new[]{-1920,0,1920}){
     var work=new Gdi.Rectangle(left,0,1920,1040);
     var pt=Place(work,new Gdi.Point(left+1900,1060),QuickWidth,height,9);
     if(!work.Contains(new Gdi.Rectangle(pt.X,pt.Y,QuickWidth,height))||pt.Y+height!=1031)throw new Exception("anchor");
   }
   notes.Add("PASS: compact, multiple monitors, edge clamping");
   if(Environment.GetEnvironmentVariable("BATTERY_PANEL_UI_TEST")=="1"){
     ToggleQuick();quick.UpdateLayout();
     if(!quick.IsVisible||IsVisible||quick.ShowInTaskbar)throw new Exception("compact opening");
     var p=quick.PointToScreen(new Point(0,0));
     notes.Add("Popup origin "+p+" size "+quick.ActualWidth+" x "+quick.ActualHeight);
     ToggleQuick();
     if(quick.IsVisible)throw new Exception("compact closing");
     notes.Add("PASS: open and dismiss compact panel");
   }
 }
}