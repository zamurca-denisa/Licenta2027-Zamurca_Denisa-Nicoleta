using MentorCode.Api.Services.CodeEvaluation;

namespace MentorCode.Api.Models;

public class SubmissionTestResult
{
    public int Id { get; set; }
    public int SubmissionEvaluationId { get; set; }
    public int TestCaseId { get; set; }
    public bool IsSample { get; set; }
    public TestVerdict Verdict { get; set; }
    public TimeSpan Duration { get; set; }
}
