using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
namespace OpenAHU.Desktop.Shell;
public sealed class SchoolSyncPage : UserControl, IDisposable
{
 public const string AuthenticationEntryUrl="https://one.ahu.edu.cn/tp_up/";
 public const string EntryUrl="https://wvpn.ahu.edu.cn/https/77726476706e69737468656265737421fae00f9d2f2526557a1dc7af96/student/home";
 private const string SourcePrefix="https://wvpn.ahu.edu.cn/https/77726476706e69737468656265737421fae00f9d2f2526557a1dc7af96/";
 private readonly WebView2 _browser=new();
 private Window? _backgroundWindow;
 private readonly Border _browserSurface=new(){Opacity=0,IsHitTestVisible=false};
 private readonly bool _forceAuthentication;
 private readonly string? _explicitAccount,_explicitPassword;
 private readonly bool _timetableOnly;
 public PartnerSchedule? PartnerResult{get;private set;}
 private bool GetCredentials(out string account,out string password){if(_explicitAccount is not null){account=_explicitAccount;password=_explicitPassword??"";return password.Length>0;}return SchoolSessionCredentials.TryGet(out account,out password);}
 private readonly TextBlock _status=new(){Text="正在准备自动登录与同步。",TextWrapping=TextWrapping.Wrap};
 private readonly TextBox _preview=new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=14,BorderThickness=new Thickness(0),Padding=new Thickness(16)};
 private readonly List<JsonObject> _records=[];
 private readonly string _folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","SchoolData");
 private readonly string _browserProfile;
 private bool _ready,_capturing,_disposed,_starting,_automatic,_walking;
 private bool _autoStarted;
 private int _navigationVersion;
 private int _completedNavigationVersion;
 private async Task WatchNavigationAsync(int version){try{await Task.Delay(TimeSpan.FromSeconds(35),_automation.Token);if(!_disposed&&_automatic&&_navigationVersion==version&&_completedNavigationVersion!=version)Fail("学校页面连接超时，已保留资料，请检查校园网或 WebVPN 后重试。");}catch(OperationCanceledException){}}
 private ulong _activeNavigationId;
 private int _navigationRetries;
 private bool _openedProtectedFromGateway;
 private bool _gradesDeferred;
 private static void NavigationLog(string message){try{var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","Diagnostics");Directory.CreateDirectory(folder);var path=Path.Combine(folder,"school-navigation.log");if(File.Exists(path)&&new FileInfo(path).Length>262144)File.Move(path,path+".previous",true);File.AppendAllText(path,DateTimeOffset.Now.ToString("O")+" "+message+Environment.NewLine);}catch{}}
 private int _loginSubmissions;
 private readonly System.Windows.Threading.DispatcherTimer _pagePoll=new(){Interval=TimeSpan.FromSeconds(2)};
 private bool _polling;
 private readonly HashSet<string> _processingLogins=new(StringComparer.Ordinal);
 private readonly Dictionary<string,int> _ssoVisits=new(StringComparer.OrdinalIgnoreCase);
 private bool _vpnRecovered, _portalOpened;
 private string? _lastSubmittedUri;
 private readonly Queue<string> _pendingPages=new();
 private readonly HashSet<string> _queuedLinks=new(StringComparer.OrdinalIgnoreCase);
 private readonly HashSet<string> _visitedPages=new(StringComparer.OrdinalIgnoreCase);
 private CancellationTokenSource _automation=new();

 public event Action<string>? Failed;
 private void Fail(string message){_automatic=false;_status.Text=message;Failed?.Invoke(message);}
 private string CheckpointPath=>Path.Combine(_folder,"resume-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(GetCredentials(out var account,out _)?account:"guest")))[..16]+".json");
 public event Action<int,string>? ProgressChanged;
 private int _progress;
 private void Progress(int value,string label){_progress=Math.Max(_progress,value);ProgressChanged?.Invoke(_progress,label);}
 public event EventHandler? SyncCompleted;
 public event EventHandler? VerificationRequired;
 private bool _manualVerification;
 public void SetVerificationVisible(bool visible){_manualVerification=visible;if(visible){if(_backgroundWindow is not null)_backgroundWindow.Content=null;_browserSurface.Child=_browser;}else{_browserSurface.Child=null;if(_backgroundWindow is not null)_backgroundWindow.Content=_browser;}_browser.Visibility=Visibility.Visible;_browserSurface.Opacity=visible?1:0;_browserSurface.IsHitTestVisible=visible;}
 public void ContinueAfterVerification(){_manualVerification=false;_lastSubmittedUri=null;_ssoVisits.Clear();_loginSubmissions=0;}
 public Task SynchronizeAsync()=>_automatic||_walking||_starting?Task.CompletedTask:StartAutomaticAsync();
 public SchoolSyncPage(string? captureFolder=null,string? browserProfile=null,bool forceAuthentication=false,string? account=null,string? password=null,bool timetableOnly=false)
 {
  _explicitAccount=account;_explicitPassword=password;_timetableOnly=timetableOnly;
  if(captureFolder is not null)_folder=captureFolder;
  _browserProfile=browserProfile??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","SchoolBrowser",GetCredentials(out var profileAccount,out _)?Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(profileAccount)))[..16]:"guest");
  _forceAuthentication=forceAuthentication;
  Content=_browserSurface;
  _pagePoll.Tick+=async(_,_)=>{if(_polling||!_automatic||!_ready||_walking||_processingLogins.Count>0||_browser.Source?.AbsoluteUri==_lastSubmittedUri)return;_polling=true;try{await ProcessAutomaticPageAsync();}finally{_polling=false;}};_pagePoll.Start();
  Loaded+=async(_,_)=>{if(!_autoStarted&&GetCredentials(out _,out _)){_autoStarted=true;await StartAutomaticAsync();}};

 }
 private async Task OpenAsync()
 {
  if(_starting||_disposed)return;_starting=true;
  try{
   if(!_ready){
    _backgroundWindow=new Window{Width=1200,Height=850,Left=-30000,Top=-30000,WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,ResizeMode=ResizeMode.NoResize,Content=_browser};
    _backgroundWindow.Show();
    var environment=await CoreWebView2Environment.CreateAsync(null,_browserProfile);
    await _browser.EnsureCoreWebView2Async(environment);if(_disposed)return;SetVerificationVisible(false);Progress(8,"学校浏览器已就绪");
    if(_forceAuthentication)_browser.CoreWebView2.CookieManager.DeleteAllCookies();
    _browser.CoreWebView2.Settings.IsPasswordAutosaveEnabled=false;
    _browser.CoreWebView2.Settings.IsGeneralAutofillEnabled=false;
    _browser.CoreWebView2.WebResourceResponseReceived+=Receive;
    _browser.CoreWebView2.NavigationCompleted+=async(_,e)=>{
     if(!_automatic||_disposed)return;
     if(e.NavigationId!=_activeNavigationId){NavigationLog($"superseded navigation={e.NavigationId} status={e.WebErrorStatus}");return;}
     _completedNavigationVersion=_navigationVersion;
     if(e.IsSuccess){await ProcessAutomaticPageAsync();return;}
     var host=_browser.Source?.Host??"unknown";
     NavigationLog($"failed host={host} navigation={e.NavigationId} status={e.WebErrorStatus} http={e.HttpStatusCode}");
     if(_walking&&_capturing)return; // The page collector handles business-page errors; do not restart authentication.
     if(e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
     if(e.WebErrorStatus==CoreWebView2WebErrorStatus.ConnectionAborted&&e.HttpStatusCode>=200&&e.HttpStatusCode<300){await ProcessAutomaticPageAsync();return;}
     if(e.WebErrorStatus.ToString().StartsWith("Certificate",StringComparison.Ordinal)){Fail("学校站点的安全证书验证失败，请检查电脑日期、系统证书与网络环境；未跳过证书验证。");return;}
     if(_navigationRetries<2){_navigationRetries++;_lastSubmittedUri=null;_openedProtectedFromGateway=false;Progress(13,"重新进入学校认证");try{await Task.Delay(700,_automation.Token);}catch(OperationCanceledException){return;}if(!_disposed&&_automatic){_portalOpened=false;_ssoVisits.Clear();_browser.CoreWebView2.Navigate(host=="jw.ahu.edu.cn"&&e.HttpStatusCode>=500?AuthenticationEntryUrl:"https://wvpn.ahu.edu.cn/");}return;}
     Fail($"软件内学校页面连接失败（{e.WebErrorStatus}，HTTP {e.HttpStatusCode}）。已记录诊断信息，请联系维护者检查；已保存的数据不受影响。");
    };
    _browser.CoreWebView2.NavigationStarting+=(_,e)=>{
     var secure=SecurePortalRedirect(e.Uri);
     if(secure is not null){e.Cancel=true;NavigationLog("upgraded portal redirect to HTTPS host=one.ahu.edu.cn");Dispatcher.BeginInvoke(new Action(()=>{if(!_disposed&&_automatic)_browser.CoreWebView2.Navigate(secure);}));return;}
     if(!IsSchoolUri(e.Uri)){e.Cancel=true;NavigationLog("blocked navigation scheme/host="+(Uri.TryCreate(e.Uri,UriKind.Absolute,out var blocked)?blocked.Scheme+"://"+blocked.Host:"invalid"));_status.Text="已阻止离开学校站点。";return;}
     _activeNavigationId=e.NavigationId;Progress(12,"正在连接学校认证");_ = WatchNavigationAsync(++_navigationVersion);
    };
    _browser.CoreWebView2.NewWindowRequested+=(_,e)=>{e.Handled=true;var secure=SecurePortalRedirect(e.Uri);if(secure is not null)_browser.CoreWebView2.Navigate(secure);else if(IsSchoolUri(e.Uri))_browser.CoreWebView2.Navigate(e.Uri);};
    _browser.CoreWebView2.DownloadStarting+=(_,e)=>{e.Cancel=true;_status.Text="本入口采集网页数据；文件下载请使用学校网页的正式导出功能。";};
    _ready=true;
   }
   _browser.CoreWebView2.Navigate(_forceAuthentication?AuthenticationEntryUrl:EntryUrl);_status.Text="正在加载学校页面，准备自动登录。";
  }catch(Exception ex){Fail("学校浏览器启动失败："+ex.GetType().Name+"。请关闭旧版安大通后重试。");}
  finally{_starting=false;}
 }
 public static string? SecurePortalRedirect(string value){
  if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||uri.Scheme!="http"||!uri.Host.Equals("one.ahu.edu.cn",StringComparison.OrdinalIgnoreCase)||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return null;
  return new UriBuilder(uri){Scheme="https",Port=-1}.Uri.AbsoluteUri;
 }
 public static bool IsSchoolUri(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&(uri.Host=="ahu.edu.cn"||uri.Host.EndsWith(".ahu.edu.cn",StringComparison.OrdinalIgnoreCase));
 public static bool IsAcademicResource(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&(uri.AbsoluteUri.StartsWith(SourcePrefix,StringComparison.OrdinalIgnoreCase)||uri.Host=="jw.ahu.edu.cn")&&uri.AbsolutePath.Contains("/student/",StringComparison.OrdinalIgnoreCase);
 private bool OnStudentPage()=>_ready&&_browser.Source is not null&&IsAcademicResource(_browser.Source.AbsoluteUri)&&!Regex.IsMatch(_browser.Source.AbsolutePath,@"/login|/logout",RegexOptions.IgnoreCase);
 private void StartCapture(){if(!OnStudentPage()){_status.Text="请先完成学校登录并进入学生主页。";return;}_capturing=true;_status.Text="正在采集：请依次打开个人资料、课表、成绩、考试等本人页面。";_browser.Reload();}
 private async void Receive(object? sender,CoreWebView2WebResourceResponseReceivedEventArgs e)
 {
  if(_timetableOnly&&!Regex.IsMatch(new Uri(e.Request.Uri).AbsolutePath,@"/course-table/|/ws/semester/|/home/menu$"))return;
  if(!_capturing||_disposed||!OnStudentPage()||!IsAcademicResource(e.Request.Uri)||e.Response.StatusCode!=200)return;
  try{
   if(!e.Response.Headers.GetHeader("Content-Type").Contains("json",StringComparison.OrdinalIgnoreCase))return;
   using var stream=await e.Response.GetContentAsync();if(stream is null)return;
   using var reader=new StreamReader(stream);var buffer=new char[1024*1024];int total=0,read;
   while(total<buffer.Length&&(read=await reader.ReadAsync(buffer.AsMemory(total,buffer.Length-total)))>0)total+=read;
   if(total==buffer.Length||!_capturing||_disposed)return;
   var value=JsonNode.Parse(new string(buffer,0,total));if(value is null)return;Redact(value);
   if(new Uri(e.Request.Uri).AbsolutePath.EndsWith("/home/menu")&&value is JsonArray menu)foreach(var item in menu.OfType<JsonObject>())if(Regex.IsMatch(item["title"]?.ToString()??"",@"^(我的课表|我的成绩|考试信息查询|学籍信息|培养方案完成情况)$"))QueueAcademicLink(item["href"]?.ToString());
   await SaveAsync(new JsonObject{["kind"]="response",["path"]=new Uri(e.Request.Uri).AbsolutePath,["collectedAt"]=DateTimeOffset.UtcNow,["data"]=value});
  }catch{if(!_disposed)_status.Text="部分网页响应无法采集，请保留当前页面并点击“保存当前页面”。";}
 }
 public static void Redact(JsonNode node)
 {
  if(node is JsonObject obj){foreach(var entry in obj.ToArray()){var key=entry.Key.ToLowerInvariant();if(key.Contains("password")||key.Contains("token")||key.Contains("cookie")||key.Contains("authorization")||key.Contains("session")||key.Contains("ticket")||key.Contains("csrf")||key is "rsa" or "lt")obj[entry.Key]="[已移除认证字段]";else if(entry.Value is not null)Redact(entry.Value);}}
  else if(node is JsonArray array)foreach(var child in array)if(child is not null)Redact(child);
 }
 private async Task SavePageAsync()
 {
  if(!_capturing||!OnStudentPage()){_status.Text="请先登录学生主页并开始采集。";return;}
  try{
   var encoded=await _browser.ExecuteScriptAsync("JSON.stringify({title:document.title,text:document.body.innerText.slice(0,180000),tables:Array.from(document.querySelectorAll('table')).map(t=>Array.from(t.rows).map(r=>Array.from(r.cells).map(c=>c.innerText))),tableLayout:Array.from(document.querySelectorAll('table')).map(t=>Array.from(t.rows).map(r=>Array.from(r.cells).map(c=>({text:c.innerText,rowSpan:c.rowSpan,colSpan:c.colSpan})))) ,selects:Array.from(document.querySelectorAll('select')).map(s=>({id:s.id,name:s.name,value:s.value,options:Array.from(s.options).map(o=>({text:o.text,value:o.value,selected:o.selected}))}))})");
   var json=JsonSerializer.Deserialize<string>(encoded);var data=JsonNode.Parse(json??"{}");
   if(_browser.Source.AbsolutePath.Contains("/grade/sheet/",StringComparison.OrdinalIgnoreCase)&&data is JsonObject pageData){
    var statistic=await _browser.ExecuteScriptAsync(GradeStatisticsScript);
    var statisticJson=JsonSerializer.Deserialize<string>(statistic);
    if(statisticJson is not null)pageData["gradeStatistics"]=JsonNode.Parse(statisticJson);
   }
   await SaveAsync(new JsonObject{["kind"]="page",["path"]=_browser.Source.AbsolutePath,["collectedAt"]=DateTimeOffset.UtcNow,["data"]=data});
  }catch{_status.Text="当前页面保存失败，请在页面加载完成后重试。";}
 }
 public const string GradeStatisticsScript="""
 (()=>{
  for(const script of Array.from(document.scripts)){
   const match=(script.textContent||'').match(/var\s+gpaSemesterModel\s*=\s*([\s\S]*?);\s*var\s+semesterIdsubMap/);
   if(!match)continue;
   try{
    const model=JSON.parse(match[1].replace(/'((?:\\.|[^'\\])*)'/g,(_,value)=>JSON.stringify(value)));
    if(!model)return null;
    const fields=['gpa','totalCredits','inPlanCredits','outPlanCredits','majorRank','majorHeadCount','updatedDateTimeStr'];
    const result=Object.fromEntries(fields.map(key=>[key,model[key]??null]));
    result.gpaSemesterSubs=(model.gpaSemesterSubs||[]).map(item=>Object.fromEntries(['semesterId',...fields].map(key=>[key,item[key]??null])));
    return JSON.stringify(result);
   }catch{return null;}
  }
  return null;
 })()
 """;
 private readonly SemaphoreSlim _saveLock=new(1,1);
 private async Task SaveAsync(JsonObject record)
 {
  await _saveLock.WaitAsync();try{
   if(_records.Count>=256){_capturing=false;_status.Text="本次已采集256项，请停止并完成数据适配后继续。";return;}
   _records.RemoveAll(r=>r["kind"]?.ToString()==record["kind"]?.ToString()&&r["path"]?.ToString()==record["path"]?.ToString());_records.Add(record);Directory.CreateDirectory(_folder);
   var snapshot=new JsonObject{["format"]="OpenAHU.SchoolCapture.v1",["source"]=EntryUrl,["updatedAt"]=DateTimeOffset.UtcNow,["records"]=new JsonArray(_records.Select(r=>(JsonNode)r.DeepClone()).ToArray())};
   var temp=Path.Combine(_folder,"capture.tmp");await File.WriteAllTextAsync(temp,snapshot.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,Path.Combine(_folder,"capture.json"),true);await File.WriteAllTextAsync(CheckpointPath+".tmp",snapshot.ToJsonString());File.Move(CheckpointPath+".tmp",CheckpointPath,true);
   _preview.Text=$"已保存 {_records.Count} 项网页资料到本机。\n完整校验通过后自动更新业务页；同步期间保留上次资料。\n\n"+string.Join("\n",_records.Select((r,i)=>$"第{i+1}项："+(r["kind"]?.ToString()=="page"?"页面文字与表格":"教务数据响应")));
   if(!_automatic)_status.Text=$"已保存 {_records.Count} 项教务资料。";
  }finally{_saveLock.Release();}
 }

 public static bool IsOfficialLoginUri(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&(uri.Host=="wvpn.ahu.edu.cn"||uri.Host=="cas.ahu.edu.cn"||uri.Host=="one.ahu.edu.cn"||uri.Host=="jw.ahu.edu.cn")&&(uri.AbsolutePath=="/student/login"||uri.AbsolutePath=="/login"||uri.AbsolutePath.Contains("/cas/login",StringComparison.OrdinalIgnoreCase)||uri.AbsoluteUri.StartsWith(SourcePrefix+"student/login",StringComparison.OrdinalIgnoreCase));
 public static bool IsReadOnlyStudentLink(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&IsAcademicResource(value)&&!Regex.IsMatch(uri.AbsolutePath+uri.Query,@"login|logout|delete|remove|withdraw|enroll|register|save|submit|drop|confirm|cancel|purchase|order|apply|signup",RegexOptions.IgnoreCase);
 public static string? ResolveAcademicLink(string current,string value){
  if(!Uri.TryCreate(current,UriKind.Absolute,out var active)||!IsSchoolUri(current))return null;
  var vpn=active.Host.Equals("wvpn.ahu.edu.cn",StringComparison.OrdinalIgnoreCase);
  string route;
  if(value.StartsWith("/student/",StringComparison.OrdinalIgnoreCase))route=value;
  else if(Uri.TryCreate(value,UriKind.Absolute,out var target)&&target.Scheme=="https"&&target.Host.Equals("jw.ahu.edu.cn",StringComparison.OrdinalIgnoreCase))route=target.PathAndQuery;
  else if(value.StartsWith(SourcePrefix,StringComparison.OrdinalIgnoreCase))route="/"+value[SourcePrefix.Length..];
  else return null;
  if(!route.StartsWith("/student/",StringComparison.OrdinalIgnoreCase))return null;
  var result=vpn?SourcePrefix+route.TrimStart('/') : "https://jw.ahu.edu.cn"+route;
  return IsReadOnlyStudentLink(result)?result:null;
 }
 public static string? ResolveAccountPageLink(string current,string value,string? studentKey){
  var resolved=ResolveAcademicLink(current,value);if(resolved is null||string.IsNullOrEmpty(studentKey)||!studentKey.All(char.IsAsciiDigit))return resolved;
  var uri=new Uri(resolved);var key=AcademicPageKey(resolved);
  var suffix=key switch{
   "/student/for-std/student-info"=>"/info/"+studentKey,
   "/student/for-std/exam-arrange"=>"/info/"+studentKey,
   "/student/for-std/program-completion-preview"=>"/info/"+studentKey,
   "/student/for-std/grade/sheet"=>"/semester-index/"+studentKey,
   _=>null};
  return suffix is null?resolved:new UriBuilder(uri){Path=uri.AbsolutePath+suffix}.Uri.AbsoluteUri;
 }
 public static string AcademicPageKey(string value){
  var path=Uri.TryCreate(value,UriKind.Absolute,out var uri)?uri.AbsolutePath:value.Split('?')[0];
  var offset=path.IndexOf("/student/",StringComparison.OrdinalIgnoreCase);
  return offset>=0?path[offset..]:path;
 }
 private void QueueAcademicLink(string? value)
 {
  if(_timetableOnly&&value?.Contains("/course-table",StringComparison.OrdinalIgnoreCase)!=true)return;
  if(string.IsNullOrWhiteSpace(value))return;
  var link=ResolveAcademicLink(_browser.Source?.AbsoluteUri??EntryUrl,value);if(link is null)return;
  var key=AcademicPageKey(link);
  if(Regex.IsMatch(key,@"/student/(?:for-std/(?:student-info|program-completion-preview|course-table|exam-arrange|grade/sheet)(?:/|$|\?))",RegexOptions.IgnoreCase)&&!_visitedPages.Contains(key)&&_pendingPages.Count+_visitedPages.Count<24&&_queuedLinks.Add(key))_pendingPages.Enqueue(link);
 }
 private async Task StartAutomaticAsync()
 {
  if(_disposed)return;
  if(!GetCredentials(out _,out _)){_status.Text="尚无本次软件登录凭据，请退出并重新登录安大通。";return;}
  _progress=0;_gradesDeferred=false;_navigationRetries=0;_openedProtectedFromGateway=false;_automation.Cancel();_automation.Dispose();_automation=new();_automatic=true;_capturing=false;_loginSubmissions=0;_lastSubmittedUri=null;_vpnRecovered=false;_portalOpened=false;_ssoVisits.Clear();_pendingPages.Clear();_queuedLinks.Clear();_visitedPages.Clear();_records.Clear();
  try{if(File.Exists(CheckpointPath)&&JsonNode.Parse(await File.ReadAllTextAsync(CheckpointPath))?["records"] is JsonArray records){foreach(var record in records.OfType<JsonObject>())_records.Add((JsonObject)record.DeepClone());foreach(var record in _records.Where(r=>r["kind"]?.ToString()=="page")){var path=record["path"]?.ToString();if(path is not null&&!path.EndsWith("/student/home"))_visitedPages.Add(AcademicPageKey(path));}}}catch(IOException){}catch(JsonException){}
  Progress(5,_records.Count>0?"恢复已保存进度":"连接学校");await OpenAsync();
 }
 private async Task ProcessAutomaticPageAsync()
 {
  if(!_automatic||_disposed||!_ready)return;
  try{
   var current=_browser.Source?.AbsoluteUri??"";
   if(Uri.TryCreate(current,UriKind.Absolute,out var currentUri)&&currentUri.Host=="wvpn.ahu.edu.cn"&&currentUri.AbsolutePath=="/token-login"){
    var message=JsonSerializer.Deserialize<string>(await _browser.ExecuteScriptAsync("document.body.innerText"))??"";
    if(message.Contains("非法")||message.Contains("Token",StringComparison.OrdinalIgnoreCase)){
     _capturing=false;
     if(!_vpnRecovered){_vpnRecovered=true;_lastSubmittedUri=null;_portalOpened=false;_ssoVisits.Clear();_browser.CoreWebView2.CookieManager.DeleteAllCookies();_status.Text="WebVPN认证已失效，正在重新进入学校认证。";_browser.CoreWebView2.Navigate("https://wvpn.ahu.edu.cn/");}
     else{Fail("WebVPN返回无效认证，请检查校园网后重试；已有资料保留。");}
     return;
    }
   }
   if(Uri.TryCreate(current,UriKind.Absolute,out var portalUri)&&IsSchoolUri(current)&&portalUri.AbsolutePath.EndsWith("/tp_up/view",StringComparison.OrdinalIgnoreCase)){
    if(_portalOpened){return;}
    Progress(18,"学校认证已通过，正在打开教务");
    for(var attempt=0;attempt<12;attempt++){
     if(!_automatic||_disposed||_browser.Source?.AbsoluteUri!=current)return;
     var clicked=await _browser.ExecuteScriptAsync("(()=>{const e=Array.from(document.querySelectorAll('a,span,div,p')).filter(e=>e.getClientRects().length>0&&(e.innerText||'').trim()==='教务系统学生端').sort((a,b)=>a.querySelectorAll('*').length-b.querySelectorAll('*').length)[0];if(!e)return false;e.click();return true;})()");
     if(clicked=="true"){_portalOpened=true;_lastSubmittedUri=null;_status.Text="已通过学校认证，正在自动打开教务系统学生端。";return;}
     await Task.Delay(400,_automation.Token);
    }
    _status.Text="智慧安大已登录，暂未找到教务系统学生端入口。";return;
   }
   var gatewayLogin=false;
   if(Uri.TryCreate(current,UriKind.Absolute,out var gateway)&&gateway.Host=="wvpn.ahu.edu.cn"&&!gateway.AbsolutePath.StartsWith("/https/",StringComparison.OrdinalIgnoreCase)&&!IsOfficialLoginUri(current)&&gateway.AbsolutePath!="/token-login"){
    gatewayLogin=await _browser.ExecuteScriptAsync("!!document.querySelector('input[type=password]')")=="true";
    if(!gatewayLogin&&!_openedProtectedFromGateway){_openedProtectedFromGateway=true;_lastSubmittedUri=null;_browser.CoreWebView2.Navigate(EntryUrl);return;}
   }
   if(IsOfficialLoginUri(current)||gatewayLogin){
    if(_manualVerification)return;
    _capturing=false;
    if(_processingLogins.Contains(current))return;
    if(_loginSubmissions>=4||_lastSubmittedUri==current||(_ssoVisits.TryGetValue(current,out var ssoCount)&&ssoCount>=2)){Progress(15,"学校要求确认登录");VerificationRequired?.Invoke(this,EventArgs.Empty);return;}
    if(!GetCredentials(out var username,out var password)){_status.Text="软件登录凭据已失效，请重新登录安大通。";return;}
    _processingLogins.Add(current);
    try {
    await Task.Delay(150,_automation.Token);
    var script=BuildLoginScript(username,password);
    string? result=null;
    for(var attempt=0;attempt<10;attempt++){
     if(!_automatic||_disposed||_browser.Source?.AbsoluteUri!=current)return;
     result=JsonSerializer.Deserialize<string>(await _browser.ExecuteScriptAsync(script));
     if(result!="unknown")break;
     await Task.Delay(400,_automation.Token);
    }
    if(result=="sso"){_ssoVisits[current]=_ssoVisits.GetValueOrDefault(current)+1;_status.Text="正在通过智慧安大进入统一身份认证。";}
    else if(result=="submitted"){_loginSubmissions++;_lastSubmittedUri=current;_status.Text="已自动填写并提交学校登录，正在等待认证结果。";}
    else if(result=="challenge"){_status.Text="学校要求验证码或二次认证，请完成后继续。";VerificationRequired?.Invoke(this,EventArgs.Empty);}
    else Fail("学校登录表单未能识别，已保留资料，请重试或联系维护者检查页面变化。");
    }finally{_processingLogins.Remove(current);}
    return;
   }
   if(!OnStudentPage()){Progress(14,"正在等待学校认证跳转");return;}
   if(_progress<25)Progress(20,"认证完成，正在读取资料");_capturing=true;
   await CollectAutomaticPagesAsync();
  }catch(OperationCanceledException){}
  catch(Exception ex){if(!_disposed){NavigationLog("collection failure="+ex.GetType().Name);Fail("读取学校资料失败："+(ex is InvalidDataException?ex.Message:"页面未在规定时间完成加载")+"。已保留采集进度，可重新尝试。");}}
 }
 public static string BuildLoginScript(string username,string password)
 {
  var userJson=JsonSerializer.Serialize(username);var passwordJson=JsonSerializer.Serialize(password);
  return "(()=>{const visible=e=>e&&e.getClientRects().length>0;const u=document.getElementById('un'),p=document.getElementById('pd');if(!u||!p){const sso=Array.from(document.querySelectorAll('a,button,input[type=button]')).find(e=>visible(e)&&/^(智慧安大|统一身份认证登录)$/.test((e.innerText||e.value||'').trim()));if(sso){sso.click();return 'sso';}return 'unknown';}const challenge=Array.from(document.querySelectorAll('input')).some(e=>visible(e)&&/captcha|verifycode|otp|smscode|mcode/i.test((e.id||'')+' '+(e.name||'')));if(challenge)return 'challenge';const setter=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;setter.call(u,"+userJson+");setter.call(p,"+passwordJson+");for(const el of [u,p]){el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));}const b=Array.from(document.querySelectorAll('#index_login_btn')).find(visible);if(!b)return 'unknown';b.click();return 'submitted';})()";
 }
 private async Task CollectAutomaticPagesAsync()
 {
  if(_walking)return;_walking=true;var token=_automation.Token;
  try{
   while(_automatic&&!_disposed&&OnStudentPage()){
    token.ThrowIfCancellationRequested();
    for(var readyAttempt=0;readyAttempt<20;readyAttempt++){
     var readyState=await _browser.ExecuteScriptAsync("document.readyState==='complete' && !!document.body && document.body.innerText.length>20");
     if(readyState=="true")break;
     await Task.Delay(100,token);
    }
    await Task.Delay(200,token);
    var uri=_browser.Source!.AbsoluteUri;
    NavigationLog("collect page="+AcademicPageKey(uri)+" pending="+_pendingPages.Count);
    if(_browser.Source.AbsolutePath.Contains("/grade/sheet/",StringComparison.OrdinalIgnoreCase)){
     var complete=false;
     for(var wait=0;wait<100;wait++){
      token.ThrowIfCancellationRequested();
      var done=await _browser.ExecuteScriptAsync("(()=>{const modal=document.querySelector('#progress-bar-modal');return !!document.querySelector('.table-wrapper .student-grade-table tbody tr')&&(!modal||getComputedStyle(modal).display==='none');})()");
      if(done=="true"||_records.Any(r=>r["kind"]?.ToString()=="response"&&r["data"] is JsonObject grade&&grade["semesterId2studentGrades"] is JsonObject)){complete=true;break;}
      await Task.Delay(200,token);
     }
     if(!complete)throw new InvalidDataException("学校成绩页面仍在加载，保留上次完整成绩");
    }
    if(_browser.Source.AbsolutePath.Contains("/course-table",StringComparison.OrdinalIgnoreCase)){
     for(var wait=0;wait<100&&!_records.Any(r=>Regex.IsMatch(r["path"]?.ToString()??"",@"/course-table/semester/\d+/print-data$"));wait++)await Task.Delay(200,token);
    }
    if(_browser.Source.AbsolutePath.EndsWith("/student/home",StringComparison.OrdinalIgnoreCase)){
     await _browser.ExecuteScriptAsync("window.__openAhuMenu=null;fetch(location.pathname+'/menu',{credentials:'include',cache:'no-store'}).then(r=>r.ok?r.json():null).then(v=>{window.__openAhuMenu=JSON.stringify(v);}).catch(()=>{window.__openAhuMenu='null';});");
     for(var retry=0;retry<60;retry++){
      token.ThrowIfCancellationRequested();
      var menuEncoded=await _browser.ExecuteScriptAsync("window.__openAhuMenu");
      var menuJson=JsonSerializer.Deserialize<string>(menuEncoded);
      if(menuJson is not null){
       if(JsonNode.Parse(menuJson) is JsonArray menu){
        foreach(var item in menu.OfType<JsonObject>())if(Regex.IsMatch(item["title"]?.ToString()??"",@"^(我的课表|我的成绩|考试信息查询|学籍信息|培养方案完成情况)$"))QueueAcademicLink(item["href"]?.ToString());
       }
       break;
      }
      await Task.Delay(150,token);
     }
    }
    if(_visitedPages.Add(AcademicPageKey(uri))){
     _status.Text=$"正在自动读取教务页面（第{_visitedPages.Count}页）…";
     Progress(Math.Min(90,25+_visitedPages.Count*10),$"读取教务资料（{_visitedPages.Count}页）");if(!_timetableOnly||_browser.Source.AbsolutePath.Contains("/course-table"))await SavePageAsync();
     var result=await _browser.ExecuteScriptAsync("JSON.stringify(Array.from(document.querySelectorAll('a[href]')).filter(a=>/课表|课程表|成绩|考试|个人|学籍|培养|修读|timetable|grade|exam|profile|plan/i.test(a.innerText||'')).map(a=>a.href))");
     var links=JsonSerializer.Deserialize<string[]>(JsonSerializer.Deserialize<string>(result)??"[]")??[];
     foreach(var link in links)QueueAcademicLink(link);
    }
    if(_pendingPages.Count==0){
     try{if(_timetableOnly){if(!GetCredentials(out var partnerAccount,out _))throw new InvalidDataException("账号缺失");PartnerResult=PartnerSchedule.Parse(_records,partnerAccount);Progress(100,"对方课表同步完成");_automatic=false;_capturing=false;SyncCompleted?.Invoke(this,EventArgs.Empty);break;}var snapshot=SchoolSnapshot.Parse(_records,allowMissingGrades:_gradesDeferred);if(GetCredentials(out var expectedAccount,out _)&&snapshot.Profile.Account!=expectedAccount)throw new InvalidOperationException("学校返回的账号不一致，请重新认证。");Progress(95,"保存到本机");if(_folder==SchoolSnapshot.Folder)await snapshot.SaveAsync();Progress(100,"同步完成");_status.Text=$"同步完成：{snapshot.Courses.Length}个上课时段、{snapshot.Grades.Length}条成绩、{snapshot.Exams.Length}项考试；首页和业务页已切换为学校数据。";_preview.Text=$"已读取{_visitedPages.Count}页，采集{_records.Count}项资料。本机已保存。";_automatic=false;_capturing=false;SyncCompleted?.Invoke(this,EventArgs.Empty);}
     catch(Exception ex) when(ex is InvalidDataException or FormatException or System.Text.Json.JsonException){NavigationLog("incomplete collection: "+ex.GetType().Name);Fail("学校资料尚未完整读取："+ex.Message+"。已保存采集进度，请重试；原资料保持不变。");}
     break;}
    var next=_pendingPages.Dequeue();
    if(GetCredentials(out var owner,out _))next=ResolveAccountPageLink(_browser.Source!.AbsoluteUri,next,SchoolSnapshot.ConfirmedStudentKey(_records,owner))??next;
    var nextKey=AcademicPageKey(next);var optional=nextKey.Contains("/program-completion-preview",StringComparison.OrdinalIgnoreCase);
    NavigationLog("navigate page="+nextKey+" optional="+optional);
    Progress(Math.Min(90,25+_visitedPages.Count*10),nextKey.Contains("grade/sheet")?"正在读取课程成绩":optional?"正在读取培养进度":nextKey.Contains("course-table")?"正在读取课程安排":nextKey.Contains("exam-arrange")?"正在读取考试信息":"正在读取学籍信息");
    var completion=new TaskCompletionSource<bool>();
    void Done(object? sender,CoreWebView2NavigationCompletedEventArgs e){if(e.NavigationId==_activeNavigationId)completion.TrySetResult(e.IsSuccess||(e.WebErrorStatus==CoreWebView2WebErrorStatus.ConnectionAborted&&e.HttpStatusCode>=200&&e.HttpStatusCode<300));}
    void Changed(object? sender,CoreWebView2SourceChangedEventArgs e){if(!e.IsNewDocument)completion.TrySetResult(true);}
    _browser.CoreWebView2.NavigationCompleted+=Done;
    _browser.CoreWebView2.SourceChanged+=Changed;
    try{
     _browser.CoreWebView2.Navigate(next);bool completed;
     try{completed=await completion.Task.WaitAsync(TimeSpan.FromSeconds(30),token);}catch(TimeoutException){completed=false;}
     if(!completed){
      NavigationLog("page unavailable="+nextKey);
      if(optional||nextKey.Contains("/grade/sheet",StringComparison.OrdinalIgnoreCase)){if(!optional)_gradesDeferred=true;_status.Text=optional?"学校培养进度页面暂不可用，继续读取其余资料。":"学校成绩页暂不可用，保存其他资料后进入主界面。";_browser.CoreWebView2.Navigate(ResolveAcademicLink(next,"/student/home")!);await Task.Delay(500,token);continue;}
      Fail("学校"+(nextKey.Contains("grade/sheet")?"成绩":nextKey.Contains("exam-arrange")?"考试":"资料")+"页面未能加载，已保留采集进度，请重试。");break;
     }
    }
    finally{_browser.CoreWebView2.NavigationCompleted-=Done;_browser.CoreWebView2.SourceChanged-=Changed;}
   }
  }finally{_walking=false;}
 }

 public void Dispose(){if(_disposed)return;_disposed=true;_pagePoll.Stop();_automatic=false;_automation.Cancel();_capturing=false;_browser.Dispose();if(_backgroundWindow is not null){_backgroundWindow.Content=null;_backgroundWindow.Close();_backgroundWindow=null;}}
}


















