namespace MentorCode.Api.DTOs;

public class CreateSubmissionRequest
{
    public int StudentId { get; set; }
    public int ProblemId { get; set; }
    public string Code { get; set; } = "";
    public string Language { get; set; } = "";
}
