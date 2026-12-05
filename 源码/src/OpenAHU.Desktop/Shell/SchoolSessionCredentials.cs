namespace OpenAHU.Desktop.Shell;
// Credentials are handed over from this application's authenticated login and kept in memory only.
public static class SchoolSessionCredentials
{
 public static bool IsLocalTest => OpenAHU.Contracts.Local.LocalTestAccount.IsAccount(_username??"");
 private static string? _username,_password;
 public static void Set(string username,string password){_username=username;_password=password;}
 public static bool TryGet(out string username,out string password){username=_username??"";password=_password??"";return username.Length>0&&password.Length>0;}
 public static void Clear(){_username=null;_password=null;}
}
