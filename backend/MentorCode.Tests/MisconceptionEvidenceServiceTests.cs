using MentorCode.Api.Data;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Services;

namespace MentorCode.Tests;

public class MisconceptionEvidenceServiceTests
{
    private static async Task SeedAsync(MentorCodeDbContext db)
    {
        db.Students.AddRange(new Student { Id = 1 }, new Student { Id = 2 });
        db.Problems.AddRange(new Problem { Id = 1 }, new Problem { Id = 2 });
        db.Misconceptions.AddRange(
            new Misconception { Id = 1, StudentId = 1, Concept = "Loops" },
            new Misconception { Id = 2, StudentId = 1, Concept = "Arrays" });
        db.Submissions.AddRange(
            new Submission { Id = 1, StudentId = 1, ProblemId = 1 },
            new Submission { Id = 2, StudentId = 1, ProblemId = 2 },
            new Submission { Id = 3, StudentId = 2, ProblemId = 1 });
        await db.SaveChangesAsync();
    }

    private static CreateMisconceptionEvidenceRequest Request(int submissionId = 1) => new()
    {
        SubmissionId = submissionId, Type = EvidenceType.SupportsMisconception,
        Explanation = " Skips the last element ", Confidence = 1, UsedHint = true
    };

    [Fact]
    public async Task EvidenceIsPersistedOncePerPairAndRecordsOnlyActualTransitions()
    {
        using var db = TestDatabase.Create();
        await SeedAsync(db);
        var service = TestDatabase.EvidenceService(db);
        var originalUpdateTime = db.Misconceptions.Single(m => m.Id == 1).LastUpdatedAt;
        var request = Request();

        Assert.Empty((await service.GetHistoryAsync(1)).Value!);
        var first = await service.CreateAsync(1, request);
        Assert.Equal(ServiceStatus.Success, first.Status);
        Assert.Equal(originalUpdateTime, db.Misconceptions.Single(m => m.Id == 1).LastUpdatedAt);
        Assert.Empty((await service.GetTransitionHistoryAsync(1)).Value!);
        Assert.Equal(ServiceStatus.Success, (await service.CreateAsync(1, Request(2))).Status);
        request.Type = EvidenceType.ContradictsMisconception;
        request.Confidence = 0;
        Assert.Equal(ServiceStatus.Conflict, (await service.CreateAsync(1, request)).Status);
        Assert.Equal(ServiceStatus.Success, (await service.CreateAsync(2, request)).Status);
        db.ChangeTracker.Clear();

        var history = (await service.GetHistoryAsync(1)).Value!;
        Assert.Equal(2, history.Count);
        var stored = Assert.Single(history, e => e.SubmissionId == 1);
        Assert.Equal(first.Value!.Id, stored.Id);
        Assert.Equal((EvidenceType.SupportsMisconception, "Skips the last element", 1d, true),
            (stored.Type, stored.Explanation, stored.Confidence, stored.UsedHint));
        Assert.Equal(DateTimeKind.Utc, stored.CreatedAt.Kind);
        Assert.Equal(0d, Assert.Single((await service.GetHistoryAsync(2)).Value!).Confidence);
        var misconception = db.Misconceptions.Single(m => m.Id == 1);
        var transition = Assert.Single((await service.GetTransitionHistoryAsync(1)).Value!);
        Assert.Equal((MisconceptionState.Possible, MisconceptionState.Persistent),
            (transition.PreviousState, transition.NewState));
        Assert.Equal((transition.NewState, transition.ChangedAt), (misconception.State, misconception.LastUpdatedAt));
        Assert.False(string.IsNullOrWhiteSpace(transition.Reason));
        Assert.Empty((await service.GetTransitionHistoryAsync(2)).Value!);
    }

    [Fact]
    public async Task HistoryOrdersByCreationTimeThenId()
    {
        using var db = TestDatabase.Create();
        var time = DateTime.UtcNow;
        db.MisconceptionEvidence.AddRange(
            new MisconceptionEvidence { Id = 4, MisconceptionId = 1, SubmissionId = 2, CreatedAt = time },
            new MisconceptionEvidence { Id = 2, MisconceptionId = 1, SubmissionId = 1, CreatedAt = time },
            new MisconceptionEvidence { Id = 3, MisconceptionId = 1, SubmissionId = 4, CreatedAt = time.AddDays(-1) });
        db.Submissions.Add(new Submission { Id = 4, StudentId = 1, ProblemId = 2 });
        await SeedAsync(db);
        var service = TestDatabase.EvidenceService(db);
        Assert.Equal(new[] { 3, 2, 4 }, (await service.GetHistoryAsync(1)).Value!.Select(e => e.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public async Task InvalidConfidenceIsRejected(double? confidence)
    {
        using var db = TestDatabase.Create();
        var service = TestDatabase.EvidenceService(db);
        var request = Request();
        request.Confidence = confidence;
        Assert.Equal(ServiceStatus.Invalid, (await service.CreateAsync(1, request)).Status);
        Assert.Empty(db.MisconceptionEvidence);
    }

    [Theory]
    [InlineData(null, "why")]
    [InlineData((EvidenceType)99, "why")]
    [InlineData(EvidenceType.Inconclusive, "  ")]
    [InlineData(EvidenceType.Inconclusive, "a\0b")]
    public async Task InvalidTypeOrExplanationIsRejected(EvidenceType? type, string explanation)
    {
        using var db = TestDatabase.Create();
        var service = TestDatabase.EvidenceService(db);
        var request = Request();
        request.Type = type;
        request.Explanation = explanation;
        Assert.Equal(ServiceStatus.Invalid, (await service.CreateAsync(1, request)).Status);
        Assert.Empty(db.MisconceptionEvidence);
    }

    [Theory]
    [InlineData(0, 1, ServiceStatus.Invalid)]
    [InlineData(1, -1, ServiceStatus.Invalid)]
    [InlineData(9, 1, ServiceStatus.NotFound)]
    [InlineData(1, 9, ServiceStatus.NotFound)]
    [InlineData(1, 3, ServiceStatus.Invalid)]
    public async Task RejectsInvalidIdsMissingParentsAndOtherStudentsSubmission(int misconceptionId,
        int submissionId, ServiceStatus expected)
    {
        using var db = TestDatabase.Create();
        await SeedAsync(db);
        var service = TestDatabase.EvidenceService(db);
        Assert.Equal(expected, (await service.CreateAsync(misconceptionId, Request(submissionId))).Status);
        Assert.Empty(db.MisconceptionEvidence);
    }

    [Theory]
    [InlineData(0, ServiceStatus.Invalid)]
    [InlineData(9, ServiceStatus.NotFound)]
    public async Task HistoryValidatesParent(int id, ServiceStatus expected)
    {
        using var db = TestDatabase.Create();
        var service = TestDatabase.EvidenceService(db);
        Assert.Equal(expected, (await service.GetHistoryAsync(id)).Status);
        Assert.Equal(expected, (await service.GetTransitionHistoryAsync(id)).Status);
    }
}
