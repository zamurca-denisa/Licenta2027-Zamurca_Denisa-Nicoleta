using System.Net;
using System.Net.Http.Json;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using MentorCode.Api.Services.CodeEvaluation;
using MentorCode.Api.Services.CodeExecution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using MentorCode.Api.Data;
using MentorCode.Api.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace MentorCode.Tests;

public sealed class PostgresDockerFactAttribute : FactAttribute
{
    public PostgresDockerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MENTORCODE_TEST_DOCKER") != "1" ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable)))
            Skip = "Requires PostgreSQL and Docker integration tests.";
    }
}

public partial class AuthTests
{
    [PostgresDockerFact]
    public async Task HostedWorkerProcessesQueuedPostsWithRealPythonAndReportsUnsupportedLanguage()
    {
        var (_, request) = await EnableQueueAsync(4);
        await using var db = Open();
        db.ProblemTestCases.Add(new ProblemTestCase { ProblemId = 1, ExpectedOutput = "2", IsSample = false });
        await db.SaveChangesAsync();
        var replies = new[] { await Send("/api/submissions", HttpMethod.Post, request),
            await Send("/api/submissions", HttpMethod.Post, new { problemId = 1, code = "x", language = "Java" }),
            await Send("/api/submissions", HttpMethod.Post, new { problemId = 1, code = "#include <cstdio>\nint main(){puts(\"2\");}", language = "C++" }),
            await Send("/api/submissions", HttpMethod.Post, new { problemId = 1, code = "int main({", language = "C++" }) };
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.False(await db.SubmissionEvaluations.AnyAsync());

        var services = new ServiceCollection();
        services.AddDbContext<MentorCodeDbContext>(o => o.UseNpgsql(connection));
        services.AddOptions();
        services.AddScoped<SubmissionRepository>();
        services.AddScoped<ProblemTestCaseRepository>();
        services.AddScoped<SubmissionEvaluationRepository>();
        services.AddScoped<SubmissionEvaluationService>();
        services.AddScoped<ICodeEvaluator, CodeEvaluator>();
        services.AddSingleton<ICodeExecutor, DockerCodeExecutor>();
        await using var provider = services.BuildServiceProvider();
        using var worker = new EvaluationWorker(provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<EvaluationWorker>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        await worker.StartAsync(timeout.Token);
        try
        {
            while (await db.EvaluationJobs.CountAsync(j => j.State == JobState.Completed, timeout.Token) != 4)
                await Task.Delay(100, timeout.Token);
        }
        finally { await worker.StopAsync(CancellationToken.None); }
        Assert.Equal(new[] { EvaluationStatus.Accepted, EvaluationStatus.UnsupportedLanguage, EvaluationStatus.Accepted, EvaluationStatus.Failed },
            await db.SubmissionEvaluations.OrderBy(e => e.SubmissionId).Select(e => e.Status).ToArrayAsync());
        Assert.Equal(new[] { "Accepted", "Pending", "Accepted", "Failed" },
            await db.Submissions.OrderBy(s => s.Id).Select(s => s.Status).ToArrayAsync());
        Assert.All(await db.EvaluationJobs.ToListAsync(), job => Assert.Equal(1, job.Attempts));
        Assert.False((await db.SubmissionTestResults.FirstAsync()).IsSample);
        Assert.Equal(1, await db.SubmissionTestResults.CountAsync(t => t.Verdict == TestVerdict.CompilationError));
    }

    private async Task<(int Owner, object Request)> EnableQueueAsync(int capacity)
    {
        var options = app.Services.GetRequiredService<IOptions<AutomaticEvaluationOptions>>().Value;
        options.Enabled = true;
        options.Capacity = capacity;
        var student = (await (await Register()).Content.ReadFromJsonAsync<Student>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await Login(password)).StatusCode);
        await RefreshToken();
        await using var db = Open();
        db.Problems.Add(new Problem { Id = 1 });
        await db.SaveChangesAsync();
        return (student.Id, new { problemId = 1, code = "print(2)", language = "Python" });
    }

    [PostgresFact]
    public async Task EnqueueIsBoundedAcrossConcurrentPostsAndProgressIsPrivate()
    {
        var (owner, request) = await EnableQueueAsync(2);
        var replies = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Send("/api/submissions", HttpMethod.Post, request)));
        Assert.Equal(2, replies.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(3, replies.Count(r => r.StatusCode == HttpStatusCode.ServiceUnavailable));
        var mine = (await replies.First(r => r.StatusCode == HttpStatusCode.Created).Content.ReadFromJsonAsync<Submission>())!;
        Assert.Equal("Pending", mine.Status);
        await using var db = Open();
        Assert.Equal(2, await db.Submissions.CountAsync());
        Assert.Equal(2, await db.EvaluationJobs.CountAsync(j => j.State == JobState.Queued && j.Attempts == 0));
        var path = $"submissions/{mine.Id}/evaluation/progress";
        await Expect(path, HttpMethod.Get, HttpStatusCode.OK);
        await Send("logout", HttpMethod.Post);
        await Expect(path, HttpMethod.Get, HttpStatusCode.Unauthorized);
        await RefreshToken();
        const string other = "queue-other@example.test";
        var registration = await Send("register", HttpMethod.Post, new { firstName = "Other", lastName = "User", email = other, password });
        var peer = (await registration.Content.ReadFromJsonAsync<Student>())!;
        Assert.NotEqual(owner, peer.Id);
        await Send("login", HttpMethod.Post, new { email = other, password });
        await Expect(path, HttpMethod.Get, HttpStatusCode.NotFound);
        await AdminCommand.RunAsync(["admin", "grant", peer.Id.ToString()], app.Services);
        await Expect(path, HttpMethod.Get, HttpStatusCode.OK);
    }

    [PostgresFact]
    public async Task InterruptedJobIsRecoveredAndOnlyOneWorkerCanCommitIt()
    {
        var (_, request) = await EnableQueueAsync(1);
        var submitted = await Send("/api/submissions", HttpMethod.Post, request);
        var id = (await submitted.Content.ReadFromJsonAsync<Submission>())!.Id;
        await using var db = Open();
        await using var other = Open();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocked = new DelegateEvaluator(async (_, ct) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        });
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var first = new SubmissionEvaluationService(new(db), blocked).ProcessNextAsync(cancel.Token);
        await started.Task.WaitAsync(cancel.Token);
        var resumed = new SubmissionEvaluationService(new(other), Attempt(EvaluationStatus.ExecutorUnavailable));
        try { Assert.False(await resumed.ProcessNextAsync(default)); }
        finally { cancel.Cancel(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.False(await other.SubmissionEvaluations.AnyAsync());
        Assert.True(await resumed.ProcessNextAsync(default));
        Assert.False(await resumed.ProcessNextAsync(default));
        var job = await other.EvaluationJobs.AsNoTracking().SingleAsync();
        Assert.Equal((JobState.InfrastructureError, 2), (job.State, job.Attempts));
        Assert.Equal((await other.SubmissionEvaluations.SingleAsync()).Id, job.EvaluationId);
        Assert.Equal("Pending", (await other.Submissions.SingleAsync(s => s.Id == id)).Status);
    }

    [PostgresFact]
    public async Task ObsoleteAttemptCannotPublishAfterJobHasBeenReclaimed()
    {
        var (_, request) = await EnableQueueAsync(1);
        await Expect("submissions", HttpMethod.Post, HttpStatusCode.Created, request);
        await using var old = Open();
        await using var recovered = Open();
        var stale = new DelegateEvaluator(async (id, ct) =>
        {
            // Simulate the durable claim of a new owner after loss of the original session.
            await recovered.EvaluationJobs.Where(j => j.SubmissionId == id)
                .ExecuteUpdateAsync(b => b.SetProperty(j => j.Attempts, j => j.Attempts + 1), ct);
            return await Attempt(EvaluationStatus.Accepted).EvaluateAsync(id, ct);
        });
        var service = new SubmissionEvaluationService(new(old), stale);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.ProcessNextAsync(default));
        Assert.False(await recovered.SubmissionEvaluations.AnyAsync());
        Assert.Equal("Pending", (await recovered.Submissions.SingleAsync()).Status);
    }

    [PostgresFact]
    public async Task FinalWriteFailureKeepsJobRecoverableAndStopsAtAttemptLimit()
    {
        var (_, request) = await EnableQueueAsync(1);
        await Expect("submissions", HttpMethod.Post, HttpStatusCode.Created, request);
        await using var db = Open();
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "EvaluationJobs" ADD CONSTRAINT reject_completion CHECK ("EvaluationId" IS NULL)
            """);
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            await using var worker = Open();
            var service = new SubmissionEvaluationService(new(worker), Attempt(EvaluationStatus.Accepted));
            await Assert.ThrowsAsync<DbUpdateException>(() => service.ProcessNextAsync(default));
            Assert.False(await db.SubmissionEvaluations.AnyAsync());
            Assert.False(await db.SubmissionTestResults.AnyAsync());
            Assert.Equal("Pending", (await db.Submissions.AsNoTracking().SingleAsync()).Status);
        }
        var final = new SubmissionEvaluationService(new(db), Attempt(EvaluationStatus.Accepted));
        Assert.True(await final.ProcessNextAsync(default));
        Assert.False(await final.ProcessNextAsync(default));
        var job = await db.EvaluationJobs.AsNoTracking().SingleAsync();
        Assert.Equal((JobState.InfrastructureError, 3), (job.State, job.Attempts));
    }

    [PostgresFact]
    public async Task SubmissionAndJobRollbackTogetherAndLegacySubmissionsStayUnqueued()
    {
        var (owner, request) = await EnableQueueAsync(1);
        await using var db = Open();
        db.Submissions.Add(new Submission { StudentId = owner, ProblemId = 1 });
        await db.SaveChangesAsync();
        var service = new SubmissionEvaluationService(new(db), Attempt(EvaluationStatus.Accepted));
        Assert.False(await service.ProcessNextAsync(default));
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "EvaluationJobs" ADD CONSTRAINT reject_enqueue CHECK ("Attempts" > 0)
            """);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => Send("/api/submissions", HttpMethod.Post, request));
        Assert.Equal("reject_enqueue", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        Assert.Equal(1, await db.Submissions.CountAsync());
        Assert.False(await db.EvaluationJobs.AnyAsync());
    }
}
