namespace MentorCode.Api.Models;

public enum JobState { Queued, Running, Completed, InfrastructureError }

public class EvaluationJob
{
    public int SubmissionId { get; set; }
    public Submission Submission { get; set; } = null!;
    public JobState State { get; set; }
    public int Attempts { get; set; }
    public int? EvaluationId { get; set; }
    public SubmissionEvaluation? Evaluation { get; set; }
}
