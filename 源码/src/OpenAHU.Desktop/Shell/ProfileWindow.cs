using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using Microsoft.Win32;
using OpenAHU.Contracts.Dtos;
namespace OpenAHU.Desktop.Shell;
public sealed class ProfilePage : UserControl
{
 public event EventHandler? ReturnRequested;
 public ProfilePage(StudentProfileDto? profile)
 {
  Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/OpenAHU.Desktop.Features;component/Common/FeatureStyles.xaml",UriKind.Relative)});
  Background=new SolidColorBrush(Color.FromRgb(249,252,255));
  FontFamily=new FontFamily("Microsoft YaHei UI");Foreground=new SolidColorBrush(Color.FromRgb(24,58,81));
  var root=new StackPanel{Margin=new Thickness(28,26,28,28)};
  var header=new Grid{Margin=new Thickness(0,0,0,24)};header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var headings=new StackPanel();headings.Children.Add(new TextBlock{Text="个人信息",FontSize=28,FontWeight=FontWeights.SemiBold});headings.Children.Add(new TextBlock{Text="管理个人资料与头像",FontFamily=new FontFamily("DengXian"),FontSize=16,Foreground=Brushes.SlateGray,Margin=new Thickness(0,8,0,0)});header.Children.Add(headings);
  var backContent=new StackPanel{Orientation=Orientation.Horizontal};backContent.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 9,0 L 0,6 L 9,12 M 0,6 L 17,6"),Stroke=new SolidColorBrush(Color.FromRgb(68,111,143)),StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=18,Height=14,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)});backContent.Children.Add(new TextBlock{Text="返回",FontSize=14,FontWeight=FontWeights.Medium});
  var back=new Button{Content=backContent,Padding=new Thickness(20,10,20,10),MinWidth=108,VerticalAlignment=VerticalAlignment.Center,Background=Brushes.White,Foreground=Foreground,BorderBrush=new SolidColorBrush(Color.FromRgb(210,227,240)),BorderThickness=new Thickness(1),Cursor=System.Windows.Input.Cursors.Hand,Template=BackTemplate()};back.Click+=(_,_)=>ReturnRequested?.Invoke(this,EventArgs.Empty);Grid.SetColumn(back,1);header.Children.Add(back);root.Children.Add(header);
  var card=new Border{Background=Brushes.White,BorderBrush=new SolidColorBrush(Color.FromRgb(220,231,241)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(28)};
  var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(240)});grid.ColumnDefinitions.Add(new ColumnDefinition());
  var left=new StackPanel{Margin=new Thickness(0,0,28,0)};left.Children.Add(new TextBlock{Text="个人头像",FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,22)});
  var avatar=new Image{Width=184,Height=184,Stretch=Stretch.UniformToFill,Clip=new EllipseGeometry(new Point(92,92),92,92),HorizontalAlignment=HorizontalAlignment.Center};avatar.SetBinding(Image.SourceProperty,new Binding(nameof(AccountAvatar.Image)){Source=AccountAvatar.Current});left.Children.Add(avatar);
  var choose=new Button{Content="选择头像",Padding=new Thickness(18,11,18,11),Margin=new Thickness(0,24,0,10),Cursor=System.Windows.Input.Cursors.Hand};choose.Click+=(_,_)=>ChooseAvatar();left.Children.Add(choose);
  left.Children.Add(new TextBlock{Text="支持 PNG、JPG、BMP。\n选择后自动保存。",FontSize=12,Foreground=Brushes.SlateGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,18,0,0),LineHeight=20});grid.Children.Add(left);
  var details=new StackPanel{Margin=new Thickness(30,0,0,0)};details.Children.Add(new TextBlock{Text="基本信息",FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,18)});
  void Add(string name,string? value){var row=new Grid{Margin=new Thickness(0,0,0,5)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(102)});row.ColumnDefinitions.Add(new ColumnDefinition());row.Children.Add(new TextBlock{Text=name,FontSize=15,Foreground=Brushes.SlateGray,VerticalAlignment=VerticalAlignment.Center});var text=new TextBlock{Text=string.IsNullOrWhiteSpace(value)?"未提供":value,FontSize=17,FontWeight=FontWeights.Medium,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,15,0,15)};Grid.SetColumn(text,1);row.Children.Add(text);details.Children.Add(row);}
  Add("学号",profile?.StudentNumber);Add("性别",profile?.Gender);Add("姓名",profile?.DisplayName);Add("单位名称",profile?.College);Add("专业",profile?.Major);Add("年级",profile?.GradeYear?.ToString());Add("身份状态",profile?.IdentityStatus);Add("身份类型",profile?.IdentityType);Grid.SetColumn(details,1);grid.Children.Add(details);card.Child=grid;root.Children.Add(card);
  Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 }
 private static ControlTemplate BackTemplate()=>(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
  <Border x:Name="Outline" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="11" Padding="{TemplateBinding Padding}"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
  <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Outline" Property="Background" Value="#EDF7FD"/><Setter TargetName="Outline" Property="BorderBrush" Value="#A0C9E0"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter TargetName="Outline" Property="Background" Value="#DDEEF8"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Outline" Property="BorderBrush" Value="#5A9DC4"/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate>
 """);
 private void ChooseAvatar()
 {
  var owner=Window.GetWindow(this);var dialog=new OpenFileDialog{Title="选择头像",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Filter="图片文件|*.png;*.jpg;*.jpeg;*.bmp",CheckFileExists=true};
  if(dialog.ShowDialog(owner)==true){try{AccountAvatar.Current.Select(dialog.FileName);}catch{MessageBox.Show("图片无法读取或保存，请选择有效的 PNG、JPG 或 BMP 图片。","头像更换失败");}}
 }
}
