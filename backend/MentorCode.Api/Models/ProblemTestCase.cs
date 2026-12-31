namespace MentorCode.Api.Models;

public class ProblemTestCase
{
    public int Id { get; set; }
    public int ProblemId { get; set; }
    public string Input { get; set; } = "";
    public string ExpectedOutput { get; set; } = "";
    public bool IsSample { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
