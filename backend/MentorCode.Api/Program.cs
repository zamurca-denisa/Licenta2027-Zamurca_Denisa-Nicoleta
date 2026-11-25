var builder = WebApplication.CreateBuilder(args);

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