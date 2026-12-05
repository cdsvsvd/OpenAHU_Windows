using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Text.Json;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
var builder=WebApplication.CreateBuilder(args);
var folder=Path.GetFullPath(builder.Configuration["DataDirectory"]??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU-SharingServer"));Directory.CreateDirectory(folder);
var pfx=Path.Combine(folder,"server.pfx");
if(!File.Exists(pfx)){using var rsa=RSA.Create(3072);var req=new CertificateRequest("CN=OpenAHU Sharing Server",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));using var made=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(3));File.WriteAllBytes(pfx,made.Export(X509ContentType.Pfx));}
var cert=X509CertificateLoader.LoadPkcs12FromFile(pfx,null);var port=int.Parse(builder.Configuration["Port"]??"18443");
builder.WebHost.ConfigureKestrel(o=>{o.Limits.MaxRequestBodySize=2_000_000;o.ListenAnyIP(port,l=>l.UseHttps(cert));});
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=40,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
var file=Path.Combine(folder,"members.json");var gate=new object();var members=File.Exists(file)?JsonSerializer.Deserialize<List<Member>>(File.ReadAllText(file))??[]:new List<Member>();
void Save(){var temp=file+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(members));File.Move(temp,file,true);}
string Hash(string s)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)));
Member? Auth(HttpContext c){var token=c.Request.Headers.Authorization.ToString();if(!token.StartsWith("Bearer "))return null;var h=Hash(token[7..]);return members.FirstOrDefault(x=>CryptographicOperations.FixedTimeEquals(Convert.FromHexString(x.SecretHash),Convert.FromHexString(h)));}
IResult Bad(string message,int status=400)=>Results.Json(new {message},statusCode:status);
var app=builder.Build();app.UseRateLimiter();app.MapGet("/health",()=>Results.Ok(new{status="ok"}));
app.MapPost("/v1/register",(Registration request)=>{lock(gate){if(request.Identity.Length!=64||request.Secret.Length!=64||!request.Identity.All(Uri.IsHexDigit)||!request.Secret.All(Uri.IsHexDigit))return Bad("客户端身份无效。");var existing=members.FirstOrDefault(m=>m.Identity==request.Identity);if(existing is not null){if(existing.SecretHash!=Hash(request.Secret))return Bad("身份验证失败。",401);return Results.Ok(new{code=existing.Code,allowed=existing.Allowed,bound=existing.Partner!=null});}string code;do{code=RandomNumberGenerator.GetInt32(1_000_000,10_000_000).ToString();}while(members.Any(m=>m.Code==code));members.Add(new Member{Identity=request.Identity,SecretHash=Hash(request.Secret),Code=code});Save();return Results.Ok(new{code,allowed=false,bound=false});}});
app.MapPost("/v1/publish",(HttpContext c,Publication request)=>{lock(gate){var m=Auth(c);if(m is null)return Bad("身份验证失败。",401);if(request.Schedule.ValueKind!=JsonValueKind.Object)return Bad("课表格式不正确。");m.Allowed=request.Allowed;m.Schedule=request.Allowed?request.Schedule.Clone():null;Save();return Results.Ok(new{code=m.Code,allowed=m.Allowed,bound=m.Partner!=null});}});
app.MapPost("/v1/bind",(HttpContext c,Binding request)=>{lock(gate){var self=Auth(c);if(self is null)return Bad("身份验证失败。",401);if(!self.Allowed)return Bad("请先允许课表访问。");var other=members.FirstOrDefault(x=>x.Code==request.Code);if(other is null||!other.Allowed||other.Schedule is null)return Bad("安全码无效，或对方尚未允许访问并同步课表。");if(other==self)return Bad("不能绑定自己。");if((self.Partner!=null&&self.Partner!=other.Identity)||(other.Partner!=null&&other.Partner!=self.Identity))return Bad("其中一方已有绑定对象，只能绑定一人。",409);self.Partner=other.Identity;other.Partner=self.Identity;Save();return Results.Ok(other.Schedule);}});
app.MapGet("/v1/partner",(HttpContext c)=>{lock(gate){var self=Auth(c);if(self is null)return Bad("身份验证失败。",401);var other=members.FirstOrDefault(x=>x.Identity==self.Partner);if(other is null||!self.Allowed||!other.Allowed||other.Schedule is null)return Bad("对方未允许访问课表。",403);return Results.Ok(other.Schedule);}});
app.MapPost("/v1/restore",(HttpContext c,Restoration request)=>{lock(gate){var self=Auth(c);if(self is null)return Bad("身份验证失败。",401);var other=members.FirstOrDefault(x=>x.Identity==self.Partner);if(other is null||other.Partner!=self.Identity||other.Code!=request.Code||!self.Allowed||!other.Allowed||other.Schedule is null)return Bad("绑定关系已变更或课表访问已关闭，请重新确认。",403);if(request.Schedule.ValueKind!=JsonValueKind.Object)return Bad("课表格式不正确。");self.Schedule=request.Schedule.Clone();Save();return Results.Ok(other.Schedule);}});
app.MapGet("/v1/pair-status",(HttpContext c)=>{lock(gate){var self=Auth(c);if(self is null)return Bad("身份验证失败。",401);var other=members.FirstOrDefault(x=>x.Identity==self.Partner);var bound=other is not null&&other.Partner==self.Identity;return Results.Ok(new{bound,accessible=bound&&self.Allowed&&other!.Allowed});}});
app.MapPost("/v1/unbind",(HttpContext c)=>{lock(gate){var self=Auth(c);if(self is null)return Bad("身份验证失败。",401);foreach(var member in members.Where(x=>x.Partner==self.Identity))member.Partner=null;self.Partner=null;Save();return Results.Ok(new{unbound=true});}});
var address=builder.Configuration["AdvertiseHost"]??Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&!IPAddress.IsLoopback(x))?.ToString()??"localhost";
File.WriteAllText(Path.Combine(folder,"sharing-server.json"),JsonSerializer.Serialize(new{Url=$"https://{address}:{port}",CertificateSha256=cert.GetCertHashString(HashAlgorithmName.SHA256)},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"安大通课表共享服务：https://{address}:{port}；数据目录：{folder}");
app.Run();
record Registration(string Identity,string Secret);record Publication(bool Allowed,JsonElement Schedule);record Binding(string Code);record Restoration(string Code,JsonElement Schedule);
sealed class Member{public string Identity{get;set;}="";public string SecretHash{get;set;}="";public string Code{get;set;}="";public bool Allowed{get;set;}public string? Partner{get;set;}public JsonElement? Schedule{get;set;}}
