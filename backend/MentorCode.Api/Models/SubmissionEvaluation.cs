using MentorCode.Api.Services.CodeEvaluation;

namespace MentorCode.Api.Models;

public class SubmissionEvaluation
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public EvaluationStatus Status { get; set; }
    public int Total { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Unexecuted { get; set; }
    public TimeSpan Duration { get; set; }
    public DateTime EvaluatedAt { get; set; }
    public List<SubmissionTestResult> Tests { get; set; } = [];
}
