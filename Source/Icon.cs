using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class IconCreator {
 static GraphicsPath Rounded(float x,float y,float w,float h,float r){
   var p=new GraphicsPath();
   p.AddArc(x,y,r,r,180,90);p.AddArc(x+w-r,y,r,r,270,90);p.AddArc(x+w-r,y+h-r,r,r,0,90);p.AddArc(x,y+h-r,r,r,90,90);p.CloseFigure();return p;
 }
 public static void Main(){
   int[] sizes={16,24,32,48,64,128,256};
   var images=new byte[sizes.Length][];
   for(int i=0;i<sizes.Length;i++){
     int side=sizes[i];
     using(var bmp=new Bitmap(side,side))
     using(var g=Graphics.FromImage(bmp))
     using(var bg=new LinearGradientBrush(new Rectangle(0,0,128,128),Color.FromArgb(37,59,75),Color.FromArgb(12,23,37),65f))
     using(var fg=new SolidBrush(Color.FromArgb(97,239,194)))
     using(var pen=new Pen(Color.FromArgb(232,248,249),7f))
     using(var ms=new MemoryStream()){
       g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(side/128f,side/128f);
       using(var p=Rounded(0,0,128,128,55))g.FillPath(bg,p);
       using(var p=Rounded(21,38,80,52,17))g.DrawPath(pen,p);
       using(var p=Rounded(109,54,7,20,6))g.FillPath(fg,p);
       for(int k=0;k<3;k++)using(var p=Rounded(32+17*k,48,12,32,5))g.FillPath(fg,p);
       bmp.Save(ms,ImageFormat.Png);images[i]=ms.ToArray();
     }
   }
   using(var w=new BinaryWriter(File.Create("Panel.ico"))){
     w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
     int offset=6+16*sizes.Length;
     for(int i=0;i<sizes.Length;i++){
       w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(images[i].Length);w.Write(offset);offset+=images[i].Length;
     }
     foreach(var im in images)w.Write(im);
   }
 }
}