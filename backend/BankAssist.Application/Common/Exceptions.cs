namespace BankAssist.Application.Common;

/// <summary>404. Also used when a record exists but belongs to someone else, so its existence is not revealed.</summary>
public sealed class NotFoundException(string what) : Exception($"{what} was not found.");

/// <summary>409. The request is valid but clashes with current data.</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>401. Credentials or refresh token were not accepted.</summary>
public sealed class AuthenticationFailedException(string message) : Exception(message);

/// <summary>400. Field errors found outside FluentValidation, such as password rules or file content.</summary>
public sealed class InvalidInputException(IDictionary<string, string[]> errors) : Exception("One or more fields are invalid.")
{
    public InvalidInputException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] }) { }

    public IDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>502. A service we depend on, such as Bedrock, did not give a usable answer.</summary>
public sealed class ExternalServiceException(string message, Exception? inner = null) : Exception(message, inner);
