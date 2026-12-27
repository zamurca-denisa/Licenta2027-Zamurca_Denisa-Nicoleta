using System.Security.Claims;
using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Services;

public static class AdminCommand
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services)
    {
        if (args.Length != 3 || args[1] is not ("grant" or "revoke")
            || !int.TryParse(args[2], out var studentId) || studentId <= 0)
        {
            Console.Error.WriteLine("Usage: admin grant|revoke <studentId>");
            return 2;
        }
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MentorCodeDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StudentAccount>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var account = await db.Users.FromSql($"SELECT * FROM \"AspNetUsers\" WHERE \"StudentId\" = {studentId} FOR UPDATE")
            .SingleOrDefaultAsync();
        if (account == null)
        {
            Console.Error.WriteLine("No account for this student.");
            return 1;
        }
        var claim = new Claim(StudentAccess.PrivilegeClaim, StudentAccess.AdminPolicy);
        var hasPrivilege = (await users.GetClaimsAsync(account)).Any(c => c.Type == claim.Type && c.Value == claim.Value);
        if ((args[1] == "grant") != hasPrivilege)
        {
            var result = hasPrivilege ? await users.RemoveClaimAsync(account, claim) : await users.AddClaimAsync(account, claim);
            if (!result.Succeeded) return 1;
        }
        await tx.CommitAsync();
        Console.WriteLine($"Administrator privilege for student {studentId}: {args[1]}.");
        return 0;
    }
}
