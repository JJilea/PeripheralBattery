using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.Diagnostics;

partial class BatteryWindow {
 const string Gold="#FFD074",Sky="#91BFFF";
 BatteryJournal journal=new BatteryJournal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeripheralBattery","History"));
 bool inHistory;
 int days=1;
 string deviceId="";
 Button historySwitch;
 readonly StackPanel history=new StackPanel();
 ScrollViewer historyWindow;
 static FrameworkElement PowerGlyph(Level d,string color,bool compact){
   int size=compact?34:48;
   var layer=new Grid{Width=size,Height=size};
   layer.Children.Add(Center(Glyph(d.Kind,color,compact?21:27,1.85)));
   if(d.Charging){
     int k=compact?17:21;
     var badge=Box(Gold,12);badge.Width=k;badge.Height=k;
     badge.HorizontalAlignment=HorizontalAlignment.Right;badge.VerticalAlignment=VerticalAlignment.Bottom;
     badge.Margin=new Thickness(0,0,-4,-3);
     var p=new System.Windows.Shapes.Path{Data=Geometry.Parse("M14.8,0 L4,13.8 H10.3 L8.9,24 L20.4,9.1 H14.1 Z"),Fill=B("#402400"),Stretch=Stretch.Fill,Width=k*.51,Height=k*.74};
     badge.Child=Center(p);badge.ToolTip="充电中";AutomationProperties.SetName(badge,"充电中");
     layer.Children.Add(badge);
   }
   return layer;
 }
 void InitHistory(StackPanel parent){
   historyWindow=new ScrollViewer{Content=history,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
      Visibility=Visibility.Collapsed,MaxHeight=Math.Max(160,Math.Min(510,SystemParameters.WorkArea.Height-255))};
   historyWindow.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), System.Windows.Markup.XamlReader.Parse(@"
    <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
           xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
     <Setter Property='Width' Value='10'/>
     <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
      <Border Background='Transparent' Padding='5,3,0,3'>
       <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
        <Track.DecreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb MinHeight='22'><Thumb.Template><ControlTemplate TargetType='Thumb'>
         <Border Background='#44556B' CornerRadius='3'/>
        </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
       </Track>
      </Border></ControlTemplate></Setter.Value>
     </Setter>
    </Style>"));
   parent.Children.Add(historyWindow);
 }
 void FlipHistory(){
   inHistory=!inHistory;
   historySwitch.Content=T(inHistory?"返回概览":"耗电记录",12.5,inHistory?Mint:"#B7DCF8");
   historySwitch.ToolTip=inHistory?"返回设备概览":"查看耗电记录";
   AutomationProperties.SetName(historySwitch,historySwitch.ToolTip.ToString());
   scroll.Visibility=inHistory?Visibility.Collapsed:Visibility.Visible;
   historyWindow.Visibility=inHistory?Visibility.Visible:Visibility.Collapsed;
   if(inHistory){RenderHistory();historyWindow.ScrollToHome();}
   UpdateLayout();
   if(IsVisible&&Top>=0&&Top+ActualHeight>SystemParameters.WorkArea.Bottom)Top=Math.Max(0,SystemParameters.WorkArea.Bottom-ActualHeight-10);
 }
 static void Stat(StackPanel line,string label,string value,string shade){
   var s=new StackPanel{Width=113};
   s.Children.Add(T(label,11.5,Muted));var t=T(value,19,shade,true,true);t.Margin=new Thickness(0,3,0,0);s.Children.Add(t);line.Children.Add(s);
 }
 void RenderHistory(){
   var now=DateTime.Now;
   var all=journal.Days(now);
   history.Children.Clear();
   if(journal.Error){
     var fail=T("记录文件暂时无法读写，请检查文件夹权限。",12,"#FFAC8C");
     fail.Margin=new Thickness(0,0,0,8);history.Children.Add(fail);
   }
   if(all.Count==0){
     var placeholder=Box("#1C2738",15);placeholder.Padding=new Thickness(18,33,18,33);
     var p=new StackPanel();p.Children.Add(Center(T("等待首条电量记录",15,White,true)));
     var msg=T("读到有效电量后自动记录",12,Muted);msg.Margin=new Thickness(0,8,0,0);
     p.Children.Add(Center(msg));placeholder.Child=p;history.Children.Add(placeholder);return;
   }
   var ids=all.Select(x=>x.Id).Distinct().ToList();
   if(!ids.Contains(deviceId))deviceId=ids[0];
   int index=ids.IndexOf(deviceId);
   var latest=all.Last(r=>r.Id==deviceId);
   var records=days==0?new List<Reading>():all.Where(r=>r.Id==deviceId&&r.Time>=now.Date.AddDays(1-days)).ToList();
   var stats=EnergyStats.Sum(records);
   var row=new Grid{Margin=new Thickness(0,0,0,12)};
   var name=T(latest.Name,15,White,true);name.Margin=new Thickness(1,0,110,0);name.ToolTip=latest.Name;
   name.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(name);
   var arrows=Row();
   var prev=Clickable(T("‹",22,White,true,true),"上一台设备",()=>{deviceId=ids[(index+ids.Count-1)%ids.Count];RenderHistory();historyWindow.ScrollToHome();},"#25354A");
   var next=Clickable(T("›",22,White,true,true),"下一台设备",()=>{deviceId=ids[(index+1)%ids.Count];RenderHistory();historyWindow.ScrollToHome();},"#25354A");
   foreach(var button in new[]{prev,next}){button.Width=29;button.Height=29;button.Padding=new Thickness(0,-3,0,0);button.IsEnabled=ids.Count>1;}
   arrows.Children.Add(prev);arrows.Children.Add(Spaced(T((index+1)+" / "+ids.Count,12,Muted,false,true),8));arrows.Children.Add(Spaced(next,8));
   row.Children.Add(End(arrows));history.Children.Add(row);
   var ranges=new Grid{Margin=new Thickness(0,0,0,12)};
   foreach(var range in new[]{1,7,30,0}){
     ranges.ColumnDefinitions.Add(new ColumnDefinition());
     int n=range;var pill=Clickable(T(n==0?"健康趋势":n==1?"今天":"近 "+n+" 天",12.5,n==days?Mint:Muted,true),n==0?"查看近 180 天的续航变化":"查看所选时间范围",()=>{days=n;RenderHistory();historyWindow.ScrollToHome();},n==days?"#20423F":"#1C2738");
     pill.Height=30;pill.Margin=new Thickness(n==1?0:3,0,n==0?0:3,0);
     Grid.SetColumn(pill,ranges.ColumnDefinitions.Count-1);ranges.Children.Add(pill);
   }
   history.Children.Add(ranges);
   if(days==0){RenderHealth(now,all);return;}
   var card=Box("#1C2738",15);card.Padding=new Thickness(15,13,15,13);
   var inner=new StackPanel();card.Child=inner;history.Children.Add(card);
   var summary=Row();bool enough=stats.Minutes>0;
   Stat(summary,"累计消耗",enough?stats.Used+"%":"—",Sky);
   Stat(summary,"充电增加",enough?"+"+stats.Gain+"%":"—",Gold);
   int minutes=(int)stats.Minutes;
   Stat(summary,"监测时长",minutes<60?minutes+" 分":(minutes/60)+" 时 "+(minutes%60)+" 分",White);
   inner.Children.Add(summary);
   var cap=new Grid{Margin=new Thickness(0,13,0,3)};
   cap.Children.Add(AlignedLeft(T("电量走势",12.5,White,true)));
   var legend=Row();legend.Children.Add(T("●  电量",11,Sky));legend.Children.Add(Spaced(T("●  充电",11,Gold),13));
   cap.Children.Add(End(legend));inner.Children.Add(cap);
   if(records.Count>0){
     inner.Children.Add(new Trend(records){Height=116});
     var dates=new Grid();string fmt=days==1?"HH:mm":"MM/dd HH:mm";
     dates.Children.Add(AlignedLeft(T(records[0].Time.ToString(fmt),11,Faint,false,true)));
     if(records.Count>1)dates.Children.Add(End(T(records.Last().Time.ToString(fmt),11,Faint,false,true)));
     else dates.Children.Add(End(T("已记录起始电量",11,Muted)));
     inner.Children.Add(dates);
   }else{var t=T("这段时间还没有读数",13,Muted);t.Margin=new Thickness(0,42,0,42);inner.Children.Add(Center(t));}
   var explanation=T("按连续读数的百分点变化统计，断开期间不计。",11.5,Faint);explanation.Margin=new Thickness(1,9,0,10);history.Children.Add(explanation);
   var head=new Grid();head.Children.Add(AlignedLeft(T("最近变化",13,White,true)));
   var open=Clickable(T("记录文件夹  ↗",11.5,Sky),"打开本机的每日记录文件",()=>{try{Process.Start(new ProcessStartInfo(journal.Folder){UseShellExecute=true});}catch{stamp.Text="暂时无法打开";}});
   head.Children.Add(End(open));history.Children.Add(head);
   if(records.Count==0)return;
   var changes=stats.Changes;
   for(int j=changes.Count-1;j>=Math.Max(0,changes.Count-16);j--){
     var point=changes[j];
     var before=j==0?null:changes[j-1];
     var change=new Grid{Height=30};
     change.Children.Add(AlignedLeft(T(point.Time.ToString("MM/dd  HH:mm"),12,Muted,false,true)));
     var text=!point.Link||before==null?(point.Charging?"充电中":"开始记录"):
         before.Charging!=point.Charging?(point.Charging?"开始充电":"结束充电"):
         point.Power>before.Power?(point.Charging?"充电增加":"电量回升"):"电量下降";
     var what=T(text,12,point.Charging?Gold:Muted);what.Margin=new Thickness(115,0,0,0);change.Children.Add(AlignedLeft(what));
     string value=(point.Link&&before!=null&&before.Power!=point.Power?before.Power+"%  →  ":"")+point.Power+"%";
     change.Children.Add(End(T(value,13,point.Charging?Gold:White,true,true)));history.Children.Add(change);
   }
 }
 sealed class Trend:FrameworkElement {
   readonly List<Reading> rows;
   public Trend(List<Reading> data){rows=data;}
   protected override void OnRender(DrawingContext g){
     double left=32,right=ActualWidth-7,top=10,bottom=ActualHeight-12;
     if(right<=left||rows.Count==0)return;
     int lo=Math.Max(0,rows.Min(p=>p.Power)-4),hi=Math.Min(100,rows.Max(p=>p.Power)+4);
     if(hi-lo<10){int mid=(hi+lo)/2;lo=Math.Max(0,Math.Min(90,mid-5));hi=lo+10;}
     if((hi-lo)%2!=0){if(hi<100)hi++;else lo--;}
     for(int i=0;i<=2;i++){
       double y=top+i*(bottom-top)/2;
       var label=new FormattedText((hi-(hi-lo)*i/2)+"%",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10.5,B(Faint),VisualTreeHelper.GetDpi(this).PixelsPerDip);
       g.DrawText(label,new Point(0,y-label.Height/2));g.DrawLine(new Pen(B("#304057"),1),new Point(left,y),new Point(right,y));
     }
     var normal=new Pen(B(Sky),2.2);var boost=new Pen(B(Gold),2.2);
     var start=rows[0].Time;double total=Math.Max(1,(rows.Last().Time-start).TotalSeconds);
     var a=new Point();Reading prev=null;
     for(int i=0;i<rows.Count;i++){
       var r=rows[i];var z=new Point(left+(right-left)*Math.Min(1,Math.Max(0,(r.Time-start).TotalSeconds/total)),top+(bottom-top)*(hi-r.Power)/(hi-lo));
       bool linked=EnergyStats.Linked(prev,r);
       if(linked&&i+1<rows.Count&&rows[i+1].Power==r.Power&&prev.Power==r.Power&&r.Charging==prev.Charging&&rows[i+1].Charging==r.Charging&&EnergyStats.Linked(r,rows[i+1])){prev=r;continue;}
       if(linked)g.DrawLine(prev.Charging||r.Charging?boost:normal,a,z);
       if(!linked||i==rows.Count-1||r.Charging!=prev.Charging)g.DrawEllipse(r.Charging?boost.Brush:normal.Brush,null,z,3.1,3.1);
       a=z;prev=r;
     }
   }
 }

 static void Capture(FrameworkElement element,int width,string path){
   int h=0;
   for(int i=0;i<3;i++){
     element.Measure(new Size(width,Double.PositiveInfinity));
     h=(int)Math.Ceiling(element.DesiredSize.Height);
     element.Arrange(new Rect(0,0,width,h));element.UpdateLayout();
     if(h==(int)Math.Ceiling(element.DesiredSize.Height))break;
   }
   var png=new RenderTargetBitmap(width*2,h*2,192,192,PixelFormats.Pbgra32);png.Render(element);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(png));
   using(var f=File.Create(path))encoder.Save(f);
 }
 void VerifyHistory(List<string> notes){
   string dir=Path.Combine(Path.GetTempPath(),"PanelTest-"+Guid.NewGuid().ToString("N"));
   var model=new BatteryJournal(dir);
   var current=DateTime.Today.AddHours(8);
   var d=new Level("t1","罗技 PRO X Wireless","mouse","USB");
   var e=new Level("t2","HyperX Cloud III Wireless","headset","2.4 GHz"){Value=65};
   var keyboard=new Level("key","无线键盘","keyboard","2.4 GHz"){Note="接收器已插入"};
   var simulated=new Batch();simulated.Items.AddRange(new[]{d,e,keyboard});
   int[] levels={72,71,70,70,69,68,-1,59,58,58,61,64,67,70,70,69,69,69};
   for(int i=0;i<levels.Length;i++){
     d.Value=levels[i];d.Charging=i>=9&&i<=13;
     model.Record(simulated.Items,current.AddMinutes(i*5));
   }
   var loaded=new BatteryJournal(dir);
   var all=loaded.Days(current);
   var counted=all.Where(r=>r.Id==BatteryJournal.IdFor("t1")).ToList();
   var stats=EnergyStats.Sum(counted);
   if(counted.Count!=17 || stats.Used!=6 || stats.Gain!=12 || stats.Minutes!=75||all.Count!=35)throw new Exception("history computation "+counted.Count+" "+stats.Used+" "+stats.Gain+" "+stats.Minutes);
   if(EnergyStats.Sum(all.Where(r=>r.Id==BatteryJournal.IdFor("t2")).ToList()).Used!=0)throw new Exception("mixed devices");
   d.Value=41;loaded.Record(simulated.Items,current.AddHours(6));
   if(EnergyStats.Sum(loaded.Days(current).Where(r=>r.Id==BatteryJournal.IdFor("t1")).ToList()).Used!=6)throw new Exception("restarted");
   d.Charging=true; d.Value=74;
   if(Devices.MergeInterfaces(new List<Level>{new Level("t1","test","mouse","LIGHTSPEED"){Value=70},d}).Single()!=d)throw new Exception("cable switching");
   journal=model; snapshot=simulated;ShowBatch(simulated);FlipHistory();Capture(main,456,"history-test.png");
   PaintQuick();Capture(frame,QuickWidth,"charging-test.png");
   if(rows.Children.Count!=3||history.Children.Count<5||historyWindow.Visibility!=Visibility.Visible)throw new Exception("history navigation");
   if(!File.Exists(Path.Combine(dir,current.ToString("yyyy-MM-dd")+".tsv")))throw new Exception("persistence");
   notes.Add("PASS: saved/read 35 samples, 6 pp used, 12 pp charged, missing readings skipped, USB merge, one device per series, charging and compact views");
   try{File.Delete(Path.Combine(dir,current.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+".tsv"));Directory.Delete(dir,false);}catch{}
 }
}