using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace MentorCode.Api.Repositories;

public class ProblemTestCaseRepository(MentorCodeDbContext db)
{
    public Task<bool> ProblemExistsAsync(int id) => db.Problems.AnyAsync(p => p.Id == id);

    public Task<List<ProblemTestCase>> ListAsync(int problemId, bool includeHidden) =>
        db.ProblemTestCases.AsNoTracking()
            .Where(t => t.ProblemId == problemId && (includeHidden || t.IsSample))
            .OrderBy(t => t.Id).ToListAsync();

    public Task<ProblemTestCase?> FindAsync(int problemId, int id) =>
        db.ProblemTestCases.SingleOrDefaultAsync(t => t.ProblemId == problemId && t.Id == id);

    public async Task<(int Total, List<ProblemTestCase> Cases)> ReadForEvaluationAsync(
        int problemId, int limit, CancellationToken token)
    {
        // Count and read from one snapshot. Release the transaction before executing any code.
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        var query = db.ProblemTestCases.AsNoTracking().Where(t => t.ProblemId == problemId);
        var count = await query.CountAsync(token);
        List<ProblemTestCase> cases = count > 0 && count <= limit
            ? await query.OrderBy(t => t.Id).ToListAsync(token) : [];
        if (transaction != null) await transaction.CommitAsync(token);
        return (count, cases);
    }

    public void Add(ProblemTestCase item) => db.ProblemTestCases.Add(item);
    public void Remove(ProblemTestCase item) => db.ProblemTestCases.Remove(item);
    public Task SaveAsync() => db.SaveChangesAsync();
}
