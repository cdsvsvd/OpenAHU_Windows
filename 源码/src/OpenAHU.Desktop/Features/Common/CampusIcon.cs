using System.Windows;
using System.Windows.Media;
namespace OpenAHU.Desktop.Features.Common;
public sealed class CampusIcon : FrameworkElement
{
 public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(string),typeof(CampusIcon),new FrameworkPropertyMetadata("home",FrameworkPropertyMetadataOptions.AffectsRender));
 public static readonly DependencyProperty StrokeProperty=DependencyProperty.Register(nameof(Stroke),typeof(Brush),typeof(CampusIcon),new FrameworkPropertyMetadata(Brushes.Teal,FrameworkPropertyMetadataOptions.AffectsRender));
 public string Kind{get=>(string)GetValue(KindProperty);set=>SetValue(KindProperty,value);}
 public Brush Stroke{get=>(Brush)GetValue(StrokeProperty);set=>SetValue(StrokeProperty,value);}
 protected override void OnRender(DrawingContext dc){
  var path=Kind switch{
   "home"=>"M2,10 L12,2 22,10 M5,9 L5,22 10,22 10,15 14,15 14,22 19,22 19,9",
   "timetable"=>"M4,5 L20,5 20,22 4,22 Z M4,10 L20,10 M8,2 L8,7 M16,2 L16,7 M8,14 L9,14 M15,14 L16,14 M8,18 L9,18 M15,18 L16,18",
   "grades"=>"M3,22 L3,15 7,15 7,22 Z M10,22 L10,9 14,9 14,22 Z M17,22 L17,3 21,3 21,22 Z",
   "exams"=>"M8,4 L4,4 4,22 20,22 20,4 16,4 M8,2 L16,2 16,6 8,6 Z M8,11 L16,11 M8,15 L16,15 M8,19 L13,19",
   "coffee"=>"M3,7 L17,7 17,15 Q17,21 10,21 Q3,21 3,15 Z M17,8 L20,8 Q24,12 17,15 M2,23 L20,23 M7,1 L7,4 M12,1 L12,4",
   "links"=>"M10,8 L13,5 Q17,1 21,5 Q25,9 21,13 L18,16 M14,16 L11,19 Q7,23 3,19 Q-1,15 3,11 L6,8 M8,16 L16,8",
   "program"=>"M3,3 L3,22 22,22 M7,17 L11,12 15,15 21,6 M16,6 L21,6 21,11",
   "resources" or "folder"=>"M2,6 L2,21 22,21 22,7 12,7 9,3 2,3 Z",
   "file"=>"M5,2 L15,2 21,8 21,22 5,22 Z M15,2 L15,8 21,8 M9,13 L17,13 M9,17 L17,17",
   "chat"=>"M3,3 L21,3 21,17 9,17 3,22 Z M7,8 L17,8 M7,12 L14,12",
   "settings"=>"M9,2 L15,2 16,6 20,6 23,11 20,14 21,18 16,22 12,20 8,22 3,18 4,14 1,11 4,6 8,6 Z M12,8 A4,4 0 1 1 11.99,8",
   "person"=>"M12,2 A4,4 0 1 1 11.99,2 M3,22 Q3,12 12,12 Q21,12 21,22 Z",
   "cap"=>"M1,8 L12,3 23,8 12,13 Z M5,11 L5,18 Q12,23 19,18 L19,11 M23,8 L23,18",
   "layers"=>"M2,7 L12,2 22,7 12,12 Z M2,12 L12,17 22,12 M2,17 L12,22 22,17",
   _=>"M6,12 L18,12 M12,6 L12,18"};
  dc.PushTransform(new ScaleTransform(Math.Max(0,ActualWidth)/24,Math.Max(0,ActualHeight)/24));
  dc.DrawGeometry(null,new Pen(Stroke,1.7){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},Geometry.Parse(path));dc.Pop();
 }
}