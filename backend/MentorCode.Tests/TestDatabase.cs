using MentorCode.Api.Data;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Tests;

internal static class TestDatabase
{
    internal static MisconceptionEvidenceService EvidenceService(MentorCodeDbContext db) =>
        new(new(db), new(db), new(db), new(db), new(new()));

    internal static async Task SeedAttemptsAsync(MentorCodeDbContext db, params int[] problemIds)
    {
        db.Students.Add(new Student { Id = 1 });
        db.Problems.AddRange(problemIds.Distinct().Select(id => new Problem { Id = id }));
        db.Misconceptions.Add(new Misconception { Id = 1, StudentId = 1, Concept = "Arrays" });
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < problemIds.Length; i++)
        {
            db.Submissions.Add(new Submission
            {
                Id = i + 1, StudentId = 1, ProblemId = problemIds[i], SubmittedAt = start.AddMinutes(i)
            });
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    internal static CreateMisconceptionEvidenceRequest Observation(int submissionId,
        EvidenceType type = EvidenceType.SupportsMisconception, bool usedHint = false) => new()
    {
        SubmissionId = submissionId, Type = type, UsedHint = usedHint,
        Explanation = "Observed loop bounds", Confidence = 1
    };

    internal static MentorCodeDbContext Create()
    {
        var options = new DbContextOptionsBuilder<MentorCodeDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new MentorCodeDbContext(options);
    }
}
