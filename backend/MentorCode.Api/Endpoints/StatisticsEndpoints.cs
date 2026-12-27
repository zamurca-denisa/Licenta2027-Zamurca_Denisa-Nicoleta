using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public static class StatisticsEndpoints
{
    public static void MapStatisticsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/students/{studentId:int}/statistics", async (int studentId, StatisticsService service) =>
            (await service.GetStudentAsync(studentId)).ToHttpResult()).ForOwner(StudentResource.Profile, "studentId");
        app.MapGet("/api/misconceptions/{misconceptionId:int}/statistics", async (int misconceptionId, StatisticsService service) =>
            (await service.GetMisconceptionAsync(misconceptionId)).ToHttpResult()).ForOwner(StudentResource.Misconception, "misconceptionId");
    }
}
