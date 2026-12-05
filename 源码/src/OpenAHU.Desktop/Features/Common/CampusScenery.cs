using System.Windows;
using System.Windows.Media;
namespace OpenAHU.Desktop.Features.Common;
// Code-native campus illustration; fills the available bounds without cropping.
public sealed class CampusScenery : FrameworkElement
{
 public static readonly DependencyProperty VariantProperty=DependencyProperty.Register(nameof(Variant),typeof(string),typeof(CampusScenery),new FrameworkPropertyMetadata("Header",FrameworkPropertyMetadataOptions.AffectsRender));
 public string Variant{get=>(string)GetValue(VariantProperty);set=>SetValue(VariantProperty,value);}
 private static SolidColorBrush B(string color)=>(SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
 protected override void OnRender(DrawingContext dc)
 {
  if(ActualWidth<=0||ActualHeight<=0)return;
  dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight)));
  dc.PushTransform(new ScaleTransform(ActualWidth/900,ActualHeight/180));
  var hero=Variant=="Hero";
  var line=new Pen(B(hero?"#A9CDDE":"#B3DAE6"),1);
  void Box(double x,double y,double w,double h,string color){dc.DrawRectangle(B(color),line,new Rect(x,y,w,h));}
  void Seg(double x1,double y1,double x2,double y2){dc.DrawLine(line,new Point(x1,y1),new Point(x2,y2));}
  void Windows(double x,double y,int columns,int rows,double dx=20,double dy=22){for(int c=0;c<columns;c++)for(int r=0;r<rows;r++)Box(x+c*dx,y+r*dy,10,14,hero?"#BCD9EA":"#CAE4EE");}
  void Tree(double x,double y,double scale){dc.DrawRectangle(B("#BEDBD9"),null,new Rect(x-3*scale,y,6*scale,40*scale));foreach(var part in new[]{(-17.0,-5.0,19.0),(12.0,-12.0,22.0),(-5.0,-30.0,22.0),(22.0,4.0,15.0)})dc.DrawEllipse(B(hero?"#C1DDCD":"#D0E9E5"),null,new Point(x+part.Item1*scale,y+part.Item2*scale),part.Item3*scale,part.Item3*scale);}
  dc.DrawRectangle(new LinearGradientBrush(B(hero?"#F0F7FD":"#E5F4FC").Color,B(hero?"#E4F1F9":"#D8EFF6").Color,90),null,new Rect(0,0,900,180));
  dc.DrawGeometry(B("#D8EDF1"),null,Geometry.Parse("M0,160 Q210,125 410,153 T900,135 L900,180 0,180Z"));
  if(hero){
   Box(480,43,355,126,"#F8FBFC");Box(466,34,384,13,"#DBEAF0");Windows(495,58,16,4,20,25);
   Box(595,18,85,151,"#EFF7FA");Box(586,8,103,15,"#DFEDF3");
   for(int i=0;i<4;i++){Box(606+i*17,31,11,116,"#B6D5E6");}
   Box(420,94,62,75,"#F5FAFC");Windows(430,105,2,2,22,25);
   Tree(435,132,0.65);Tree(560,135,0.75);Tree(865,112,1.15);Tree(760,142,0.62);
  }else{
   Tree(124,130,0.7);Tree(193,137,0.85);
   Box(252,88,232,73,"#F6FBFD");Windows(264,101,10,2,20,24);
   Box(465,68,297,96,"#F8FCFE");Box(450,57,325,13,"#D9EDF4");Windows(481,83,13,3,21,23);
   Box(393,27,67,139,"#EDF8FC");Box(384,18,85,11,"#D7EBF4");Box(403,38,47,109,"#D9EEF6");Windows(410,47,2,4,19,23);
   Box(521,125,183,39,"#D4E9F2");for(int i=0;i<8;i++)Seg(527+i*23,125,527+i*23,164);
   Tree(225,143,0.7);Tree(790,131,0.9);Tree(843,145,0.65);
  }
  dc.DrawRectangle(B("#C8E2E9"),null,new Rect(0,168,900,12));
  dc.DrawGeometry(B("#EDF7FB"),null,Geometry.Parse("M0,180 L370,165 610,165 900,180Z"));
  dc.Pop();dc.Pop();
 }
}