using MentorCode.Api.Models;

namespace MentorCode.Api.Services.StudentModel;

public class EvidenceService
{
    public int CountSupportingEvidence(
        List<MisconceptionEvidence> evidence)
    {
        return evidence.Count(e =>
            e.Type == EvidenceType.SupportsMisconception);
    }

    public int CountContradictingEvidence(
        List<MisconceptionEvidence> evidence)
    {
        return evidence.Count(e =>
            e.Type == EvidenceType.ContradictsMisconception);
    }

    public int CountIndependentSuccesses(
        List<MisconceptionEvidence> evidence)
    {
        return evidence
            .Where(e =>
                e.Type == EvidenceType.ContradictsMisconception
                && !e.UsedHint)
            .Select(e => e.SubmissionId)
            .Distinct()
            .Count();
    }
}