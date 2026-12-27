using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public class MisconceptionHistoryRepository(MentorCodeDbContext db)
{
    public void Add(MisconceptionHistory transition) => db.MisconceptionHistories.Add(transition);

    public Task<List<MisconceptionHistory>> GetForMisconceptionAsync(int misconceptionId) =>
        db.MisconceptionHistories.AsNoTracking()
            .Where(h => h.MisconceptionId == misconceptionId)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .ToListAsync();
}
