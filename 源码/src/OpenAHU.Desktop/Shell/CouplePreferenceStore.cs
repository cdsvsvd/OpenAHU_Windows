using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace OpenAHU.Desktop.Shell;
internal sealed record CouplePreference(string Code,bool SelfMale);
internal static class CouplePreferenceStore
{
 private static string FilePath(string account)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","Sharing","couple-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account.Trim().ToUpperInvariant())))+".bin");
 internal static CouplePreference? Load(string account,string? path=null){try{var data=ProtectedData.Unprotect(File.ReadAllBytes(path??FilePath(account)),Encoding.UTF8.GetBytes(account.Trim().ToUpperInvariant()),DataProtectionScope.CurrentUser);var value=JsonSerializer.Deserialize<CouplePreference>(data);return value is not null&&value.Code.Length==7&&value.Code.All(char.IsAsciiDigit)?value:null;}catch(Exception e)when(e is IOException or UnauthorizedAccessException or CryptographicException or JsonException){return null;}}
 internal static void Save(string account,CouplePreference preference,string? path=null){if(preference.Code.Length!=7||!preference.Code.All(char.IsAsciiDigit))throw new InvalidOperationException("安全码必须是7位数字。");var file=path??FilePath(account);Directory.CreateDirectory(Path.GetDirectoryName(file)!);var data=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(preference),Encoding.UTF8.GetBytes(account.Trim().ToUpperInvariant()),DataProtectionScope.CurrentUser);File.WriteAllBytes(file+".tmp",data);File.Move(file+".tmp",file,true);}
 internal static void Forget(string account,string? path=null){var file=path??FilePath(account);if(File.Exists(file))File.Delete(file);}
}
