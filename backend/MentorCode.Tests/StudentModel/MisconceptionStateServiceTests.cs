using MentorCode.Api.Models;
using MentorCode.Api.Services.StudentModel;
using Xunit;

namespace MentorCode.Tests.StudentModel;

public class MisconceptionStateServiceTests
{
    private readonly MisconceptionStateService service = new();

    private MisconceptionState Evaluate(
        params (int ProblemId, EvidenceType Type, bool UsedHint)[] attempts)
    {
        var misconception = new Misconception
        {
            Id = 1,
            StudentId = 1,
            Concept = "Recursion",
            Description = "Missing base case"
        };

        var submissions = new List<Submission>();
        var evidence = new List<MisconceptionEvidence>();

        for (int i = 0; i < attempts.Length; i++)
        {
            var attempt = attempts[i];

            submissions.Add(new Submission
            {
                Id = i + 1,
                StudentId = 1,
                ProblemId = attempt.ProblemId,
                SubmittedAt = new DateTime(2026, 12, 1)
                    .AddDays(i)
            });

            evidence.Add(new MisconceptionEvidence
            {
                Id = i + 1,
                MisconceptionId = 1,
                SubmissionId = i + 1,
                Type = attempt.Type,
                UsedHint = attempt.UsedHint,
                Confidence = 1.0
            });
        }

        return service.DetermineState(
            misconception,
            evidence,
            submissions
        );
    }

    [Fact]
    public void FirstMistake_ShouldReturnPossible()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false)
        );

        Assert.Equal(MisconceptionState.Possible, result);
    }

    [Fact]
    public void MistakesInDifferentProblems_ShouldReturnPersistent()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (2, EvidenceType.SupportsMisconception, false)
        );

        Assert.Equal(MisconceptionState.Persistent, result);
    }

    [Fact]
    public void MistakesInSameProblem_ShouldNotReturnPersistent()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (1, EvidenceType.SupportsMisconception, false),
            (1, EvidenceType.SupportsMisconception, false)
        );

        Assert.Equal(MisconceptionState.Possible, result);
    }

    [Fact]
    public void SuccessWithHint_ShouldReturnImproving()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (2, EvidenceType.SupportsMisconception, false),
            (3, EvidenceType.ContradictsMisconception, true)
        );

        Assert.Equal(MisconceptionState.Improving, result);
    }

    [Fact]
    public void IndependentSuccesses_ShouldReturnResolved()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (2, EvidenceType.SupportsMisconception, false),
            (3, EvidenceType.ContradictsMisconception, false),
            (4, EvidenceType.ContradictsMisconception, false)
        );

        Assert.Equal(MisconceptionState.Resolved, result);
    }

    [Fact]
    public void MistakeAfterResolution_ShouldReturnRecurrence()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (2, EvidenceType.SupportsMisconception, false),
            (3, EvidenceType.ContradictsMisconception, false),
            (4, EvidenceType.ContradictsMisconception, false),
            (5, EvidenceType.SupportsMisconception, false)
        );

        Assert.Equal(MisconceptionState.Recurrence, result);
    }

    [Fact]
    public void InconclusiveEvidence_ShouldNotChangeState()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (2, EvidenceType.SupportsMisconception, false),
            (3, EvidenceType.Inconclusive, false)
        );

        Assert.Equal(MisconceptionState.Persistent, result);
    }

    [Fact]
    public void IndependentSuccessesInSameProblem_ShouldNotResolve()
    {
        var result = Evaluate(
            (1, EvidenceType.SupportsMisconception, false),
            (2, EvidenceType.SupportsMisconception, false),
            (3, EvidenceType.ContradictsMisconception, false),
            (3, EvidenceType.ContradictsMisconception, false)
        );

        Assert.Equal(MisconceptionState.Improving, result);
    }
}