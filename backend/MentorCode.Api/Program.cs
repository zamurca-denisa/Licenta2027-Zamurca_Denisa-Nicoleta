using Microsoft.EntityFrameworkCore;
using MentorCode.Api.Data;
using MentorCode.Api.Services.StudentModel;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;
using MentorCode.Api.Endpoints;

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

// Serviciile pentru modelarea evolutiei studentului
builder.Services.AddScoped<EvidenceService>();
builder.Services.AddScoped<MisconceptionStateService>();
builder.Services.AddScoped<MisconceptionTrackingService>();

// Serviciile pentru gestionarea studentilor
builder.Services.AddScoped<StudentRepository>();
builder.Services.AddScoped<StudentService>();

var app = builder.Build();

// Endpoint principal
app.MapGet("/", () => new
{
    message = "Welcome to MentorCode API"
});

// Verificarea functionarii backend-ului
app.MapGet("/health", () => new
{
    status = "ok"
});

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
        });
}

// Inregistrarea endpoint-urilor pentru studenti
app.MapStudentEndpoints();

// Pornirea aplicatiei
app.Run();