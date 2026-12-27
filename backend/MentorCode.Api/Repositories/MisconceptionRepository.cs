using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public class MisconceptionRepository(MentorCodeDbContext db)
{
    public async Task AddAsync(Misconception misconception)
    {
        db.Misconceptions.Add(misconception);
        await db.SaveChangesAsync();
    }

    public Task<Misconception?> GetByIdAsync(int id) =>
        db.Misconceptions.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);

    public async Task<Misconception?> GetForStateUpdateAsync(int id)
    {
        var existing = db.Misconceptions.Local.FindEntry(id);
        var query = db.Database.IsNpgsql()
            ? db.Misconceptions.FromSql($"SELECT * FROM \"Misconceptions\" WHERE \"Id\" = {id} FOR UPDATE")
            : db.Misconceptions.AsQueryable();
        var misconception = await query.AsTracking().FirstOrDefaultAsync(m => m.Id == id);
        // EF can reuse an instance loaded before the row lock was acquired.
        if (misconception != null && existing != null)
            await existing.ReloadAsync();

        return misconception;
    }

    public Task<Misconception?> FindByConceptAsync(int studentId, string concept) =>
        db.Misconceptions.AsNoTracking()
            .FirstOrDefaultAsync(m => m.StudentId == studentId && m.Concept == concept);

    public Task<List<Misconception>> GetForStudentAsync(int studentId) =>
        db.Misconceptions.AsNoTracking()
            .Where(m => m.StudentId == studentId)
            .OrderBy(m => m.FirstDetectedAt).ThenBy(m => m.Id)
            .ToListAsync();
}
