using Microsoft.EntityFrameworkCore;
using MentorCode.Api.Data;
using MentorCode.Api.Services.StudentModel;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;
using MentorCode.Api.Services.CodeExecution;
using MentorCode.Api.Services.CodeEvaluation;
using MentorCode.Api.Endpoints;
using MentorCode.Api.Models;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Configurarea conexiunii cu baza de date
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string is missing.");

// Configurarea Entity Framework Core
builder.Services.AddDbContext<MentorCodeDbContext>(
    options =>
    {
        options.UseNpgsql(connectionString);
    });

builder.Services.AddEducationServices();
builder.Services.AddSingleton<ICodeExecutor, DockerCodeExecutor>();
builder.Services.AddOptions<EvaluationOptions>().BindConfiguration("CodeEvaluation")
    .Validate(o => o.MaxTestCases is >= 1 and <= 128, "MaxTestCases must be between 1 and 128.")
    .ValidateOnStart();
builder.Services.AddScoped<ICodeEvaluator, CodeEvaluator>();
builder.Services.AddScoped<SubmissionEvaluationService>();
var automatic = builder.Configuration.GetSection("AutomaticEvaluation");
builder.Services.AddOptions<AutomaticEvaluationOptions>().Bind(automatic)
    .Validate(o => o.Capacity > 0, "AutomaticEvaluation capacity must be positive.").ValidateOnStart();
if (automatic.GetValue<bool>("Enabled"))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Automatic evaluation requires the Development environment.");
    builder.Services.AddHostedService<EvaluationWorker>();
}

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<EvidenceType>());
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<MisconceptionState>());
});

builder.Services.AddProblemDetails();
builder.Services.AddStudentAuthentication();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();
if (args.FirstOrDefault() == "evaluate")
{
    if (args.Length != 2 || !int.TryParse(args[1], out var id) || id <= 0)
    {
        Console.Error.WriteLine("Usage: evaluate <submissionId>");
        Environment.ExitCode = 2;
        return;
    }
    using var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
    using var scope = app.Services.CreateScope();
    try
    {
        var result = await scope.ServiceProvider.GetRequiredService<SubmissionEvaluationService>()
            .EvaluateAsync(id, cancellation.Token);
        if (result.Status == ServiceStatus.Success) Console.WriteLine($"Saved evaluation {result.Value}.");
        else { Console.Error.WriteLine(result.Error); Environment.ExitCode = 1; }
    }
    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { Environment.ExitCode = 130; }
    return;
}
if (args.FirstOrDefault() == "admin")
{
    Environment.ExitCode = await AdminCommand.RunAsync(args, app.Services);
    return;
}
app.UseExceptionHandler();
app.UseStudentAuthentication();

// Endpoint principal
app.MapGet("/", () => new
{
    message = "Welcome to MentorCode API"
}).AllowAnonymous();

// Verificarea functionarii backend-ului
app.MapGet("/health", () => new
{
    status = "ok"
}).AllowAnonymous();

// Verificarea conexiunii cu baza de date
if (app.Environment.IsDevelopment())
{
    app.MapGet("/health/database",
        async (MentorCodeDbContext db) =>
        {
            bool connected =
                await db.Database.CanConnectAsync();

            if (connected)
            {
                return Results.Ok(new
                {
                    status = "connected"
                });
            }

            return Results.StatusCode(503);
        }).RequireAuthorization(StudentAccess.AdminPolicy);
}

// Inregistrarea endpoint-urilor API
app.MapEducationEndpoints();
app.MapAuthEndpoints();

// Pornirea aplicatiei
app.Run();
