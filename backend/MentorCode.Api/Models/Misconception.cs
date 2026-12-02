namespace MentorCode.Api.Models;

public class Misconception
{
    public int Id { get; set; }

    public int StudentId { get; set; }

    public string Concept { get; set; } = "";

    public string Description { get; set; } = "";

    public MisconceptionState State { get; set; }
        = MisconceptionState.Possible;

    public DateTime FirstDetectedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime LastUpdatedAt { get; set; }
        = DateTime.UtcNow;
}