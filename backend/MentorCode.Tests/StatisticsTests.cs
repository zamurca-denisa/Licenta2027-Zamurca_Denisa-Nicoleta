using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Services;

namespace MentorCode.Tests;

public class StatisticsTests
{
    [Fact]
    public async Task EmptyStudentAndMissingOrInvalidParents()
    {
        using var db = TestDatabase.Create();
        db.Students.Add(new Student { Id = 1 });
        await db.SaveChangesAsync();
        var service = new StatisticsService(new(db));
        var empty = (await service.GetStudentAsync(1)).Value!;
        Assert.Equal(new StudentStatistics(1, 0, 0, new(0, 0, 0, 0, 0), new(0, 0, 0), 0, 0), empty);
        Assert.Equal(0m, empty.ResolvedPercentage);
        Assert.Equal(ServiceStatus.NotFound, (await service.GetStudentAsync(2)).Status);
        Assert.Equal(ServiceStatus.NotFound, (await service.GetMisconceptionAsync(2)).Status);
        Assert.Equal(ServiceStatus.Invalid, (await service.GetStudentAsync(0)).Status);
        Assert.Equal(ServiceStatus.Invalid, (await service.GetMisconceptionAsync(-1)).Status);
    }

    [Fact]
    public async Task CountsDistinctProblemsTypesStatesAndHistoricalRecurrencesWithinScope()
    {
        using var db = TestDatabase.Create();
        await TestDatabase.SeedAttemptsAsync(db, 1, 1, 2, 3);
        db.Students.Add(new Student { Id = 2 });
        db.Submissions.Add(new Submission { Id = 5, StudentId = 2, ProblemId = 1 });
        foreach (var state in Enum.GetValues<MisconceptionState>().Where(s => s != MisconceptionState.Possible))
            db.Misconceptions.Add(new Misconception { Id = 1 + (int)state, StudentId = 1, State = state, Concept = state.ToString() });
        db.Misconceptions.Add(new Misconception { Id = 10, StudentId = 2 });
        foreach (var (difficulty, attempt, type) in new[] {
            (1, 1, EvidenceType.SupportsMisconception), (1, 2, EvidenceType.ContradictsMisconception),
            (1, 3, EvidenceType.Inconclusive), (2, 1, EvidenceType.SupportsMisconception),
            (10, 5, EvidenceType.Inconclusive) })
            db.MisconceptionEvidence.Add(new() { MisconceptionId = difficulty, SubmissionId = attempt, Type = type });
        foreach (var (id, state) in new[] { (1, MisconceptionState.Recurrence), (1, MisconceptionState.Improving),
            (2, MisconceptionState.Recurrence), (10, MisconceptionState.Recurrence) })
            db.MisconceptionHistories.Add(new() { MisconceptionId = id, NewState = state });
        await db.SaveChangesAsync();
        var service = new StatisticsService(new(db));
        var student = (await service.GetStudentAsync(1)).Value!;
        Assert.Equal(new StudentStatistics(1, 4, 3, new(1,1,1,1,1), new(2,1,1), 3, 2), student);
        Assert.Equal((5, 4, 20m), (student.TotalMisconceptions, student.Evidence.Total, student.ResolvedPercentage));
        var detail = (await service.GetMisconceptionAsync(1)).Value!;
        Assert.Equal((1, "Arrays", MisconceptionState.Possible), (detail.StudentId, detail.Concept, detail.State));
        Assert.Equal((new EvidenceCounts(1,1,1), 2, 2), (detail.Evidence, detail.DistinctProblems, detail.TotalTransitions));
        Assert.Equal(0, (await service.GetMisconceptionAsync(3)).Value!.Evidence.Total);
    }
}
