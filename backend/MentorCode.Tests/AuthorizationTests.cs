using System.Net;
using System.Net.Http.Json;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Tests;

public class SubmissionAuthorizationTests
{
    [Theory]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, true)]
    [InlineData(false, 2, false)]
    [InlineData(true, 2, true)]
    public void ChecksRequestedOwner(bool administrator, int requested, bool allowed) =>
        Assert.Equal(allowed, new SessionStudent(1, administrator).CanSubmitFor(requested));
}

public partial class AuthTests
{
    private async Task Expect(string route, HttpMethod method, HttpStatusCode status, object? body = null)
    {
        using var response = await Send("/api/" + route, method, body);
        Assert.Equal(status, response.StatusCode);
    }

    [PostgresFact]
    public async Task PrivateResourcesAreScopedToSessionAcrossAllReadRoutes()
    {
        await Expect("problems", HttpMethod.Get, HttpStatusCode.Unauthorized);
        await Expect("students/1/statistics", HttpMethod.Get, HttpStatusCode.Unauthorized);
        await Expect("submissions", HttpMethod.Post, HttpStatusCode.Unauthorized);
        var own = (await (await Register()).Content.ReadFromJsonAsync<Student>())!.Id;
        var peerResponse = await Send("register", HttpMethod.Post, new { firstName = "Other", lastName = "Test",
            email = "other@example.test", password });
        var peer = (await peerResponse.Content.ReadFromJsonAsync<Student>())!.Id;
        await using var db = Open();
        db.Problems.Add(new Problem { Id = 1 });
        db.Submissions.Add(new Submission { Id = 10, StudentId = peer, ProblemId = 1 });
        db.Misconceptions.AddRange(new Misconception { Id = 1, StudentId = own }, new Misconception { Id = 2, StudentId = peer });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await Login(password)).StatusCode);
        await RefreshToken();
        await Expect("problems/1", HttpMethod.Get, HttpStatusCode.OK);
        foreach (var suffix in new[] { "", "/statistics", "/misconceptions", "/submissions", "/problems/1/submissions" })
        {
            await Expect($"students/{own}{suffix}", HttpMethod.Get, HttpStatusCode.OK);
            await Expect($"students/{peer}{suffix}", HttpMethod.Get, HttpStatusCode.NotFound);
        }
        foreach (var suffix in new[] { "statistics", "evidence", "history" })
        {
            await Expect($"misconceptions/1/{suffix}", HttpMethod.Get, HttpStatusCode.OK);
            await Expect($"misconceptions/2/{suffix}", HttpMethod.Get, HttpStatusCode.NotFound);
            await Expect($"misconceptions/999/{suffix}", HttpMethod.Get, HttpStatusCode.NotFound);
        }
        var names = new { firstName = "Updated", lastName = "Student", email = Email, role = "Administrator" };
        await Expect($"students/{peer}", HttpMethod.Put, HttpStatusCode.NotFound, names);
        await Expect($"students/{own}", HttpMethod.Put, HttpStatusCode.OK, names);
        await Expect("students", HttpMethod.Get, HttpStatusCode.Forbidden);
        await Expect("submissions", HttpMethod.Post, HttpStatusCode.Forbidden,
            new { studentId = peer, problemId = 1, code = "x", language = "C" });
        await Expect("submissions", HttpMethod.Post, HttpStatusCode.Created, new { problemId = 1, code = "y", language = "C" });
        await Expect("submissions/10", HttpMethod.Get, HttpStatusCode.NotFound);
        var history = await (await Send("/api/problems/1/submissions", HttpMethod.Get)).Content.ReadFromJsonAsync<List<Submission>>();
        var mine = Assert.Single(history!);
        Assert.Equal(own, mine.StudentId);
        await Expect($"submissions/{mine.Id}", HttpMethod.Get, HttpStatusCode.OK);
    }

    [PostgresFact]
    public async Task OnlyLocallyGrantedAdministratorCanManageEducation()
    {
        var registration = await Send("register", HttpMethod.Post, new { firstName = "Test", lastName = "User",
            email = Email, password, role = "Administrator", isAdministrator = true });
        var id = (await registration.Content.ReadFromJsonAsync<Student>())!.Id;
        Assert.Equal(HttpStatusCode.NoContent, (await Login(password)).StatusCode);
        await RefreshToken();
        var problem = new { title = "Loops", description = "D", difficulty = "Easy", concept = "Loops" };
        foreach (var (method, route) in new[] { (HttpMethod.Post,"problems"), (HttpMethod.Put,"problems/1"),
            (HttpMethod.Delete,"problems/1"), (HttpMethod.Post,"students"), (HttpMethod.Delete,$"students/{id}"),
            (HttpMethod.Post,$"students/{id}/misconceptions"), (HttpMethod.Post,"misconceptions/1/evidence") })
            await Expect(route, method, HttpStatusCode.Forbidden, problem);
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "grant", id.ToString()], app.Services));
        await Expect("students", HttpMethod.Get, HttpStatusCode.OK);
        await Expect("problems", HttpMethod.Post, HttpStatusCode.Created, problem);
        await Expect("problems/1", HttpMethod.Put, HttpStatusCode.OK, problem);
        await Expect($"students/{id}/misconceptions", HttpMethod.Post, HttpStatusCode.Created, new { concept = "Loops", description = "D" });
        await Expect("submissions", HttpMethod.Post, HttpStatusCode.Created, new { studentId = id, problemId = 1, code = "x", language = "C" });
        await Expect("misconceptions/1/evidence", HttpMethod.Post, HttpStatusCode.Created,
            new { submissionId = 1, type = 0, explanation = "Observed", confidence = 1 });
        Assert.Equal(0, await AdminCommand.RunAsync(["admin", "revoke", id.ToString()], app.Services));
        await Expect("students", HttpMethod.Get, HttpStatusCode.Forbidden);
        await using var db = Open();
        Assert.Equal(1, await db.MisconceptionEvidence.CountAsync());
    }
}
