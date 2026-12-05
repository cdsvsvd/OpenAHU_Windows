using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
namespace OpenAHU.Desktop.Shell;
internal static class SavedLogin
{
 internal sealed record Entry(string Account,string Salt,string Hash,string? Password);
 private static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAHU","Login","saved.bin");
 internal sealed record Preference(bool Remember,string Account,string? Password);
 private static string PreferencePath=>Path.Combine(Path.GetDirectoryName(FilePath)!,"remember.bin");
 internal static Preference LoadPreference(string? path=null){try{return JsonSerializer.Deserialize<Preference>(Transform(File.ReadAllBytes(path??PreferencePath),false))??new(false,"",null);}catch{var saved=path is null?Load():null;return new(saved?.Password is not null,saved?.Account??"",saved?.Password);}}
 internal static void WritePreference(bool remember,string account,string password,string? path=null){path??=PreferencePath;Directory.CreateDirectory(Path.GetDirectoryName(path)!);var value=new Preference(remember,remember?account:"",remember?password:null);File.WriteAllBytes(path+".tmp",Transform(JsonSerializer.SerializeToUtf8Bytes(value),true));File.Move(path+".tmp",path,true);}
 [StructLayout(LayoutKind.Sequential)]private struct Blob{public int Length;public IntPtr Data;}
 [DllImport("crypt32.dll",SetLastError=true)]private static extern bool CryptProtectData(ref Blob input,string? description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
 [DllImport("crypt32.dll",SetLastError=true)]private static extern bool CryptUnprotectData(ref Blob input,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
 [DllImport("kernel32.dll")]private static extern IntPtr LocalFree(IntPtr pointer);
 private static byte[] Transform(byte[] bytes,bool protect){var input=new Blob{Length=bytes.Length,Data=Marshal.AllocHGlobal(bytes.Length)};Blob output=default;try{Marshal.Copy(bytes,0,input.Data,bytes.Length);var ok=protect?CryptProtectData(ref input,null,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output):CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);if(!ok)throw new CryptographicException();var result=new byte[output.Length];Marshal.Copy(output.Data,result,0,result.Length);return result;}finally{Marshal.FreeHGlobal(input.Data);if(output.Data!=IntPtr.Zero)LocalFree(output.Data);}}
 internal static Entry? Load(){try{return JsonSerializer.Deserialize<Entry>(Transform(File.ReadAllBytes(FilePath),false));}catch{return null;}}
 internal static void Save(string account,string password,bool remember){var salt=RandomNumberGenerator.GetBytes(16);var hash=Rfc2898DeriveBytes.Pbkdf2(password,salt,210000,HashAlgorithmName.SHA256,32);var data=new Entry(account,Convert.ToHexString(salt),Convert.ToHexString(hash),remember?password:null);Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);File.WriteAllBytes(FilePath+".tmp",Transform(JsonSerializer.SerializeToUtf8Bytes(data),true));File.Move(FilePath+".tmp",FilePath,true);}
 internal static bool Matches(string account,string password){try{var e=Load();return e is not null&&e.Account==account&&CryptographicOperations.FixedTimeEquals(Convert.FromHexString(e.Hash),Rfc2898DeriveBytes.Pbkdf2(password,Convert.FromHexString(e.Salt),210000,HashAlgorithmName.SHA256,32));}catch{return false;}}
 internal static void ForgetPassword(){var e=Load();if(e is null)return;Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);File.WriteAllBytes(FilePath,Transform(JsonSerializer.SerializeToUtf8Bytes(e with{Password=null}),true));}
}
