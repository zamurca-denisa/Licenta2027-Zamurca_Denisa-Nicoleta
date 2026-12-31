using System.Diagnostics;
using System.Text;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services.CodeExecution;
using Microsoft.Extensions.Options;

namespace MentorCode.Api.Services.CodeEvaluation;

public class CodeEvaluator(SubmissionRepository submissions, ProblemTestCaseRepository testCases,
    ICodeExecutor executor, IOptions<EvaluationOptions> options) : ICodeEvaluator
{
    public async Task<EvaluationResult> EvaluateAsync(int submissionId, CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        cancellationToken.ThrowIfCancellationRequested();
        var submission = await submissions.GetByIdAsync(submissionId, cancellationToken);
        if (submission == null)
            return new(submissionId, null, EvaluationStatus.SubmissionNotFound, 0, [], watch.Elapsed);
        var limit = options.Value.MaxTestCases;
        var (total, cases) = await testCases.ReadForEvaluationAsync(submission.ProblemId, limit, cancellationToken);
        var outcomes = new List<TestOutcome>(cases.Count);
        EvaluationResult Finish(EvaluationStatus status) =>
            new(submissionId, submission.ProblemId, status, total, outcomes.AsReadOnly(), watch.Elapsed);
        if (total > limit) return Finish(EvaluationStatus.TestCaseLimitExceeded);
        if (total == 0) return Finish(EvaluationStatus.NoTestCases);
        var status = EvaluationStatus.Accepted;
        CodeLanguage? language = submission.Language.Trim().ToLowerInvariant() switch
        {
            "python" => CodeLanguage.Python,
            "c++" => CodeLanguage.Cpp,
            _ => null
        };
        if (language == null)
            status = EvaluationStatus.UnsupportedLanguage;
        else if (Encoding.UTF8.GetByteCount(submission.Code) > DockerCodeExecutor.MaxInputBytes)
            status = EvaluationStatus.SourceTooLarge;

        foreach (var test in cases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (status is not (EvaluationStatus.Accepted or EvaluationStatus.Failed))
            {
                outcomes.Add(new(test.Id, test.IsSample, TestVerdict.NotExecuted, TimeSpan.Zero));
                continue;
            }
            var execution = await executor.ExecuteAsync(new(language!.Value, submission.Code, test.Input), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var verdict = execution.Status switch
            {
                ExecutionStatus.Succeeded => OutputsMatch(execution.StandardOutput, test.ExpectedOutput)
                    ? TestVerdict.Accepted : TestVerdict.WrongAnswer,
                ExecutionStatus.RuntimeError => TestVerdict.RuntimeError,
                ExecutionStatus.CompilationError => TestVerdict.CompilationError,
                ExecutionStatus.TimedOut => TestVerdict.TimeLimitExceeded,
                ExecutionStatus.OutputLimitExceeded => TestVerdict.OutputLimitExceeded,
                ExecutionStatus.Unavailable => TestVerdict.ExecutorUnavailable,
                _ => throw new InvalidOperationException("Unknown execution status.")
            };
            outcomes.Add(new(test.Id, test.IsSample, verdict, execution.Duration));
            if (verdict == TestVerdict.ExecutorUnavailable) status = EvaluationStatus.ExecutorUnavailable;
            else if (verdict != TestVerdict.Accepted) status = EvaluationStatus.Failed;
        }
        return Finish(status);
    }

    internal static bool OutputsMatch(string actual, string expected)
    {
        actual = actual.Replace("\r\n", "\n").Replace('\r', '\n');
        expected = expected.Replace("\r\n", "\n").Replace('\r', '\n');
        if (actual == expected) return true;
        var (longer, shorter) = actual.Length > expected.Length ? (actual, expected) : (expected, actual);
        return longer.EndsWith('\n') && longer.AsSpan(0, longer.Length - 1).SequenceEqual(shorter);
    }
}
