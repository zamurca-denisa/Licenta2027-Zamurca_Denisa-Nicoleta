using Microsoft.EntityFrameworkCore;
using MentorCode.Api.Data;
using MentorCode.Api.Services.StudentModel;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;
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

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<EvidenceType>());
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<MisconceptionState>());
});

builder.Services.AddProblemDetails();
builder.Services.AddStudentAuthentication();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();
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
