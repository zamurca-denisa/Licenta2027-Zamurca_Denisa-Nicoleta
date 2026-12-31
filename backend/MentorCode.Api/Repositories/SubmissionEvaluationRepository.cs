using MentorCode.Api.Data;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Services.CodeEvaluation;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public record EvaluationProgress(string State, int Attempts, int? EvaluationId);

public class SubmissionEvaluationRepository(MentorCodeDbContext db)
{
    // Namespace for PostgreSQL's two-integer advisory locks, shared across processes.
    private const int LockNamespace = 0x4D434556;

    public async Task<bool> TryLockAsync(int id, CancellationToken token)
    {
        await db.Database.OpenConnectionAsync(token);
        try
        {
            var acquired = await db.Database.SqlQuery<bool>(
                $"SELECT pg_try_advisory_lock({LockNamespace}, {id}) AS \"Value\"").SingleAsync(token);
            if (!acquired) await db.Database.CloseConnectionAsync();
            return acquired;
        }
        catch
        {
            // Even if cancellation raced with lock acquisition, release session locks.
            await UnlockAsync(id);
            throw;
        }
    }

    public async Task UnlockAsync(int id)
    {
        try { await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({LockNamespace}, {id})"); }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    public Task<EvaluationProgress?> ProgressAsync(int id, CancellationToken token) =>
        db.EvaluationJobs.AsNoTracking().Where(j => j.SubmissionId == id)
            .Select(j => new EvaluationProgress(j.State.ToString(), j.Attempts, j.EvaluationId)).SingleOrDefaultAsync(token);

    public Task<EvaluationJob?> NextJobAsync(CancellationToken token) =>
        db.EvaluationJobs.Where(j => j.State == JobState.Queued || j.State == JobState.Running)
            .OrderBy(j => j.SubmissionId).FirstOrDefaultAsync(token);

    public Task SaveJobAsync(CancellationToken token) => db.SaveChangesAsync(token);

    public async Task<int> SaveAsync(EvaluationResult result, CancellationToken token, EvaluationJob? job = null)
    {
        var evaluation = new SubmissionEvaluation
        {
            SubmissionId = result.SubmissionId, Status = result.Status, Total = result.Total,
            Passed = result.Passed, Failed = result.Failed, Unexecuted = result.Unexecuted,
            EvaluatedAt = DateTime.UtcNow, Duration = result.Duration,
            Tests = result.Tests.Select(t => new SubmissionTestResult { TestCaseId = t.TestCaseId,
                IsSample = t.IsSample, Verdict = t.Verdict, Duration = t.Duration }).ToList()
        };
        // Only a graded attempt replaces the submission's last academic status.
        if (result.Status is EvaluationStatus.Accepted or EvaluationStatus.Failed)
        {
            var submission = await db.Submissions.SingleAsync(s => s.Id == result.SubmissionId, token);
            submission.Status = result.Status.ToString();
        }
        db.SubmissionEvaluations.Add(evaluation);
        if (job != null)
        {
            job.State = result.Status == EvaluationStatus.ExecutorUnavailable ? JobState.InfrastructureError : JobState.Completed;
            job.Evaluation = evaluation;
        }
        try { await db.SaveChangesAsync(token); }
        finally { db.ChangeTracker.Clear(); }
        return evaluation.Id;
    }

    public Task<SubmissionEvaluationResponse?> LatestAsync(int id, CancellationToken token) =>
        db.SubmissionEvaluations.AsNoTracking().Where(e => e.SubmissionId == id)
            .OrderByDescending(e => e.Id)
            .Select(e => new SubmissionEvaluationResponse(e.Id, e.SubmissionId, e.Status.ToString(), e.Total,
                e.Passed, e.Failed, e.Unexecuted, e.Duration, e.EvaluatedAt,
                e.Tests.OrderBy(t => t.TestCaseId).Select(t => new SubmissionTestResponse(t.TestCaseId,
                    t.IsSample, t.Verdict.ToString(), t.Duration)).ToList())).FirstOrDefaultAsync(token);
}
