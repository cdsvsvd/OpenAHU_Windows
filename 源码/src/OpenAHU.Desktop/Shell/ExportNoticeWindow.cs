using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
namespace OpenAHU.Desktop.Shell;
internal sealed class ExportNoticeWindow : Window
{
 internal ExportNoticeWindow(bool success)
 {
  Width=460;Height=300;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;FontFamily=new FontFamily("Microsoft YaHei UI");Title="培养进度";
  Content=XamlReader.Parse("""
  <Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Background="White" BorderBrush="#D8E6EF" BorderThickness="1" CornerRadius="20" Margin="8">
   <Border.Resources><Style TargetType="Button"><Setter Property="Cursor" Value="Hand"/><Setter Property="Background" Value="#159EAD"/><Setter Property="Foreground" Value="White"/><Setter Property="FontSize" Value="16"/><Setter Property="FontWeight" Value="SemiBold"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button"><Border Background="{TemplateBinding Background}" CornerRadius="10" Padding="{TemplateBinding Padding}"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border><ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter Property="Opacity" Value="0.82"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter Property="Opacity" Value="0.68"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter Property="Background" Value="#247FA0"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></Border.Resources>
   <Grid Margin="28,20,28,24"><Grid.RowDefinitions><RowDefinition Height="36"/><RowDefinition Height="*"/><RowDefinition Height="46"/></Grid.RowDefinitions>
    <TextBlock x:Name="NoticeTitle" Text="培养进度" FontSize="14" Foreground="#6E879B" VerticalAlignment="Center"/>
    <Button x:Name="CloseButton" Width="32" Height="32" HorizontalAlignment="Right" Background="#F0F6FA" Foreground="#628096"><Path Data="M0,0 L10,10 M10,0 L0,10" Stroke="#628096" StrokeThickness="1.5"/></Button>
    <Grid Grid.Row="1" Margin="0,12,0,22"><Grid.ColumnDefinitions><ColumnDefinition Width="66"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions><Border x:Name="Badge" Width="52" Height="52" Background="#E4F6F2" CornerRadius="26" VerticalAlignment="Center"><Path x:Name="Symbol" Data="M2,10 L8,16 20,3" Stroke="#159EAD" StrokeThickness="3" Width="22" Height="20" Stretch="Uniform"/></Border><StackPanel Grid.Column="1" VerticalAlignment="Center"><TextBlock x:Name="Heading" Text="PDF 导出成功" FontSize="24" FontWeight="SemiBold" Foreground="#163D55" Margin="0,0,0,10"/><TextBlock x:Name="Message" Text="文件已保存到你选择的位置。" FontSize="14" Foreground="#6B8395" TextWrapping="Wrap" LineHeight="23"/></StackPanel></Grid>
    <Button x:Name="ConfirmButton" Grid.Row="2" Content="完成" Width="132" HorizontalAlignment="Right" IsDefault="True" IsCancel="True"/>
   </Grid>
  </Border>
  """);
  var root=(FrameworkElement)Content;
  ((Button)root.FindName("CloseButton")).Click+=(_,_)=>Close();
  ((Button)root.FindName("ConfirmButton")).Click+=(_,_)=>Close();
  root.MouseLeftButtonDown+=(_,e)=>{if(e.OriginalSource is TextBlock)DragMove();};
  if(!success){((TextBlock)root.FindName("Heading")).Text="暂未完成导出";((TextBlock)root.FindName("Message")).Text="请关闭同名文件，或选择其他保存位置后重试。";((Button)root.FindName("ConfirmButton")).Content="知道了";((System.Windows.Shapes.Path)root.FindName("Symbol")).Data=Geometry.Parse("M11,2 L11,13 M11,17 L11,19");}
 }
 internal static void ShowNotice(Window? owner,string title,string heading,string message){var dialog=new ExportNoticeWindow(false){Title=title};var root=(FrameworkElement)dialog.Content;((TextBlock)root.FindName("NoticeTitle")).Text=title;((TextBlock)root.FindName("Heading")).Text=heading;((TextBlock)root.FindName("Message")).Text=message;((Button)root.FindName("ConfirmButton")).Content="知道了";if(owner is not null&&owner.IsVisible)dialog.Owner=owner;dialog.ShowDialog();}
 internal static void Show(Window? owner,bool success){var dialog=new ExportNoticeWindow(success);if(owner is not null&&owner.IsVisible)dialog.Owner=owner;dialog.ShowDialog();}
}
