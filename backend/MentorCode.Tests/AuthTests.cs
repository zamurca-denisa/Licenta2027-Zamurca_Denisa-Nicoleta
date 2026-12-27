using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MentorCode.Api.Data;
using MentorCode.Api.Endpoints;
using MentorCode.Api.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MentorCode.Tests;

public partial class AuthTests : IAsyncLifetime
{
    private readonly string connection = new NpgsqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable))
    { Database = $"mentorcode_auth_{Guid.NewGuid():N}", Pooling = false }.ConnectionString;
    private readonly CookieContainer cookies = new();
    private readonly Uri origin = new("https://localhost");
    private readonly string password = Guid.NewGuid().ToString("N") + "aA1!";
    private const string Email = "student@example.test";
    private WebApplication app = null!;
    private HttpClient client = null!;
    private string token = "";

    private MentorCodeDbContext Open() => new(new DbContextOptionsBuilder<MentorCodeDbContext>().UseNpgsql(connection).Options);

    public async Task InitializeAsync()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<MentorCodeDbContext>(o => o.UseNpgsql(connection));
        builder.Services.AddStudentAuthentication();
        builder.Services.AddEducationServices();
        app = builder.Build();
        app.UseStudentAuthentication();
        app.MapAuthEndpoints();
        app.MapEducationEndpoints();
        await app.StartAsync();
        client = app.GetTestClient();
        client.BaseAddress = origin;
        await RefreshToken();
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await app.DisposeAsync();
        await using var db = Open();
        await db.Database.EnsureDeletedAsync();
    }

    private async Task<HttpResponseMessage> Send(string route, HttpMethod method, object? body = null)
    {
        using var request = new HttpRequestMessage(method, route.StartsWith('/') ? route : "/api/auth/" + route);
        var cookieHeader = cookies.GetCookieHeader(origin);
        if (cookieHeader.Length > 0) request.Headers.Add("Cookie", cookieHeader);
        if (token.Length > 0) request.Headers.Add("X-CSRF-TOKEN", token);
        if (body != null) request.Content = JsonContent.Create(body);
        var response = await client.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
            foreach (var value in values) cookies.SetCookies(origin, value);
        return response;
    }

    private async Task RefreshToken()
    {
        using var response = await Send("csrf", HttpMethod.Get);
        token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    private Task<HttpResponseMessage> Register(string? secret = null) => Send("register", HttpMethod.Post,
        new { firstName = " Ana ", lastName = "Test", email = Email.ToUpperInvariant(), password = secret ?? password });

    private Task<HttpResponseMessage> Login(string secret) => Send("login", HttpMethod.Post, new { email = Email, password = secret });

    [PostgresFact]
    public async Task RegisterLoginProfileAndLogout()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("me", HttpMethod.Get)).StatusCode);
        var created = await Register();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var profile = await created.Content.ReadFromJsonAsync<Student>();
        await using var db = Open();
        var account = await db.Users.SingleAsync();
        Assert.Equal(profile!.Id, account.StudentId);
        Assert.Equal(Email, profile.Email);
        Assert.False(string.IsNullOrEmpty(account.PasswordHash));
        Assert.NotEqual(password, account.PasswordHash);
        Assert.Equal(HttpStatusCode.Conflict, (await Register()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Login(password)).StatusCode);
        var me = await Send("me", HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var json = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(profile.Id, json.GetProperty("id").GetInt32());
        Assert.False(json.TryGetProperty("passwordHash", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("logout", HttpMethod.Post)).StatusCode);
        await RefreshToken();
        Assert.Equal(HttpStatusCode.NoContent, (await Send("logout", HttpMethod.Post)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("me", HttpMethod.Get)).StatusCode);
    }

    [PostgresFact]
    public async Task RejectsInvalidPasswordMissingCsrfAndExistingUnclaimedProfile()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Register("x")).StatusCode);
        token = "";
        Assert.Equal(HttpStatusCode.BadRequest, (await Register()).StatusCode);
        await using var db = Open();
        Assert.Empty(db.Students);
        db.Students.Add(new Student { Email = Email, FirstName = "Existing" });
        await db.SaveChangesAsync();
        await RefreshToken();
        Assert.Equal(HttpStatusCode.Conflict, (await Register()).StatusCode);
        Assert.Empty(db.Users);
        Assert.Equal("Existing", (await db.Students.SingleAsync()).FirstName);
    }

    [PostgresFact]
    public async Task AccountInsertFailureRollsBackNewProfile()
    {
        await using var db = Open();
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "AspNetUsers" ADD CONSTRAINT reject_test_account CHECK ("StudentId" < 0)
            """);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => Register());
        Assert.Equal("reject_test_account", Assert.IsType<PostgresException>(exception.InnerException).ConstraintName);
        Assert.False(await db.Students.AnyAsync());
        Assert.False(await db.Users.AnyAsync());
    }

    [PostgresFact]
    public async Task RepeatedFailuresLockTheAccount()
    {
        Assert.Equal(HttpStatusCode.Created, (await Register()).StatusCode);
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(password)).StatusCode);
        await using var db = Open();
        Assert.True((await db.Users.SingleAsync()).LockoutEnd > DateTimeOffset.UtcNow);
    }
}
