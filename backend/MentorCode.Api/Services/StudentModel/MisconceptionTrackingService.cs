using MentorCode.Api.Models;

namespace MentorCode.Api.Services.StudentModel;

public class MisconceptionTrackingService
{
    private readonly MisconceptionStateService stateService;

    public MisconceptionTrackingService(
        MisconceptionStateService stateService)
    {
        this.stateService = stateService;
    }

    public MisconceptionHistory? UpdateState(
        Misconception misconception,
        List<MisconceptionEvidence> evidence,
        List<Submission> submissions)
    {
        var previousState = misconception.State;

        var newState = stateService.DetermineState(
            misconception,
            evidence,
            submissions
        );

        if (previousState == newState)
        {
            return null;
        }

        var changedAt = DateTime.UtcNow;

        misconception.State = newState;
        misconception.LastUpdatedAt = changedAt;

        var history = new MisconceptionHistory
        {
            MisconceptionId = misconception.Id,
            PreviousState = previousState,
            NewState = newState,
            Reason = $"State changed from {previousState} to {newState} based on submission evidence.",
            ChangedAt = changedAt
        };

        return history;
    }
}