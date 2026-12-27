using MentorCode.Api.DTOs;
using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public static class ProblemEndpoints
{
    public static void MapProblemEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/problems").RequireAuthorization();

        group.MapGet("/", async (string? difficulty, string? concept, ProblemService service) =>
            (await service.GetAllAsync(difficulty, concept)).ToHttpResult());

        group.MapGet("/{id:int}", async (int id, ProblemService service) =>
            (await service.GetByIdAsync(id)).ToHttpResult());

        group.MapPost("/", async (ProblemRequest request, ProblemService service) =>
        {
            var result = await service.CreateAsync(request);
            return result.Value is { } problem
                ? Results.Created($"/api/problems/{problem.Id}", problem)
                : result.ToHttpResult();
        }).RequireAuthorization(StudentAccess.AdminPolicy);

        group.MapPut("/{id:int}", async (int id, ProblemRequest request, ProblemService service) =>
            (await service.UpdateAsync(id, request)).ToHttpResult()).RequireAuthorization(StudentAccess.AdminPolicy);

        group.MapDelete("/{id:int}", async (int id, ProblemService service) =>
        {
            var result = await service.DeleteAsync(id);
            return result.Status == ServiceStatus.Success ? Results.NoContent() : result.ToHttpResult();
        }).RequireAuthorization(StudentAccess.AdminPolicy);
    }
}
