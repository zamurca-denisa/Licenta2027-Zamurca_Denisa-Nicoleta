using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public class SubmissionRepository(MentorCodeDbContext db)
{
    public Task<bool> StudentExistsAsync(int id)
    {
        return db.Students.AnyAsync(student => student.Id == id);
    }

    public Task<bool> ProblemExistsAsync(int id)
    {
        return db.Problems.AnyAsync(problem => problem.Id == id);
    }

    public async Task AddAsync(Submission submission)
    {
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();
    }

    public async Task<bool> TryEnqueueAsync(Submission submission, int capacity, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, token);
        // Serialize admission only. Workers can complete jobs while a producer checks capacity.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(1296254294, -1)", token);
        var active = await db.EvaluationJobs.CountAsync(j => j.State == JobState.Queued || j.State == JobState.Running, token);
        if (active >= capacity) return false;
        db.EvaluationJobs.Add(new EvaluationJob { Submission = submission });
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return true;
    }

    public Task<Submission?> GetByIdAsync(int id, CancellationToken token = default)
    {
        return db.Submissions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, token);
    }

    public Task<List<Submission>> GetForStateCalculationAsync(int studentId, int[] submissionIds) =>
        db.Submissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && submissionIds.Contains(s.Id))
            .Select(s => new Submission
            {
                Id = s.Id, StudentId = s.StudentId, ProblemId = s.ProblemId, SubmittedAt = s.SubmittedAt
            })
            .ToListAsync();

    public Task<List<Submission>> GetHistoryAsync(int? studentId, int? problemId)
    {
        var query = db.Submissions.AsNoTracking();
        if (studentId.HasValue)
        {
            query = query.Where(s => s.StudentId == studentId.Value);
        }

        if (problemId.HasValue)
        {
            query = query.Where(s => s.ProblemId == problemId.Value);
        }

        return query.OrderBy(s => s.SubmittedAt).ThenBy(s => s.Id).ToListAsync();
    }
}
