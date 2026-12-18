namespace BankAssist.Api.Infrastructure;

public static class Policies
{
    public const string Customer = "CustomerOnly";
    public const string Staff = "StaffOnly";
    public const string Admin = "AdminOnly";
}

public static class RateLimits
{
    public const string Login = "login";
    public const string Session = "session";
    public const string Ai = "ai";
}
