using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
namespace OpenAHU.Desktop.Features.Links;
public partial class LinksView : UserControl
{
    public LinksView() => InitializeComponent();
    private async void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if(sender is Button{Tag:"openahu://food-guide"} download){var dialog=new Microsoft.Win32.SaveFileDialog{Title="保存安大美食图鉴",FileName="安徽大学美食图鉴.xlsx",Filter="Excel 工作簿|*.xlsx",DefaultExt=".xlsx",AddExtension=true,OverwritePrompt=true};if(dialog.ShowDialog(Window.GetWindow(this))!=true)return;download.IsEnabled=false;try{await FoodGuide.ExportAsync(dialog.FileName);(DataContext as LinksViewModel)?.DownloadResult("美食图鉴已保存到："+dialog.FileName,true);}catch{(DataContext as LinksViewModel)?.DownloadResult("表格保存失败，请关闭同名文件或选择其他位置后重试。",false);}finally{download.IsEnabled=true;}return;}
        if (sender is Button { Tag: string url } && Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http"))
        { try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch { MessageBox.Show("无法打开链接，请检查默认浏览器设置。", "打开链接"); } }
    }
}
