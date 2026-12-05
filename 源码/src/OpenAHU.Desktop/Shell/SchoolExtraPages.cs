using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using OpenAHU.Desktop.Features;
using OpenAHU.Desktop.Features.Common;
using OpenAHU.Desktop.Features.Services;
namespace OpenAHU.Desktop.Shell;
public static class SchoolExtraPages
{
 public static IEnumerable<FeaturePage> Create(IFeatureApi api,string account){
  var vm=new ExtraViewModel(api,account);var browser=new WebView2();
  var root=new DockPanel{Margin=new Thickness(28)};
  root.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/OpenAHU.Desktop.Features;component/Common/FeatureStyles.xaml",UriKind.Relative)});var header=new DockPanel{Margin=new Thickness(0,0,0,20)};
  var export=new Button{Content="导出 PDF",FontSize=15,FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand,Padding=new Thickness(22,10,22,10),HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(export,Dock.Right);header.Children.Add(export);
  header.Children.Add(new TextBlock{Text="培养进度",FontSize=28,FontWeight=FontWeights.SemiBold});DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);root.Children.Add(browser);
  var ready=false;
  async Task Show(){try{if(!ready){await browser.EnsureCoreWebView2Async();browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;ready=true;}browser.NavigateToString(OpenAHU.Contracts.Local.LocalTestAccount.IsAccount(account)?BuildReport(vm.Text,vm.Tables).Replace("查看学校原始明细","查看培养方案测试明细").Replace("数据来源：学校教务系统","数据来源：本地SQL Server · 虚构测试数据"):BuildReport(vm.Text,vm.Tables));}catch{export.Content="浏览器组件不可用";export.IsEnabled=false;}}
  browser.Loaded+=async(_,_)=>await Show();vm.PropertyChanged+=async(_,e)=>{if(e.PropertyName==nameof(vm.Text)&&browser.IsLoaded)await Show();};
  export.Click+=async(_,_)=>{if(!ready)return;var dialog=new SaveFileDialog{Filter="PDF 文档|*.pdf",FileName="培养进度.pdf"};if(dialog.ShowDialog()!=true)return;export.IsEnabled=false;try{var settings=browser.CoreWebView2.Environment.CreatePrintSettings();settings.ShouldPrintBackgrounds=true;settings.ShouldPrintHeaderAndFooter=false;settings.PageWidth=8.27;settings.PageHeight=11.69;await browser.ExecuteScriptAsync("document.querySelectorAll('details').forEach(x=>x.open=true)");if(!await browser.CoreWebView2.PrintToPdfAsync(dialog.FileName,settings))throw new Exception();ExportNoticeWindow.Show(Window.GetWindow(root),true);}catch{ExportNoticeWindow.Show(Window.GetWindow(root),false);}finally{export.IsEnabled=true;}};
  yield return new FeaturePage("program","培养进度",vm,new UserControl{Content=root,DataContext=vm,FontFamily=new System.Windows.Media.FontFamily("Microsoft YaHei UI")});
 }
 internal static string BuildHtml(string text)=>BuildReport(text,null);
 internal static string BuildReport(string text,string? tablesJson){
  var lines=text.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();var cards=new StringBuilder();string status="";
  for(int i=0;i<lines.Length;i++){
   var line=lines[i];if(line is "通过" or "未通过"){status=line;continue;}
   if(i+1<lines.Length&&lines[i+1].StartsWith("学分")){
    var detail=lines[++i];var statusIndex=i+1;if(statusIndex<lines.Length&&lines[statusIndex].StartsWith("子模块"))statusIndex++;status=statusIndex<lines.Length&&lines[statusIndex] is "通过" or "未通过"?lines[statusIndex]:"进行中";var numbers=Regex.Matches(detail,@"\d+(?:\.\d+)?").Select(m=>double.Parse(m.Value,System.Globalization.CultureInfo.InvariantCulture)).ToArray();var percent=numbers.Length>1&&numbers[0]>0?Math.Clamp(numbers[1]/numbers[0]*100,0,100):0;
    cards.Append($"<section><div class='top'><h2>{WebUtility.HtmlEncode(line)}</h2><span>{WebUtility.HtmlEncode(status)}</span></div><div class='bar'><i style='width:{percent.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)}%'></i></div><p>{WebUtility.HtmlEncode(detail)}</p>");if(i+1<lines.Length&&lines[i+1].StartsWith("子模块"))cards.Append("<small>"+WebUtility.HtmlEncode(lines[++i])+"</small>");cards.Append("</section>");status="";
   }
  }
  return "<!doctype html><html lang='zh-CN'><meta charset='utf-8'><style>*{box-sizing:border-box}::-webkit-scrollbar{width:8px}::-webkit-scrollbar-track{background:transparent}::-webkit-scrollbar-thumb{background:#c9dce7;border-radius:8px;border:2px solid #f4f8fc}::-webkit-scrollbar-thumb:hover{background:#9dbdce}::-webkit-scrollbar-button{display:none}html{scrollbar-width:thin;scrollbar-color:#c9dce7 #f4f8fc}body{margin:0;background:#f4f8fc;color:#183d55;font:15px 'Microsoft YaHei',sans-serif;padding:28px}header{margin-bottom:24px}h1{font-size:26px;margin:0 0 8px}header p,small{color:#778e9f}.grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px}section{background:white;border:1px solid #e0eaf1;border-radius:16px;padding:24px;break-inside:avoid}.top{display:flex;justify-content:space-between;align-items:center;gap:12px}h2{font-size:18px;margin:0}span{font-size:12px;background:#edf4fa;border-radius:20px;padding:5px 12px;white-space:nowrap}.bar{height:8px;background:#edf3f7;border-radius:8px;margin:24px 0 18px;overflow:hidden}.bar i{height:100%;display:block;background:linear-gradient(90deg,#289cb6,#70ccc3);border-radius:8px}p{line-height:1.9;margin:8px 0}.note{grid-column:1/-1}details{margin-top:24px;background:white;padding:18px;border-radius:12px}summary{cursor:pointer;color:#428aa8}details p{margin:3px 0;font-size:13px}footer{margin-top:24px;font-size:12px;color:#8a9daa}@page{size:A4;margin:16mm}@media print{body{background:white;padding:0;font-size:12px}section{padding:18px}.grid{gap:12px}h1{font-size:24px}h2{font-size:16px}}"+ProgramReportDetails.Css+"</style><header><h1>学业培养进度</h1><p>课程模块 · 学分完成情况</p></header><div class='grid'>"+cards+"</div><details><summary>查看学校原始明细</summary>"+ProgramReportDetails.Build(text,tablesJson)+"</details><footer>数据来源：学校教务系统 · 导出日期："+DateTime.Now.ToString("yyyy-MM-dd")+"</footer></html>";
 }
 private sealed class ExtraViewModel(IFeatureApi api,string account):PageViewModel(api){private string _text="尚未同步培养资料。";public string Text{get=>_text;private set=>Set(ref _text,value);}public string? Tables{get;private set;}public override Task RefreshAsync()=>RunAsync(async _=>{var snapshot=SchoolSnapshot.Load(account);Tables=snapshot?.AdditionalPages.FirstOrDefault(p=>p.Key.EndsWith(":tables",StringComparison.OrdinalIgnoreCase)).Value;
 if(Tables is null)try{var capture=System.Text.Json.Nodes.JsonNode.Parse(await System.IO.File.ReadAllTextAsync(System.IO.Path.Combine(SchoolSnapshot.Folder,"capture.json")));var records=capture?["records"]?.AsArray().OfType<System.Text.Json.Nodes.JsonObject>().ToArray();if(records is not null&&SchoolSnapshot.Parse(records).Profile.Account==account)Tables=records.LastOrDefault(r=>r["kind"]?.ToString()=="page"&&r["path"]?.ToString().Contains("program-completion")==true)?["data"]?["tables"]?.ToJsonString();}catch{}
 Text=snapshot?.AdditionalPages.FirstOrDefault(p=>p.Key.Contains("program-completion",StringComparison.OrdinalIgnoreCase)&&!p.Key.EndsWith(":tables")).Value??"学校尚未返回培养资料，请刷新后查看。";});}
}
