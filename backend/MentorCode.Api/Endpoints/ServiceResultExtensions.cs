using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

internal static class ServiceResultExtensions
{
    internal static IResult ToHttpResult<T>(this ServiceResult<T> result)
    {
        var error = new { error = result.Error };
        return result.Status switch
        {
            ServiceStatus.Success => Results.Ok(result.Value),
            ServiceStatus.Invalid => Results.BadRequest(error),
            ServiceStatus.NotFound => Results.NotFound(error),
            ServiceStatus.Conflict => Results.Conflict(error),
            _ => Results.StatusCode(500)
        };
    }
}
