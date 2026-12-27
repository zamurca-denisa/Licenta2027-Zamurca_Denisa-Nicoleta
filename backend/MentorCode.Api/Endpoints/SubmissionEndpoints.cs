using MentorCode.Api.DTOs;
using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public static class SubmissionEndpoints
{
    public static void MapSubmissionEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapPost("/submissions", async (CreateSubmissionRequest request, SubmissionService service, StudentAccess access) =>
        {
            var session = await access.CurrentAsync();
            if (session == null || !session.CanSubmitFor(request.StudentId)) return Results.Forbid();
            if (!session.IsAdministrator)
            {
                request.StudentId = session.StudentId;
            }
            var result = await service.CreateAsync(request);
            return result.Value is { } submission
                ? Results.Created($"/api/submissions/{submission.Id}", submission)
                : result.ToHttpResult();
        });

        api.MapGet("/submissions/{id:int}", async (int id, SubmissionService service) =>
            (await service.GetByIdAsync(id)).ToHttpResult()).ForOwner(StudentResource.Submission, "id");

        api.MapGet("/students/{id:int}/submissions", async (int id, SubmissionService service) =>
            (await service.GetHistoryAsync(studentId: id, problemId: null)).ToHttpResult()).ForOwner(StudentResource.Profile, "id");

        api.MapGet("/problems/{id:int}/submissions", async (int id, SubmissionService service, StudentAccess access) =>
        {
            var session = await access.CurrentAsync();
            if (session == null) return Results.Forbid();
            return (await service.GetHistoryAsync(session.IsAdministrator ? null : session.StudentId, id)).ToHttpResult();
        });

        api.MapGet("/students/{studentId:int}/problems/{problemId:int}/submissions",
            async (int studentId, int problemId, SubmissionService service) =>
                (await service.GetHistoryAsync(studentId, problemId)).ToHttpResult()).ForOwner(StudentResource.Profile, "studentId");
    }
}
