using static MentorCode.Tests.TestDatabase;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using Microsoft.EntityFrameworkCore;
using static MentorCode.Api.Models.EvidenceType;
using static MentorCode.Api.Models.MisconceptionState;

namespace MentorCode.Tests;

public class MisconceptionTransitionTests
{
    [Fact]
    public async Task RecordsTransitionsAcrossFiveStatesAndKeepsPriorHistory()
    {
        using var db = TestDatabase.Create();
        await SeedAttemptsAsync(db, 1, 1, 2, 1, 3, 4, 4, 5, 1);
        var service = TestDatabase.EvidenceService(db);
        var steps = new (EvidenceType Type, bool Hint, MisconceptionState Expected)[]
        {
            (SupportsMisconception, false, Possible),
            (SupportsMisconception, false, Possible),
            (SupportsMisconception, false, Persistent),
            (Inconclusive, false, Persistent),
            (ContradictsMisconception, true, Improving),
            (ContradictsMisconception, false, Improving),
            (ContradictsMisconception, false, Improving),
            (ContradictsMisconception, false, Resolved),
            (SupportsMisconception, false, Recurrence)
        };
        var previous = await db.Misconceptions.AsNoTracking().SingleAsync();
        var recorded = new List<(int Id, DateTime ChangedAt, string Reason)>();
        for (int i = 0; i < steps.Length; i++)
        {
            var (type, hint, expected) = steps[i];
            var result = await service.CreateAsync(1, Observation(i + 1, type, hint));
            Assert.Equal(ServiceStatus.Success, result.Status);
            var current = await db.Misconceptions.AsNoTracking().SingleAsync();
            Assert.Equal(expected, current.State);
            var history = (await service.GetTransitionHistoryAsync(1)).Value!;
            if (previous.State == expected)
            {
                Assert.Equal(previous.LastUpdatedAt, current.LastUpdatedAt);
            }
            else
            {
                var change = history.Last();
                Assert.Equal((previous.State, expected, current.LastUpdatedAt),
                    (change.PreviousState, change.NewState, change.ChangedAt));
                Assert.False(string.IsNullOrWhiteSpace(change.Reason));
                recorded.Add((change.Id, change.ChangedAt, change.Reason));
            }
            Assert.Equal(recorded, history.Select(h => (h.Id, h.ChangedAt, h.Reason)));
            previous = current;
        }
    }

    [Fact]
    public async Task LateEvidenceUsesSubmissionTimeAndAppendsOnlyTheObservedStateChange()
    {
        using var db = TestDatabase.Create();
        await SeedAttemptsAsync(db, 1, 2, 3);
        // Submission 3 happened before the two independent successes.
        var earliest = db.Submissions.Single(s => s.Id == 1).SubmittedAt.AddMinutes(-1);
        db.Submissions.Single(s => s.Id == 3).SubmittedAt = earliest;
        await db.SaveChangesAsync();
        var service = TestDatabase.EvidenceService(db);

        await service.CreateAsync(1, Observation(2, ContradictsMisconception));
        await service.CreateAsync(1, Observation(1, ContradictsMisconception));
        Assert.Empty((await service.GetTransitionHistoryAsync(1)).Value!);
        await service.CreateAsync(1, Observation(3));
        var change = Assert.Single((await service.GetTransitionHistoryAsync(1)).Value!);
        Assert.Equal((Possible, Resolved), (change.PreviousState, change.NewState));
        Assert.Equal(Resolved, (await db.Misconceptions.AsNoTracking().SingleAsync()).State);
    }

    [Fact]
    public async Task HistoryFiltersByMisconceptionAndOrdersByTimeThenId()
    {
        using var db = TestDatabase.Create();
        await SeedAttemptsAsync(db, 1);
        db.Misconceptions.Add(new Misconception { Id = 2, StudentId = 1, Concept = "Loops" });
        var time = DateTime.UtcNow;
        db.MisconceptionHistories.AddRange(
            new() { Id = 7, MisconceptionId = 1, ChangedAt = time },
            new() { Id = 4, MisconceptionId = 1, ChangedAt = time },
            new() { Id = 9, MisconceptionId = 1, ChangedAt = time.AddSeconds(-1) },
            new() { Id = 2, MisconceptionId = 2, ChangedAt = time });
        await db.SaveChangesAsync();
        var history = await TestDatabase.EvidenceService(db).GetTransitionHistoryAsync(1);
        Assert.Equal(new[] { 9, 4, 7 }, history.Value!.Select(h => h.Id));
    }
}
