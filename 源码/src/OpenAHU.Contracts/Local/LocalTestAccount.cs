namespace OpenAHU.Contracts.Local;

// Public, deliberately fictional classroom fixture; never used for school authentication.
public static class LocalTestAccount
{
    public const string Account = "Y12345678";
    public const string StudentId = "test-Y12345678";
    public static bool IsAccount(string account) => string.Equals(account, Account, StringComparison.OrdinalIgnoreCase);
    public static bool Matches(string account, string password) => IsAccount(account) && password == "123456";
}
