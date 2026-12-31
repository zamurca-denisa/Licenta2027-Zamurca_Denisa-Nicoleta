using MentorCode.Api.Repositories;
using MentorCode.Api.Models;

namespace MentorCode.Api.Services.CodeEvaluation;

public class SubmissionEvaluationService(SubmissionEvaluationRepository repository, ICodeEvaluator evaluator)
{
    private const int MaxJobAttempts = 3;
    public async Task<ServiceResult<int>> EvaluateAsync(int submissionId, CancellationToken token = default)
    {
        if (submissionId <= 0) return new(ServiceStatus.Invalid, Error: "Submission ID must be positive.");
        if (!await repository.TryLockAsync(submissionId, token))
            return new(ServiceStatus.Conflict, Error: "Evaluation already in progress.");
        try
        {
            return await EvaluateLockedAsync(submissionId, null, token);
        }
        finally { await repository.UnlockAsync(submissionId); }
    }

    private async Task<ServiceResult<int>> EvaluateLockedAsync(int id, EvaluationJob? job, CancellationToken token)
    {
        var result = await evaluator.EvaluateAsync(id, token);
        if (result.Status == EvaluationStatus.SubmissionNotFound)
            return new(ServiceStatus.NotFound, Error: "Submission not found.");
        token.ThrowIfCancellationRequested();
        return new(ServiceStatus.Success, await repository.SaveAsync(result, token, job));
    }

    public async Task<bool> ProcessNextAsync(CancellationToken token)
    {
        // Submission ids are positive. Slot zero limits automatic evaluations across API instances.
        if (!await repository.TryLockAsync(0, token)) return false;
        try
        {
            var job = await repository.NextJobAsync(token);
            if (job == null || !await repository.TryLockAsync(job.SubmissionId, token)) return false;
            try
            {
                if (job.Attempts >= MaxJobAttempts)
                {
                    job.State = JobState.InfrastructureError;
                    await repository.SaveJobAsync(token);
                    return true;
                }
                job.State = JobState.Running;
                job.Attempts++;
                await repository.SaveJobAsync(token);
                await EvaluateLockedAsync(job.SubmissionId, job, token);
                return true;
            }
            finally { await repository.UnlockAsync(job.SubmissionId); }
        }
        finally { await repository.UnlockAsync(0); }
    }
}
