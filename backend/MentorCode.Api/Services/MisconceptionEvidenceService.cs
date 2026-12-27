using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services.StudentModel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MentorCode.Api.Services;

public class MisconceptionEvidenceService(MisconceptionEvidenceRepository repository,
    MisconceptionRepository misconceptions, SubmissionRepository submissions,
    MisconceptionHistoryRepository history, MisconceptionTrackingService tracking)
{
    private const string InvalidId = "Misconception ID must be positive.";
    private const string Missing = "Misconception not found.";
    private const string Duplicate = "Evidence already exists for this misconception and submission.";

    public async Task<ServiceResult<MisconceptionEvidence>> CreateAsync(
        int misconceptionId, CreateMisconceptionEvidenceRequest request)
    {
        if (misconceptionId <= 0) return new(ServiceStatus.Invalid, Error: InvalidId);
        if (request.SubmissionId <= 0)
            return new(ServiceStatus.Invalid, Error: "Submission ID must be positive.");
        if (request.Type is not { } type || !Enum.IsDefined(type))
            return new(ServiceStatus.Invalid, Error: "A valid evidence type is required.");
        if (request.Confidence is not { } confidence || !double.IsFinite(confidence) || confidence is < 0 or > 1)
            return new(ServiceStatus.Invalid, Error: "Confidence must be a number between 0 and 1 inclusive.");
        if (string.IsNullOrWhiteSpace(request.Explanation) || request.Explanation.Contains('\0'))
            return new(ServiceStatus.Invalid, Error: "A nonempty explanation without null characters is required.");

        await using var transaction = await repository.BeginRecordingAsync();
        var misconception = await misconceptions.GetForStateUpdateAsync(misconceptionId);
        if (misconception == null) return new(ServiceStatus.NotFound, Error: Missing);
        var submission = await submissions.GetByIdAsync(request.SubmissionId);
        if (submission == null) return new(ServiceStatus.NotFound, Error: "Submission not found.");
        if (submission.StudentId != misconception.StudentId)
            return new(ServiceStatus.Invalid, Error: "Submission belongs to a different student.");
        var observations = await repository.GetHistoryAsync(misconceptionId);
        if (observations.Any(e => e.SubmissionId == request.SubmissionId))
            return new(ServiceStatus.Conflict, Error: Duplicate);

        var evidence = new MisconceptionEvidence
        {
            MisconceptionId = misconceptionId,
            SubmissionId = request.SubmissionId,
            Type = type,
            Explanation = request.Explanation.Trim(),
            Confidence = confidence,
            UsedHint = request.UsedHint
        };
        observations.Add(evidence);
        var attempts = await submissions.GetForStateCalculationAsync(misconception.StudentId,
            observations.Select(e => e.SubmissionId).ToArray());
        var transition = tracking.UpdateState(misconception, observations, attempts);
        if (transition != null) history.Add(transition);

        try
        {
            await repository.SaveRecordingAsync(evidence, transaction);
            return new(ServiceStatus.Success, evidence);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_MisconceptionEvidence_MisconceptionId_SubmissionId" })
        {
            return new(ServiceStatus.Conflict, Error: Duplicate);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return new(ServiceStatus.NotFound, Error: "Misconception or submission no longer exists.");
        }
    }

    public async Task<ServiceResult<List<MisconceptionEvidence>>> GetHistoryAsync(int misconceptionId)
    {
        if (misconceptionId <= 0) return new(ServiceStatus.Invalid, Error: InvalidId);
        if (await misconceptions.GetByIdAsync(misconceptionId) == null)
            return new(ServiceStatus.NotFound, Error: Missing);

        return new(ServiceStatus.Success, await repository.GetHistoryAsync(misconceptionId));
    }

    public async Task<ServiceResult<List<MisconceptionHistory>>> GetTransitionHistoryAsync(int misconceptionId)
    {
        if (misconceptionId <= 0) return new(ServiceStatus.Invalid, Error: InvalidId);
        if (await misconceptions.GetByIdAsync(misconceptionId) == null)
            return new(ServiceStatus.NotFound, Error: Missing);

        return new(ServiceStatus.Success, await history.GetForMisconceptionAsync(misconceptionId));
    }
}
