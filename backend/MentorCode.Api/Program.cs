using MentorCode.Api.Services.StudentModel;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<EvidenceService>();
builder.Services.AddScoped<MisconceptionStateService>();
builder.Services.AddScoped<MisconceptionTrackingService>();

var app = builder.Build();

app.MapGet("/", () => new
{
    message = "Welcome to MentorCode API"
});

app.MapGet("/health", () => new
{
    status = "ok"
});

app.Run();