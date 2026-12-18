namespace BankAssist.Application.Common;

public static class Roles
{
    public const string Customer = "Customer";
    public const string Agent = "Agent";
    public const string Admin = "Admin";
    public static readonly string[] All = [Customer, Agent, Admin];
}
