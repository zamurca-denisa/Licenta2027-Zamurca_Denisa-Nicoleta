namespace MentorCode.Api.Models;

public class MisconceptionHistory
{
    public int Id { get; set; }

    public int MisconceptionId { get; set; }

    public MisconceptionState PreviousState { get; set; }

    public MisconceptionState NewState { get; set; }

    public string Reason { get; set; } = "";

    public DateTime ChangedAt { get; set; }
        = DateTime.UtcNow;
}