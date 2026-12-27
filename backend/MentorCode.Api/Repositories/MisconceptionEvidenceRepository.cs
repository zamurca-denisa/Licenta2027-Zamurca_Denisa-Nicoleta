using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace MentorCode.Api.Repositories;

public class MisconceptionEvidenceRepository(MentorCodeDbContext db)
{
    public async Task<IDbContextTransaction?> BeginRecordingAsync()
    {
        // The InMemory provider used by unit tests has no transactions.
        if (!db.Database.IsRelational()) return null;
        return await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
    }

    public async Task SaveRecordingAsync(MisconceptionEvidence evidence, IDbContextTransaction? transaction)
    {
        try
        {
            db.MisconceptionEvidence.Add(evidence);
            // The state change and any appended history entry share this unit of work.
            await db.SaveChangesAsync();
            if (transaction != null) await transaction.CommitAsync();
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public Task<List<MisconceptionEvidence>> GetHistoryAsync(int misconceptionId) =>
        db.MisconceptionEvidence.AsNoTracking()
            .Where(e => e.MisconceptionId == misconceptionId)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .ToListAsync();
}
