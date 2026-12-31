using System.Net;
using System.Net.Http.Json;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MentorCode.Tests;

public partial class AuthTests
{
    [PostgresFact]
    public async Task TestCasesAreScopedToTheProblemAndVisibilityFollowsCurrentPrivileges()
    {
        const string route = "/api/problems/1/test-cases";
        const string hiddenText = "hidden-expected-output";
        var sample = new { input = "  2\r\n\t3\n", expectedOutput = "5 \n", isSample = true };
        var secret = new { input = "", expectedOutput = hiddenText, isSample = false };
        await using var db = Open();
        db.Problems.AddRange(new Problem { Id = 1 }, new Problem { Id = 2 });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(route, HttpMethod.Get)).StatusCode);
        var student = (await (await Register()).Content.ReadFromJsonAsync<Student>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await Login(password)).StatusCode);
        await RefreshToken();
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "grant", student.Id.ToString()], app.Services));
        var validToken = token;
        token = "";
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(route, HttpMethod.Post, sample)).StatusCode);
        token = validToken;
        async Task<ProblemTestCase> Create(object body)
        {
            using var response = await Send(route, HttpMethod.Post, body);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<ProblemTestCase>())!;
        }
        async Task<List<ProblemTestCase>> Read(string path)
        {
            using var response = await Send(path, HttpMethod.Get);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<List<ProblemTestCase>>())!;
        }
        var first = await Create(sample);
        var second = await Create(secret);
        var all = await Read(route);
        Assert.Equal(new[] { first.Id, second.Id }, all.Select(t => t.Id));
        Assert.Equal((sample.input, sample.expectedOutput), (all[0].Input, all[0].ExpectedOutput));
        Assert.Equal(hiddenText, all[1].ExpectedOutput);
        var wrong = $"problems/2/test-cases/{first.Id}";
        await Expect(wrong, HttpMethod.Put, HttpStatusCode.NotFound, secret);
        await Expect(wrong, HttpMethod.Delete, HttpStatusCode.NotFound);
        Assert.Empty(await Read("/api/problems/2/test-cases"));
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "revoke", student.Id.ToString()], app.Services));
        Assert.Equal(first.Id, Assert.Single(await Read(route + "?includeHidden=true")).Id);
        foreach (var path in new[] { "/api/problems", "/api/problems/1" })
        {
            using var response = await Send(path, HttpMethod.Get);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("testCases", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(hiddenText, json);
        }
        await Expect("problems/1/test-cases", HttpMethod.Post, HttpStatusCode.Forbidden, sample);
        await Expect($"problems/1/test-cases/{second.Id}", HttpMethod.Put, HttpStatusCode.Forbidden, sample);
        await Expect($"problems/1/test-cases/{second.Id}", HttpMethod.Delete, HttpStatusCode.Forbidden);
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "grant", student.Id.ToString()], app.Services));
        var changed = await Send($"{route}/{first.Id}", HttpMethod.Put, secret);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(first.CreatedAt.ToUniversalTime().Ticks / 10,
            (await changed.Content.ReadFromJsonAsync<ProblemTestCase>())!.CreatedAt.ToUniversalTime().Ticks / 10);
        await Expect($"problems/1/test-cases/{second.Id}", HttpMethod.Delete, HttpStatusCode.NoContent);
        Assert.Equal(hiddenText, Assert.Single(await Read(route)).ExpectedOutput);
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "revoke", student.Id.ToString()], app.Services));
        Assert.Empty(await Read(route));
    }

    [PostgresFact]
    public async Task DatabaseEnforcesTestCaseByteLimitAndCascade()
    {
        await using var db = Open();
        Assert.Contains("20261229174602_AddProblemTestCases", await db.Database.GetAppliedMigrationsAsync());
        db.Problems.Add(new Problem { Id = 1 });
        await db.SaveChangesAsync();
        db.ProblemTestCases.Add(new() { ProblemId = 1, ExpectedOutput = new string('é', 32769) });
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("CK_ProblemTestCases_Size", Assert.IsType<PostgresException>(failure.InnerException).ConstraintName);
        db.ChangeTracker.Clear();
        db.ProblemTestCases.Add(new() { ProblemId = 1, Input = "", ExpectedOutput = "" });
        await db.SaveChangesAsync();
        await db.Problems.Where(p => p.Id == 1).ExecuteDeleteAsync();
        Assert.False(await db.ProblemTestCases.AnyAsync());
    }
}
