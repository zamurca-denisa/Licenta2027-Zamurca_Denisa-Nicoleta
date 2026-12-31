using MentorCode.Api.Data;
using MentorCode.Api.Models;
using MentorCode.Api.Services.CodeEvaluation;
using MentorCode.Api.Services.CodeExecution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MentorCode.Tests;

public class CodeEvaluationTests
{
    private sealed class Stub(params (ExecutionStatus Status, string Output)[] responses) : ICodeExecutor
    {
        public List<ExecutionRequest> Calls { get; } = [];
        public Task<ExecutionResult> ExecuteAsync(ExecutionRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = responses[Calls.Count];
            Calls.Add(request);
            return Task.FromResult(new ExecutionResult(response.Status, response.Output, "diagnostic", null, TimeSpan.FromMilliseconds(1)));
        }
    }

    internal static async Task SeedAsync(MentorCodeDbContext db, string language = "Python")
    {
        db.Problems.AddRange(new Problem { Id = 1 }, new Problem { Id = 2 });
        db.Students.Add(new Student { Id = 1 });
        db.Submissions.Add(new Submission { Id = 1, ProblemId = 1, StudentId = 1,
            Language = language, Code = "print(int(input()) * 2)" });
        db.ProblemTestCases.AddRange(
            new() { Id = 3, ProblemId = 1, Input = "4\n", ExpectedOutput = "8" },
            new() { Id = 1, ProblemId = 1, Input = "2\n", ExpectedOutput = "4\r\n", IsSample = true },
            new() { Id = 2, ProblemId = 2, ExpectedOutput = "unrelated" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    internal static CodeEvaluator Evaluator(MentorCodeDbContext db, ICodeExecutor executor, int limit = 16) =>
        new(new(db), new(db), executor, Options.Create(new EvaluationOptions { MaxTestCases = limit }));

    [Theory]
    [InlineData("", "\n", true)]
    [InlineData("a\rb\r\n", "a\nb", true)]
    [InlineData("a\n\n", "a\n", true)]
    [InlineData("a\n\n", "a", false)]
    [InlineData(" 1", "1", false)]
    [InlineData("1 \n", "1\n", false)]
    [InlineData("1\t2", "1 2", false)]
    public void ComparesOnlyLineEndingsAndOneFinalNewline(string a, string b, bool matches)
    {
        Assert.Equal(matches, CodeEvaluator.OutputsMatch(a, b));
        Assert.Equal(matches, CodeEvaluator.OutputsMatch(b, a));
    }

    [Theory]
    [InlineData(ExecutionStatus.Succeeded, "4", TestVerdict.Accepted)]
    [InlineData(ExecutionStatus.Succeeded, "wrong", TestVerdict.WrongAnswer)]
    [InlineData(ExecutionStatus.RuntimeError, "", TestVerdict.RuntimeError)]
    [InlineData(ExecutionStatus.TimedOut, "", TestVerdict.TimeLimitExceeded)]
    [InlineData(ExecutionStatus.OutputLimitExceeded, "", TestVerdict.OutputLimitExceeded)]
    public async Task GradesEveryCaseInIdOrder(ExecutionStatus status, string output, TestVerdict first)
    {
        using var db = TestDatabase.Create();
        await SeedAsync(db);
        var executor = new Stub((status, output), (ExecutionStatus.Succeeded, "8\n"));
        var result = await Evaluator(db, executor).EvaluateAsync(1);
        Assert.Equal(new[] { "2\n", "4\n" }, executor.Calls.Select(c => c.StandardInput));
        Assert.Equal(new[] { 1, 3 }, result.Tests.Select(t => t.TestCaseId));
        Assert.Equal(new[] { first, TestVerdict.Accepted }, result.Tests.Select(t => t.Verdict));
        bool passed = first == TestVerdict.Accepted;
        Assert.Equal(passed ? EvaluationStatus.Accepted : EvaluationStatus.Failed, result.Status);
        Assert.Equal((2, passed ? 2 : 1, passed ? 0 : 1, 0), (result.Total, result.Passed, result.Failed, result.Unexecuted));
        Assert.Equal("Pending", (await db.Submissions.SingleAsync()).Status);
    }

    [Fact]
    public async Task OutageStopsFurtherRunsWithoutBlamingStudent()
    {
        using var db = TestDatabase.Create();
        await SeedAsync(db);
        var executor = new Stub((ExecutionStatus.Unavailable, ""));
        var result = await Evaluator(db, executor).EvaluateAsync(1);
        Assert.Single(executor.Calls);
        Assert.Equal(EvaluationStatus.ExecutorUnavailable, result.Status);
        Assert.Equal(new[] { TestVerdict.ExecutorUnavailable, TestVerdict.NotExecuted }, result.Tests.Select(t => t.Verdict));
        Assert.Equal((0, 0, 2), (result.Passed, result.Failed, result.Unexecuted));
    }

    [Fact]
    public async Task InvalidOrEmptyEvaluationsNeverRunCode()
    {
        using var db = TestDatabase.Create();
        await SeedAsync(db, "Java");
        var executor = new Stub();
        var evaluator = Evaluator(db, executor);
        Assert.Equal(EvaluationStatus.SubmissionNotFound, (await evaluator.EvaluateAsync(9)).Status);
        var unsupported = await evaluator.EvaluateAsync(1);
        Assert.Equal((EvaluationStatus.UnsupportedLanguage, 2), (unsupported.Status, unsupported.Unexecuted));
        var exceeded = await Evaluator(db, executor, 1).EvaluateAsync(1);
        Assert.Equal((EvaluationStatus.TestCaseLimitExceeded, 2), (exceeded.Status, exceeded.Unexecuted));
        var submission = await db.Submissions.SingleAsync();
        submission.Language = "Python";
        submission.Code = new string('é', 32769);
        await db.SaveChangesAsync();
        Assert.Equal(EvaluationStatus.SourceTooLarge, (await evaluator.EvaluateAsync(1)).Status);
        db.ProblemTestCases.RemoveRange(db.ProblemTestCases.Where(t => t.ProblemId == 1));
        await db.SaveChangesAsync();
        Assert.Equal(EvaluationStatus.NoTestCases, (await evaluator.EvaluateAsync(1)).Status);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => evaluator.EvaluateAsync(1, new CancellationToken(true)));
        Assert.Empty(executor.Calls);
    }

    [DockerTheory]
    [InlineData("print(int(input()) * 2)", EvaluationStatus.Accepted, 2)]
    [InlineData("print(4)", EvaluationStatus.Failed, 1)]
    public async Task RealPythonEvaluatesSampleAndHiddenCase(string code, EvaluationStatus status, int passed)
    {
        using var db = TestDatabase.Create();
        await SeedAsync(db);
        (await db.Submissions.SingleAsync()).Code = code;
        await db.SaveChangesAsync();
        var result = await Evaluator(db, new DockerCodeExecutor()).EvaluateAsync(1);
        Assert.Equal((status, passed, 2), (result.Status, result.Passed, result.Total));
    }
}

public partial class AuthTests
{
    [PostgresFact]
    public async Task EvaluatorReadsPostgresCasesAndLeavesStoredSubmissionUnchanged()
    {
        await using var db = Open();
        await CodeEvaluationTests.SeedAsync(db);
        var result = await CodeEvaluationTests.Evaluator(db, new DockerCodeExecutor(), limit: 1).EvaluateAsync(1);
        Assert.Equal((EvaluationStatus.TestCaseLimitExceeded, 2), (result.Status, result.Unexecuted));
        Assert.Equal("Pending", (await db.Submissions.AsNoTracking().SingleAsync()).Status);
    }
}
