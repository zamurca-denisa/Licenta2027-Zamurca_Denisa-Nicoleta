using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public enum StudentResource { Profile, Submission, Misconception }

public static class ResourceAccessExtensions
{
    public static RouteHandlerBuilder ForOwner(this RouteHandlerBuilder route, StudentResource resource, string parameter)
    {
        return route.RequireAuthorization().AddEndpointFilter(async (context, next) =>
        {
            var access = context.HttpContext.RequestServices.GetRequiredService<StudentAccess>();
            var session = await access.CurrentAsync();
            if (session == null) return Results.Forbid();
            if (session.IsAdministrator) return await next(context);
            if (!int.TryParse(context.HttpContext.Request.RouteValues[parameter]?.ToString(), out var id))
                return Results.NotFound();
            var owns = resource switch
            {
                StudentResource.Profile => id == session.StudentId,
                StudentResource.Submission => await access.OwnsSubmissionAsync(id, session.StudentId),
                StudentResource.Misconception => await access.OwnsMisconceptionAsync(id, session.StudentId),
                _ => false
            };
            return owns ? await next(context) : Results.NotFound();
        });
    }
}
