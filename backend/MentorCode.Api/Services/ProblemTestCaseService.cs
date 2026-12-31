using System.Text;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MentorCode.Api.Services;

public class ProblemTestCaseService(ProblemTestCaseRepository repository)
{
    private const int MaxBytes = 64 * 1024;
    private const string Missing = "Test case not found for this problem.";

    private static bool Valid(string? text) => text != null && !text.Contains('\0')
        && Encoding.UTF8.GetByteCount(text) <= MaxBytes;

    public async Task<ServiceResult<List<ProblemTestCase>>> ListAsync(int problemId, bool includeHidden)
    {
        if (!await repository.ProblemExistsAsync(problemId)) return new(ServiceStatus.NotFound, Error: "Problem not found.");
        return new(ServiceStatus.Success, await repository.ListAsync(problemId, includeHidden));
    }

    public async Task<ServiceResult<ProblemTestCase>> SaveAsync(int problemId, int? testCaseId, ProblemTestCaseRequest request)
    {
        if (!Valid(request.Input) || !Valid(request.ExpectedOutput))
            return new(ServiceStatus.Invalid, Error: "Input and expected output must be strings of at most 65536 UTF-8 bytes without null characters.");
        ProblemTestCase item;
        if (testCaseId.HasValue)
        {
            var existing = await repository.FindAsync(problemId, testCaseId.Value);
            if (existing == null) return new(ServiceStatus.NotFound, Error: Missing);
            item = existing;
        }
        else
        {
            if (!await repository.ProblemExistsAsync(problemId)) return new(ServiceStatus.NotFound, Error: "Problem not found.");
            item = new ProblemTestCase { ProblemId = problemId };
            repository.Add(item);
        }
        item.Input = request.Input!;
        item.ExpectedOutput = request.ExpectedOutput!;
        item.IsSample = request.IsSample;
        try
        {
            await repository.SaveAsync();
            return new(ServiceStatus.Success, item);
        }
        catch (DbUpdateConcurrencyException) { return new(ServiceStatus.NotFound, Error: Missing); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        { return new(ServiceStatus.NotFound, Error: "Problem not found."); }
    }

    public async Task<ServiceResult<ProblemTestCase>> DeleteAsync(int problemId, int testCaseId)
    {
        var item = await repository.FindAsync(problemId, testCaseId);
        if (item == null) return new(ServiceStatus.NotFound, Error: Missing);
        repository.Remove(item);
        try { await repository.SaveAsync(); }
        catch (DbUpdateConcurrencyException) { return new(ServiceStatus.NotFound, Error: Missing); }
        return new(ServiceStatus.Success);
    }
}
