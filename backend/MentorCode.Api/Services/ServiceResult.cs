namespace MentorCode.Api.Services;

public enum ServiceStatus
{
    Success,
    Invalid,
    NotFound,
    Conflict
}

public record ServiceResult<T>(ServiceStatus Status, T? Value = default, string? Error = null);
