using MentorCode.Api.Data;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace MentorCode.Api.Endpoints;

public static class AuthEndpoints
{
    public static void AddStudentAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddIdentityCore<StudentAccount>(o =>
        {
            o.Password.RequiredLength = 12;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<MentorCodeDbContext>().AddSignInManager();
        services.AddHttpContextAccessor();
        services.AddScoped<StudentAccess>();
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = options.DefaultPolicy;
            options.AddPolicy(StudentAccess.AdminPolicy, policy => policy.RequireAuthenticatedUser()
                .RequireAssertion(async context => context.Resource is HttpContext http &&
                    (await http.RequestServices.GetRequiredService<StudentAccess>().CurrentAsync())?.IsAdministrator == true));
        });
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "__Host-MentorCode";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.Path = "/";
            o.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            o.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-CSRF-TOKEN";
            o.Cookie.Name = "__Host-MentorCode-CSRF";
            o.Cookie.Path = "/";
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        });
        services.AddScoped<AccountService>();
    }

    public static void UseStudentAuthentication(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            if (context.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(method)
                && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
            {
                if (!context.Request.IsHttps || !await context.RequestServices.GetRequiredService<IAntiforgery>()
                    .IsRequestValidAsync(context))
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
            }
            await next();
        });
    }

    public static void MapAuthEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapGet("/csrf", (HttpContext context, IAntiforgery csrf) =>
            context.Request.IsHttps ? Results.Ok(new { token = csrf.GetAndStoreTokens(context).RequestToken })
                : Results.BadRequest()).AllowAnonymous();
        auth.MapPost("/register", async (RegisterRequest request, AccountService accounts) =>
        {
            var result = await accounts.RegisterAsync(request);
            return result.Value is { } student ? Results.Created($"/api/students/{student.Id}", student) : result.ToHttpResult();
        }).AllowAnonymous();
        auth.MapPost("/login", async (LoginRequest request, AccountService accounts) =>
            await accounts.LoginAsync(request) ? Results.NoContent() : Results.Unauthorized()).AllowAnonymous();
        auth.MapPost("/logout", async (SignInManager<StudentAccount> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();
        auth.MapGet("/me", async (HttpContext context, AccountService accounts) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return await accounts.ProfileAsync(context.User) is { } student ? Results.Ok(student) : Results.Unauthorized();
        }).RequireAuthorization();
    }
}
