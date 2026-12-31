using MentorCode.Api.DTOs;
using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public static class ProblemTestCaseEndpoints
{
    public static void MapProblemTestCaseEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/problems/{problemId:int}/test-cases").RequireAuthorization();
        group.MapGet("", async (int problemId, StudentAccess access, ProblemTestCaseService service, HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "private, no-store";
            var session = await access.CurrentAsync();
            return session == null ? Results.Forbid() : (await service.ListAsync(problemId, session.IsAdministrator)).ToHttpResult();
        });
        group.MapPost("", async (int problemId, ProblemTestCaseRequest request, ProblemTestCaseService service) =>
        {
            var result = await service.SaveAsync(problemId, null, request);
            return result.Value is { } item ? Results.Created($"/api/problems/{problemId}/test-cases/{item.Id}", item)
                : result.ToHttpResult();
        }).RequireAuthorization(StudentAccess.AdminPolicy);
        group.MapPut("/{testCaseId:int}", async (int problemId, int testCaseId, ProblemTestCaseRequest request, ProblemTestCaseService service) =>
            (await service.SaveAsync(problemId, testCaseId, request)).ToHttpResult()).RequireAuthorization(StudentAccess.AdminPolicy);
        group.MapDelete("/{testCaseId:int}", async (int problemId, int testCaseId, ProblemTestCaseService service) =>
        {
            var result = await service.DeleteAsync(problemId, testCaseId);
            return result.Status == ServiceStatus.Success ? Results.NoContent() : result.ToHttpResult();
        }).RequireAuthorization(StudentAccess.AdminPolicy);
    }
}
