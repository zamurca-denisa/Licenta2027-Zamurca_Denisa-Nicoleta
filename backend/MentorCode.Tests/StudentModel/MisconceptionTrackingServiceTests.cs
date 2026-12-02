using MentorCode.Api.Models;
using MentorCode.Api.Services.StudentModel;
using Xunit;

namespace MentorCode.Tests.StudentModel;

public class MisconceptionTrackingServiceTests
{
    private readonly MisconceptionTrackingService service =
        new(new MisconceptionStateService());

    [Fact]
    public void StateChange_ShouldCreateHistory()
    {
        var misconception = new Misconception
        {
            Id = 1,
            StudentId = 1,
            State = MisconceptionState.Possible
        };

        var submissions = new List<Submission>
        {
            new()
            {
                Id = 1,
                StudentId = 1,
                ProblemId = 1
            },
            new()
            {
                Id = 2,
                StudentId = 1,
                ProblemId = 2
            }
        };

        var evidence = new List<MisconceptionEvidence>
        {
            new()
            {
                MisconceptionId = 1,
                SubmissionId = 1,
                Type = EvidenceType.SupportsMisconception
            },
            new()
            {
                MisconceptionId = 1,
                SubmissionId = 2,
                Type = EvidenceType.SupportsMisconception
            }
        };

        var history = service.UpdateState(
            misconception,
            evidence,
            submissions
        );

        Assert.NotNull(history);

        Assert.Equal(
            MisconceptionState.Persistent,
            misconception.State
        );

        Assert.Equal(
            MisconceptionState.Possible,
            history.PreviousState
        );

        Assert.Equal(
            MisconceptionState.Persistent,
            history.NewState
        );

        Assert.Equal(
            misconception.Id,
            history.MisconceptionId
        );
    }

    [Fact]
    public void SameState_ShouldNotCreateHistory()
    {
        var misconception = new Misconception
        {
            Id = 1,
            StudentId = 1,
            State = MisconceptionState.Possible
        };

        var history = service.UpdateState(
            misconception,
            new List<MisconceptionEvidence>(),
            new List<Submission>()
        );

        Assert.Null(history);

        Assert.Equal(
            MisconceptionState.Possible,
            misconception.State
        );
    }
}