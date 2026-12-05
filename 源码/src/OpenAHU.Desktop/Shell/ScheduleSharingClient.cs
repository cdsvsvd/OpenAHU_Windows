using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace OpenAHU.Desktop.Shell;
internal sealed class ScheduleSharingClient:IDisposable
{
 private readonly HttpClient _http;private readonly Identity _identity;private readonly bool _demo;
 internal record Identity(string Id,string Secret);
 internal record Configuration(string Url,string CertificateSha256);
 internal record PairStatus(bool Bound,bool Accessible);
 internal record State(string Code,bool Allowed,bool Bound);
 internal ScheduleSharingClient(string account){
 if(OpenAHU.Contracts.Local.LocalTestAccount.IsAccount(account)){
  if(!SchoolSessionCredentials.IsLocalTest)throw new InvalidOperationException("请先登录本地测试账号。");
  _demo=true;_identity=new("local-test","");
  var session=SessionHandshake.Read(Path.Combine(Path.GetDirectoryName(SessionHandshake.DefaultPath)!,"test-sqlserver-session.json"));
  _http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri(session.BaseUrl),Timeout=TimeSpan.FromSeconds(15)};
  _http.DefaultRequestHeaders.Add("X-OpenAHU-Session",session.Token);return;
 }
 var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","Sharing",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account)))+".bin");Directory.CreateDirectory(Path.GetDirectoryName(path)!);if(!SchoolSessionCredentials.TryGet(out var current,out var password)||!current.Equals(account,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("请先登录自己的学校账号。");
 // Domain-separated, expensive derivation keeps one identity for the same authenticated account/password on every device.
 var material=Rfc2898DeriveBytes.Pbkdf2(password,SHA256.HashData(Encoding.UTF8.GetBytes("OpenAHU.ScheduleSharing.v1|"+account.Trim().ToUpperInvariant())),600000,HashAlgorithmName.SHA256,64);
 _identity=new(Convert.ToHexString(material.AsSpan(0,32)),Convert.ToHexString(material.AsSpan(32,32)));CryptographicOperations.ZeroMemory(material);
 File.WriteAllBytes(path,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(_identity),null,DataProtectionScope.CurrentUser));

 var configFile=Path.Combine(AppContext.BaseDirectory,"sharing-server.json");if(!File.Exists(configFile))throw new InvalidOperationException("尚未配置课表共享服务器。请使用服务器生成的最新版安装包。");var config=JsonSerializer.Deserialize<Configuration>(File.ReadAllText(configFile))!;if(!Uri.TryCreate(config.Url,UriKind.Absolute,out var url)||url.Scheme!="https"||config.CertificateSha256.Length!=64)throw new InvalidOperationException("共享服务器配置无效。");
 var handler=new HttpClientHandler{ServerCertificateCustomValidationCallback=(_,cert,_,_)=>cert is not null&&DateTime.UtcNow>=cert.NotBefore.ToUniversalTime()&&DateTime.UtcNow<=cert.NotAfter.ToUniversalTime()&&CryptographicOperations.FixedTimeEquals(cert.GetCertHash(HashAlgorithmName.SHA256),Convert.FromHexString(config.CertificateSha256))};_http=new HttpClient(handler){BaseAddress=url,Timeout=TimeSpan.FromSeconds(20)};_http.DefaultRequestHeaders.Authorization=new("Bearer",_identity.Secret);
 }
 private static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true};
 private async Task<T> Read<T>(HttpResponseMessage response){using(response){if(!response.IsSuccessStatusCode){var error=await response.Content.ReadFromJsonAsync<JsonElement>();throw new InvalidOperationException(error.TryGetProperty("message",out var m)?m.GetString():"共享服务暂不可用，请稍后重试。");}return (await response.Content.ReadFromJsonAsync<T>(Json))!;}}
 internal async Task<State> Register()=>await Read<State>(await _http.PostAsJsonAsync((_demo?"/api/v1/test-sharing/register":"/v1/register"),new{Identity=_identity.Id,Secret=_identity.Secret}));
 internal async Task<State> Publish(bool allowed,PartnerSchedule schedule)=>await Read<State>(await _http.PostAsJsonAsync((_demo?"/api/v1/test-sharing/publish":"/v1/publish"),new{Allowed=allowed,Schedule=allowed?schedule:new PartnerSchedule([],default,"")}));
 internal async Task<PartnerSchedule> Bind(string code)=>await Read<PartnerSchedule>(await _http.PostAsJsonAsync((_demo?"/api/v1/test-sharing/bind":"/v1/bind"),new{Code=code}));
 internal async Task<PartnerSchedule> Restore(string code,PartnerSchedule schedule)=>await Read<PartnerSchedule>(await _http.PostAsJsonAsync((_demo?"/api/v1/test-sharing/restore":"/v1/restore"),new{Code=code,Schedule=schedule}));
 internal async Task<PairStatus> GetPairStatus()=>await Read<PairStatus>(await _http.GetAsync((_demo?"/api/v1/test-sharing/pair-status":"/v1/pair-status")));
 internal async Task Unbind()=>_ = await Read<JsonElement>(await _http.PostAsync((_demo?"/api/v1/test-sharing/unbind":"/v1/unbind"),null));
 public void Dispose()=>_http.Dispose();
}

