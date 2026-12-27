using MentorCode.Api.Models;

namespace MentorCode.Api.DTOs;

public class CreateMisconceptionEvidenceRequest
{
    public int SubmissionId { get; set; }
    public EvidenceType? Type { get; set; }
    public string Explanation { get; set; } = "";
    public double? Confidence { get; set; }
    public bool UsedHint { get; set; }
}
