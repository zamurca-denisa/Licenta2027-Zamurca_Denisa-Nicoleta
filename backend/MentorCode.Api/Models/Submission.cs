namespace MentorCode.Api.Models;

public class Submission
{
    public int Id { get; set; }

    public int StudentId { get; set; }

    public int ProblemId { get; set; }

    public string Code { get; set; } = "";

    public string Language { get; set; } = "";

    public string Status { get; set; } = "Pending";

    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}