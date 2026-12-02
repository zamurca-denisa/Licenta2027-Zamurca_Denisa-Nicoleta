using MentorCode.Api.Models;

namespace MentorCode.Api.Services.StudentModel;

public class MisconceptionStateService
{
    private const int PersistenceThreshold = 2;
    private const int ResolutionThreshold = 2;

    public MisconceptionState DetermineState(
        Misconception misconception,
        List<MisconceptionEvidence> evidence,
        List<Submission> submissions)
    {
        var studentSubmissions = submissions
            .Where(s => s.StudentId == misconception.StudentId)
            .ToDictionary(s => s.Id);

        var orderedEvidence = evidence
            .Where(e =>
                e.MisconceptionId == misconception.Id &&
                studentSubmissions.ContainsKey(e.SubmissionId))
            .GroupBy(e => e.SubmissionId)
            .Select(g => g
                .OrderByDescending(e => e.CreatedAt)
                .ThenByDescending(e => e.Id)
                .First())
            .OrderBy(e =>
                studentSubmissions[e.SubmissionId].SubmittedAt)
            .ThenBy(e => e.SubmissionId);

        var state = MisconceptionState.Possible;

        var supportingProblems = new HashSet<int>();
        var independentSuccesses = new HashSet<int>();

        bool hasSupportingEvidence = false;

        foreach (var item in orderedEvidence)
        {
            int problemId =
                studentSubmissions[item.SubmissionId].ProblemId;

            if (item.Type == EvidenceType.Inconclusive)
            {
                continue;
            }

            if (item.Type == EvidenceType.SupportsMisconception)
            {
                hasSupportingEvidence = true;

                supportingProblems.Add(problemId);
                independentSuccesses.Clear();

                if (state == MisconceptionState.Resolved ||
                    state == MisconceptionState.Recurrence)
                {
                    state = MisconceptionState.Recurrence;
                }
                else if (state == MisconceptionState.Persistent ||
                         supportingProblems.Count >= PersistenceThreshold)
                {
                    state = MisconceptionState.Persistent;
                }
                else
                {
                    state = MisconceptionState.Possible;
                }
            }

            else if (item.Type == EvidenceType.ContradictsMisconception)
            {
                if (!hasSupportingEvidence)
                {
                    continue;
                }

                supportingProblems.Clear();

                if (state == MisconceptionState.Resolved)
                {
                    continue;
                }

                state = MisconceptionState.Improving;

                if (!item.UsedHint)
                {
                    independentSuccesses.Add(problemId);
                }

                if (independentSuccesses.Count >= ResolutionThreshold)
                {
                    state = MisconceptionState.Resolved;
                }
            }
        }

        return state;
    }
}