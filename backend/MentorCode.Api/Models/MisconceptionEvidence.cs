namespace MentorCode.Api.Models;

public class MisconceptionEvidence
{
    public int Id { get; set; }

    public int MisconceptionId { get; set; }

    public int SubmissionId { get; set; }

    public EvidenceType Type { get; set; }

    public string Explanation { get; set; } = "";

    public double Confidence { get; set; }

    public bool UsedHint { get; set; }

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;
}