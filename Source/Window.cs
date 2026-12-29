using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Gdi=System.Drawing;
using System.Reflection;

[assembly: AssemblyTitle("外设电量")]
[assembly: AssemblyProduct("外设电量")]
[assembly: AssemblyVersion("1.3.0.0")]

partial class BatteryWindow:Window {
 static readonly FontFamily UI=new FontFamily("Microsoft YaHei UI");
 static readonly FontFamily Digits=new FontFamily("Segoe UI");
 const string White="#F4F7FC",Muted="#A3B0C5",Faint="#8998AF",Mint="#64E8BD";
 static SolidColorBrush B(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}
 static TextBlock T(string text,double size,string color,bool bold=false,bool num=false){
   var t=new TextBlock{Text=text,FontFamily=num?Digits:UI,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
   return t;
 }
 static Border Box(string color,double round){
   return new Border{Background=B(color),CornerRadius=new CornerRadius(round)};
 }
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 static FrameworkElement Glyph(string key,string color,double size,double thickness=1.8){
   string path;
   switch(key){
     case "mouse":path="M5,9 A7,7 0 0 1 19,9 L19,15 A7,7 0 0 1 5,15 Z M12,6 L12,10";break;
     case "keyboard":path="M3,5 H21 Q23,5 23,7 V17 Q23,19 21,19 H3 Q1,19 1,17 V7 Q1,5 3,5 Z M5,9 h0.2 M8.5,9 h0.2 M12,9 h0.2 M15.5,9 h0.2 M19,9 h0.2 M5,12 h0.2 M8.5,12 h0.2 M12,12 h0.2 M15.5,12 h0.2 M19,12 h0.2 M8.5,15.2 H15.5";break;
     case "headset":path="M3,13 V11 A9,9 0 0 1 21,11 V13 M3,13 Q3,12 4,12 H7 Q8,12 8,13 V19 Q8,20 7,20 H6 Q3,20 3,17 Z M21,13 Q21,12 20,12 H17 Q16,12 16,13 V19 Q16,20 17,20 H18 Q21,20 21,17 Z";break;
     case "refresh":path="M20,10 A8,8 0 0 0 6.5,6 L4,9 M4,4 V9 H9 M4,14 A8,8 0 0 0 17.5,18 L20,15 M20,20 V15 H15";break;
     case "close":path="M5,5 L19,19 M19,5 L5,19";break;
     case "min":path="M5,12 H19";break;
     case "pin":path="M14,3 L21,10 M15.4,4.4 L9,9 L5,9 L4,10 L14,20 L15,19 L15,15 L19.6,8.6 M9,15 L3,21";break;
     case "arrow":path="M6,18 L18,6 M7,6 H18 V17";break;
     case "clock":path="M12,2 A10,10 0 1 0 12.01,2 M12,6 V12 L16,14";break;
     case "battery":path="M3,5 H18 Q20,5 20,7 V17 Q20,19 18,19 H3 Q1,19 1,17 V7 Q1,5 3,5 Z M23,10 V14 M5,9 V15 M9,9 V15 M13,9 V15";break;
     case "bolt":path="M13,2 L4,14 H11 L10,22 L20,9 H13 Z";break;
     default:path="M6,6 L18,18 L12,23 V1 L18,6 L6,18";break;
   }
   var p=new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=B(color),StrokeThickness=thickness,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
   var c=new Canvas{Width=24,Height=24};c.Children.Add(p);return new Viewbox{Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center};
 }
 static readonly ControlTemplate BtnTemplate=(ControlTemplate)XamlReader.Parse(
   @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
       <Border x:Name='shell' CornerRadius='9' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
         <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
       </Border>
       <ControlTemplate.Triggers>
         <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='shell' Property='Background' Value='#354156'/></Trigger>
         <Trigger Property='IsPressed' Value='True'><Setter TargetName='shell' Property='Opacity' Value='0.62'/></Trigger>
         <Trigger Property='IsEnabled' Value='False'><Setter TargetName='shell' Property='Opacity' Value='0.6'/></Trigger>
       </ControlTemplate.Triggers>
     </ControlTemplate>".Replace("xmlns=","xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns="));
 static Button Clickable(FrameworkElement body,string caption,Action click,string bg="#00000000"){
   var button=new Button{Content=body,Background=B(bg),Cursor=Cursors.Hand,ToolTip=caption,Template=BtnTemplate,Padding=new Thickness(8,6,8,6),Height=32};
   AutomationProperties.SetName(button,caption);button.Click+=(s,e)=>click();return button;
 }
 static FrameworkElement End(FrameworkElement item){item.HorizontalAlignment=HorizontalAlignment.Right;return item;}
 static FrameworkElement AlignedLeft(FrameworkElement item){item.HorizontalAlignment=HorizontalAlignment.Left;return item;}
 static FrameworkElement Spaced(FrameworkElement el,double left){el.Margin=new Thickness(left,0,0,0);return el;}
 static FrameworkElement Center(FrameworkElement item){item.HorizontalAlignment=HorizontalAlignment.Center;item.VerticalAlignment=VerticalAlignment.Center;return item;}
 static Border Bar(int value,string col){
   var border=Box("#334054",6);border.Height=6;
   var grid=new Grid();
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Math.Max(value,0),GridUnitType.Star)});
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-Math.Max(value,0),GridUnitType.Star)});
   var fill=Box(col,6);if(value>0)grid.Children.Add(fill);
   border.Child=grid;return border;
 }
 Border Card(Level d){
   bool known=d.Value>=0;
   string shade=d.Charging?Mint:!known?Faint:d.Value<=20?"#FF987B":d.Value<=40?"#FFCE80":d.Kind=="headset"?"#8DBBFF":d.Kind=="keyboard"?"#C0A8FF":Mint;
   var b=Box("#1C2738",17);b.Margin=new Thickness(0,0,0,10);b.Padding=new Thickness(16,15,17,15);
   var grid=new Grid();b.Child=grid;
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(61)});
   grid.ColumnDefinitions.Add(new ColumnDefinition());
   var tile=Box("#1A"+shade.Substring(1),14);tile.Width=48;tile.Height=48;tile.Child=PowerGlyph(d,shade,false);
   grid.Children.Add(AlignedLeft(tile));
   var body=new StackPanel();Grid.SetColumn(body,1);grid.Children.Add(body);
   var line=new Grid();
   line.ColumnDefinitions.Add(new ColumnDefinition());line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   var nameCol=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var nm=T(d.Name,15.5,White,true);nm.TextTrimming=TextTrimming.CharacterEllipsis;nm.ToolTip=d.Name;
   nameCol.Children.Add(nm);
   var detail=Row();detail.Margin=new Thickness(0,4,0,0);
   bool low=known&&!d.Charging&&d.Value<=20;
   bool full=d.Value==100&&!d.Charging;
   detail.Children.Add(T(low?"电量低":full?"已充满":d.Source,12,low?"#FFAC8C":Muted,false,!low&&!full));
   string state=Remaining(d);
   detail.Children.Add(T("   ·   ",12,Faint));detail.Children.Add(T(state,12,d.Charging?Mint:known&&d.Value<=20?"#FFAC8C":Muted));
   detail.ToolTip=d.Source+" · "+EstimateTip(d);
   nameCol.Children.Add(detail);line.Children.Add(nameCol);
   var score=Row();score.Margin=new Thickness(8,0,0,0);
   if(known){

     score.Children.Add(T(d.Value.ToString(),30,White,true,true));
     var unit=T("%",15,shade,true,true);unit.Margin=new Thickness(2,7,0,0);score.Children.Add(unit);
   }else{
     score.Children.Add(T("未读到",13,Muted));
     b.ToolTip=d.Key=="key"?"接收器在线，键盘暂未回报电量。唤醒键盘或切换到 2.4G 后再刷新。":"此设备当前没有提供可用电量。";
   }
   Grid.SetColumn(score,1);line.Children.Add(score);body.Children.Add(line);
   var bar=Bar(d.Value,shade);bar.Margin=new Thickness(0,12,0,1);body.Children.Add(bar);
   return b;
 }
 readonly StackPanel items=new StackPanel();
 readonly TextBlock stamp=T("正在读取设备…",12.5,Muted);
 readonly TextBlock count=T("",12.5,Mint,true);
 readonly TextBlock intervalText=T("",12,Muted);
 readonly Border main=Box("#111B2B",22);
 Button pin,refresh;
 ScrollViewer scroll;
 public BatteryWindow(){
   Title="外设电量";Width=456;SizeToContent=SizeToContent.Height;
   WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
   WindowStartupLocation=WindowStartupLocation.CenterScreen;
   Width=Math.Min(Width,SystemParameters.WorkArea.Width-8);
   FontFamily=UI;UseLayoutRounding=true;SnapsToDevicePixels=true;
   TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
   var ic=Gdi.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
   using(ic){Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ic.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
   var stack=new StackPanel();
   main.Child=stack;Content=main;main.Padding=new Thickness(21,20,21,16);
   main.BorderBrush=B("#354256");main.BorderThickness=new Thickness(1);
   var header=new Grid{Margin=new Thickness(0,0,0,19),Background=Brushes.Transparent};
   var brand=Row();brand.Children.Add(Glyph("battery",Mint,28,2));brand.Children.Add(Spaced(T("外设电量",20,White,true),11));header.Children.Add(AlignedLeft(brand));
   var controls=Row();
   pin=Clickable(Glyph("pin",Muted,17),"窗口置顶",TogglePin);controls.Children.Add(pin);
   controls.Children.Add(Spaced(Clickable(Glyph("min",Muted,18),"最小化到系统托盘",()=>Hide()),3));
   controls.Children.Add(Spaced(Clickable(Glyph("close",Muted,17),"关闭窗口，保留托盘图标",()=>Hide()),3));
   header.Children.Add(End(controls));header.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)try{DragMove();}catch{}};
   stack.Children.Add(header);
   var sub=new Grid{Margin=new Thickness(1,0,0,14)};
   var labels=Row();labels.Children.Add(count);labels.Children.Add(Spaced(stamp,12));sub.Children.Add(AlignedLeft(labels));
   var rr=Row();rr.Children.Add(Glyph("refresh",Mint,15,2));rr.Children.Add(Spaced(T("刷新",12.5,White),6));
   refresh=Clickable(rr,"重新读取电量（F5）",()=>Update(), "#233247");
   refresh.Padding=new Thickness(12,5,12,5);var tools=Row();
   historySwitch=Clickable(T("耗电记录",12.5,"#B7DCF8"),"查看耗电记录",FlipHistory,"#233247");
   tools.Children.Add(historySwitch);tools.Children.Add(Spaced(refresh,8));sub.Children.Add(End(tools));stack.Children.Add(sub);
   scroll=new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(150,Math.Min(535,SystemParameters.WorkArea.Height-240)),MinHeight=110};
   stack.Children.Add(scroll);
   InitHistory(stack);
   var sep=Box("#2A3546",0);sep.Height=1;sep.Margin=new Thickness(0,7,0,9);stack.Children.Add(sep);
   var foot=new Grid();
   var cycle=Row();cycle.Children.Add(Glyph("clock",Faint,14));cycle.Children.Add(Spaced(intervalText,7));
   foot.Children.Add(AlignedLeft(Clickable(cycle,"切换自动刷新间隔",NextInterval)));
   var quiet=Row();quiet.Children.Add(T("游戏免打扰",12,Muted));quiet.Children.Add(Spaced(quietValue,7));
   foot.Children.Add(Center(Clickable(quiet,"全屏时暂停低电量提醒，退出全屏后在下次刷新时检查",ToggleQuiet)));
   var link=T("低电量提醒",12,Muted);var alerts=Row();alerts.Children.Add(link);alerts.Children.Add(Spaced(alertValue,7));
   foot.Children.Add(End(Clickable(alerts,"剩余 20% 时提醒一次",ToggleAlert)));
   stack.Children.Add(foot);
   KeyDown+=(s,e)=>{if(e.Key==Key.F5)Update();if(e.Key==Key.Escape)Hide();};
   Closing+=(s,e)=>{if(!finished){e.Cancel=true;Hide();}};
   var start=T("正在查找无线外设…",14,Muted);start.Margin=new Thickness(0,34,0,0);items.Children.Add(Center(start));
 }
 void ShowBatch(Batch batch){
   PrepareEstimates(batch);items.Children.Clear();var devices=batch.Items;
   foreach(var d in devices.OrderBy(x=>x.Value<0?1:0))items.Children.Add(Card(d));
   if(devices.Count==0){
     var empty=Box("#1C2738",15);empty.Padding=new Thickness(16,18,16,18);
     var box=new StackPanel();box.Children.Add(Center(Glyph("battery",Mint,29)));
     var no=T("暂未检测到无线外设",15,White,true);no.Margin=new Thickness(0,9,0,5);box.Children.Add(Center(no));
     box.Children.Add(Center(T("连接设备后点击刷新",12.5,Muted)));empty.Child=box;items.Children.Add(empty);
   }
   count.Text="已读取 "+devices.Count(d=>d.Value>=0)+" / "+devices.Count;
   stamp.Text=DateTime.Now.ToString("HH:mm:ss")+" 更新";
   refresh.IsEnabled=true;
   if(inHistory)RenderHistory();
 }
}