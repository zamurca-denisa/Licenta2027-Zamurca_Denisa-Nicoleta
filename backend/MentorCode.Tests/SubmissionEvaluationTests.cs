using System.Net;
using System.Net.Http.Json;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;
using MentorCode.Api.Services.CodeEvaluation;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Tests;

public partial class AuthTests
{
    private sealed class DelegateEvaluator(Func<int, CancellationToken, Task<EvaluationResult>> run) : ICodeEvaluator
    {
        public Task<EvaluationResult> EvaluateAsync(int id, CancellationToken token) => run(id, token);
    }

    private static DelegateEvaluator Attempt(EvaluationStatus status) => new((id, _) =>
        Task.FromResult(new EvaluationResult(id, 1, status, 2, [
            new(1, true, TestVerdict.Accepted, TimeSpan.FromMilliseconds(20)),
            new(3, false, status switch
            {
                EvaluationStatus.Accepted => TestVerdict.Accepted,
                EvaluationStatus.ExecutorUnavailable => TestVerdict.ExecutorUnavailable,
                _ => TestVerdict.WrongAnswer
            }, TimeSpan.FromMilliseconds(30))], TimeSpan.FromMilliseconds(55))));

    [PostgresFact]
    public async Task PersistsAttemptsAndKeepsHistoricalCaseSnapshots()
    {
        await using var db = Open();
        await CodeEvaluationTests.SeedAsync(db);
        var repo = new SubmissionEvaluationRepository(db);
        foreach (var status in new[] { EvaluationStatus.Failed, EvaluationStatus.Accepted, EvaluationStatus.ExecutorUnavailable })
        {
            var service = new SubmissionEvaluationService(repo, Attempt(status));
            Assert.Equal(ServiceStatus.Success, (await service.EvaluateAsync(1)).Status);
            var latest = await repo.LatestAsync(1, default);
            Assert.Equal(status.ToString(), latest!.Status);
            Assert.Equal(2, latest.Total);
            Assert.Equal(status == EvaluationStatus.Accepted ? 2 : 1, latest.Passed);
            Assert.Equal(status == EvaluationStatus.Failed ? 1 : 0, latest.Failed);
            Assert.Equal(status == EvaluationStatus.ExecutorUnavailable ? 1 : 0, latest.Unexecuted);
            Assert.Equal(status == EvaluationStatus.Failed ? "Failed" : "Accepted",
                (await db.Submissions.AsNoTracking().SingleAsync()).Status);
        }
        await db.ProblemTestCases.ExecuteUpdateAsync(b => b.SetProperty(t => t.IsSample, true));
        await db.ProblemTestCases.ExecuteDeleteAsync();
        Assert.Equal(3, await db.SubmissionEvaluations.CountAsync());
        Assert.Equal(3, await db.SubmissionTestResults.CountAsync(t => t.TestCaseId == 3 && !t.IsSample));
        Assert.Equal(6, await db.SubmissionTestResults.CountAsync());
    }

    [PostgresFact]
    public async Task ConcurrentCallIsRejectedAndCancellationAllowsRetry()
    {
        await using var db = Open();
        await CodeEvaluationTests.SeedAsync(db);
        await using var other = Open();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = new DelegateEvaluator(async (_, token) =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException();
        });
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var active = new SubmissionEvaluationService(new(db), waiting).EvaluateAsync(1, cancel.Token);
        await entered.Task.WaitAsync(cancel.Token);
        var retry = new SubmissionEvaluationService(new(other), Attempt(EvaluationStatus.Accepted));
        try { Assert.Equal(ServiceStatus.Conflict, (await retry.EvaluateAsync(1)).Status); }
        finally { cancel.Cancel(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => active);
        Assert.False(await other.SubmissionEvaluations.AnyAsync());
        Assert.Equal("Pending", (await other.Submissions.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(ServiceStatus.Success, (await retry.EvaluateAsync(1)).Status);
    }

    [PostgresFact]
    public async Task FailedDetailInsertRollsBackSummaryAndSubmissionUpdate()
    {
        await using var db = Open();
        await CodeEvaluationTests.SeedAsync(db);
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "SubmissionTestResults" ADD CONSTRAINT reject_test_detail CHECK ("TestCaseId" <> 3)
            """);
        var service = new SubmissionEvaluationService(new(db), Attempt(EvaluationStatus.Accepted));
        await Assert.ThrowsAsync<DbUpdateException>(() => service.EvaluateAsync(1));
        Assert.False(await db.SubmissionEvaluations.AnyAsync());
        Assert.False(await db.SubmissionTestResults.AnyAsync());
        Assert.Equal("Pending", (await db.Submissions.AsNoTracking().SingleAsync()).Status);
        await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "SubmissionTestResults" DROP CONSTRAINT reject_test_detail""");
        Assert.Equal(ServiceStatus.Success, (await service.EvaluateAsync(1)).Status);
    }

    [PostgresFact]
    public async Task LatestEvaluationEndpointChecksOwnerAndLimitsResponseFields()
    {
        const string route = "/api/submissions/1/evaluation";
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route, HttpMethod.Get)).StatusCode);
        var owner = (await (await Register()).Content.ReadFromJsonAsync<Student>())!;
        await using var db = Open();
        db.Problems.Add(new Problem { Id = 1 });
        db.Students.Add(new Student { Id = 7, Email = "other@example.test" });
        db.Submissions.AddRange(new Submission { Id = 1, ProblemId = 1, StudentId = owner.Id },
            new Submission { Id = 2, ProblemId = 1, StudentId = 7 });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await Login(password)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(route, HttpMethod.Get)).StatusCode);
        var service = new SubmissionEvaluationService(new(db), Attempt(EvaluationStatus.Accepted));
        await service.EvaluateAsync(1);
        await service.EvaluateAsync(2);
        var response = await Send(route, HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var hidden = json.GetProperty("tests")[1];
        Assert.False(hidden.GetProperty("isSample").GetBoolean());
        Assert.Equal(new[] { "duration", "isSample", "testCaseId", "verdict" },
            hidden.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        await Expect("submissions/2/evaluation", HttpMethod.Get, HttpStatusCode.NotFound);
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "grant", owner.Id.ToString()], app.Services));
        await Expect("submissions/2/evaluation", HttpMethod.Get, HttpStatusCode.OK);
    }
}
