using MentorCode.Api.Data;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public class StatisticsRepository(MentorCodeDbContext db)
{
    public Task<StudentStatistics?> GetStudentAsync(int id)
    {
        var attempts = db.Submissions.Where(s => s.StudentId == id);
        var difficulties = db.Misconceptions.Where(m => m.StudentId == id);
        var ids = difficulties.Select(m => m.Id);
        var evidence = db.MisconceptionEvidence.Where(e => ids.Contains(e.MisconceptionId));
        var changes = db.MisconceptionHistories.Where(h => ids.Contains(h.MisconceptionId));
        return db.Students.Where(s => s.Id == id).Select(s => new StudentStatistics(
            s.Id, attempts.Count(), attempts.Select(a => a.ProblemId).Distinct().Count(),
            new StateCounts(
                difficulties.Count(m => m.State == MisconceptionState.Possible),
                difficulties.Count(m => m.State == MisconceptionState.Persistent),
                difficulties.Count(m => m.State == MisconceptionState.Improving),
                difficulties.Count(m => m.State == MisconceptionState.Resolved),
                difficulties.Count(m => m.State == MisconceptionState.Recurrence)),
            new EvidenceCounts(
                evidence.Count(e => e.Type == EvidenceType.SupportsMisconception),
                evidence.Count(e => e.Type == EvidenceType.ContradictsMisconception),
                evidence.Count(e => e.Type == EvidenceType.Inconclusive)),
            changes.Count(), changes.Count(h => h.NewState == MisconceptionState.Recurrence)))
            .SingleOrDefaultAsync();
    }

    public Task<MisconceptionStatistics?> GetMisconceptionAsync(int id)
    {
        var evidence = db.MisconceptionEvidence.Where(e => e.MisconceptionId == id);
        var attempts = evidence.Select(e => e.SubmissionId);
        return db.Misconceptions.Where(m => m.Id == id).Select(m => new MisconceptionStatistics(
            m.Id, m.StudentId, m.Concept, m.Description, m.State, m.FirstDetectedAt, m.LastUpdatedAt,
            new EvidenceCounts(
                evidence.Count(e => e.Type == EvidenceType.SupportsMisconception),
                evidence.Count(e => e.Type == EvidenceType.ContradictsMisconception),
                evidence.Count(e => e.Type == EvidenceType.Inconclusive)),
            db.Submissions.Where(s => s.StudentId == m.StudentId && attempts.Contains(s.Id))
                .Select(s => s.ProblemId).Distinct().Count(),
            db.MisconceptionHistories.Count(h => h.MisconceptionId == m.Id))).SingleOrDefaultAsync();
    }
}
