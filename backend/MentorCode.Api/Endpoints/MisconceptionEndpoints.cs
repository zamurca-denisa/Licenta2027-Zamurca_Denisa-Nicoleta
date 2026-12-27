using MentorCode.Api.DTOs;
using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public static class MisconceptionEndpoints
{
    public static void MapMisconceptionEndpoints(this WebApplication app)
    {
        var misconceptions = app.MapGroup("/api/students/{studentId:int}/misconceptions");
        misconceptions.MapPost("", async (int studentId, CreateMisconceptionRequest request, MisconceptionService service) =>
        {
            var result = await service.CreateAsync(studentId, request);
            return result.Status == ServiceStatus.Success ? Results.Created((string?)null, result.Value) : result.ToHttpResult();
        }).RequireAuthorization(StudentAccess.AdminPolicy);
        misconceptions.MapGet("", async (int studentId, MisconceptionService service) =>
            (await service.GetForStudentAsync(studentId)).ToHttpResult()).ForOwner(StudentResource.Profile, "studentId");

        var evidence = app.MapGroup("/api/misconceptions/{misconceptionId:int}/evidence");
        evidence.MapPost("", async (int misconceptionId, CreateMisconceptionEvidenceRequest request, MisconceptionEvidenceService service) =>
        {
            var result = await service.CreateAsync(misconceptionId, request);
            return result.Status == ServiceStatus.Success ? Results.Created((string?)null, result.Value) : result.ToHttpResult();
        }).RequireAuthorization(StudentAccess.AdminPolicy);
        evidence.MapGet("", async (int misconceptionId, MisconceptionEvidenceService service) =>
            (await service.GetHistoryAsync(misconceptionId)).ToHttpResult()).ForOwner(StudentResource.Misconception, "misconceptionId");

        app.MapGet("/api/misconceptions/{misconceptionId:int}/history",
            async (int misconceptionId, MisconceptionEvidenceService service) =>
                (await service.GetTransitionHistoryAsync(misconceptionId)).ToHttpResult()).ForOwner(StudentResource.Misconception, "misconceptionId");
    }
}
