namespace MentorCode.Api.Models;

public class Problem
{
    public int Id { get; set; }

    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    public string Difficulty { get; set; } = "";

    public string Concept { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}