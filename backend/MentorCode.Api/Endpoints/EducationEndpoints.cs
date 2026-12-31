using MentorCode.Api.Repositories;
using MentorCode.Api.Services;
using MentorCode.Api.Services.StudentModel;

namespace MentorCode.Api.Endpoints;

public static class EducationEndpoints
{
    public static void AddEducationServices(this IServiceCollection services)
    {
        // Serviciile pentru modelarea evolutiei studentului
        services.AddScoped<EvidenceService>();
        services.AddScoped<MisconceptionStateService>();
        services.AddScoped<MisconceptionTrackingService>();

        // Serviciile pentru studenti, probleme si solutii
        services.AddScoped<StudentRepository>();
        services.AddScoped<StudentService>();
        services.AddScoped<ProblemRepository>();
        services.AddScoped<ProblemService>();
        services.AddScoped<ProblemTestCaseService>();
        services.AddScoped<ProblemTestCaseRepository>();
        services.AddScoped<SubmissionRepository>();
        services.AddScoped<SubmissionEvaluationRepository>();
        services.AddScoped<SubmissionService>();
        services.AddScoped<MisconceptionRepository>();
        services.AddScoped<MisconceptionEvidenceRepository>();
        services.AddScoped<MisconceptionHistoryRepository>();
        services.AddScoped<MisconceptionService>();
        services.AddScoped<MisconceptionEvidenceService>();
        services.AddScoped<StatisticsService>();
        services.AddScoped<StatisticsRepository>();
    }

    public static void MapEducationEndpoints(this WebApplication app)
    {
        app.MapStudentEndpoints();
        app.MapProblemEndpoints();
        app.MapProblemTestCaseEndpoints();
        app.MapSubmissionEndpoints();
        app.MapMisconceptionEndpoints();
        app.MapStatisticsEndpoints();
    }
}
