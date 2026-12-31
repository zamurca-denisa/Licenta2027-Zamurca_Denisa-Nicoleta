namespace MentorCode.Api.Services.CodeEvaluation;

public enum TestVerdict
{
    Accepted, WrongAnswer, RuntimeError, TimeLimitExceeded, OutputLimitExceeded, ExecutorUnavailable, NotExecuted,
    CompilationError = 7
}

public enum EvaluationStatus
{
    Accepted, Failed, ExecutorUnavailable, SubmissionNotFound, UnsupportedLanguage,
    NoTestCases, TestCaseLimitExceeded, SourceTooLarge
}

public record TestOutcome(int TestCaseId, bool IsSample, TestVerdict Verdict, TimeSpan Duration);

public record EvaluationResult(int SubmissionId, int? ProblemId, EvaluationStatus Status, int Total,
    IReadOnlyList<TestOutcome> Tests, TimeSpan Duration)
{
    public int Passed => Tests.Count(t => t.Verdict == TestVerdict.Accepted);
    public int Failed => Tests.Count(t => t.Verdict is TestVerdict.WrongAnswer or TestVerdict.RuntimeError
        or TestVerdict.TimeLimitExceeded or TestVerdict.OutputLimitExceeded or TestVerdict.CompilationError);
    public int Unexecuted => Total - Passed - Failed;
}

public sealed class EvaluationOptions
{
    public int MaxTestCases { get; set; } = 16;
}

public interface ICodeEvaluator
{
    Task<EvaluationResult> EvaluateAsync(int submissionId, CancellationToken cancellationToken = default);
}
