namespace MentorCode.Api.Services;

public enum ServiceStatus
{
    Success,
    Invalid,
    NotFound,
    Conflict,
    Unavailable
}

public record ServiceResult<T>(ServiceStatus Status, T? Value = default, string? Error = null);
