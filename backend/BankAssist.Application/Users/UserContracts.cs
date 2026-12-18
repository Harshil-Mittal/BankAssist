using BankAssist.Application.Common;
using FluentValidation;

namespace BankAssist.Application.Users;

public sealed record UserListItemDto(Guid Id, string FullName, string Email, string Role, bool IsActive, DateTime CreatedAt);
public sealed record UserQuery : PageQuery { public string? Search { get; init; } public string? Role { get; init; } }
public sealed record CreateStaffRequest(string FullName, string Email, string Password, string Role);
public sealed record SetUserActiveRequest(bool IsActive);

public interface IUserAdminService
{
    Task<PagedResult<UserListItemDto>> ListAsync(UserQuery query, CancellationToken ct);
    Task<UserListItemDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct);
    /// <summary>Deactivating also ends the user's sessions.</summary>
    Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct);
}

public sealed class UserQueryValidator : PageQueryValidator<UserQuery>
{
    public UserQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Role).Must(r => Roles.All.Contains(r)).When(x => !string.IsNullOrEmpty(x.Role))
            .WithMessage("Unknown role.");
    }
}

public sealed class CreateStaffRequestValidator : AbstractValidator<CreateStaffRequest>
{
    public CreateStaffRequestValidator()
    {
        RuleFor(x => x.FullName).PersonName();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Role).Must(r => r is Roles.Agent or Roles.Admin)
            .WithMessage("Staff must be an Agent or an Admin. Customers register themselves.");
    }
}
