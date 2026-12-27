using MentorCode.Api.Data;
using MentorCode.Api.Models;
using MentorCode.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static MentorCode.Tests.TestDatabase;

namespace MentorCode.Tests;

// Each test migrates and removes its own database on the supplied test server.
// The connection's role needs permission to create databases.
public sealed class PostgresFactAttribute : FactAttribute
{
    internal const string ConnectionVariable = "MENTORCODE_TEST_POSTGRES";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Set {ConnectionVariable} to run against PostgreSQL.";
    }
}

public class PostgresTransitionTests : IAsyncLifetime
{
    private readonly string connectionString = new NpgsqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable))
    {
        Database = $"mentorcode_test_{Guid.NewGuid():N}", Pooling = false
    }.ConnectionString;

    private MentorCodeDbContext OpenContext() => new(new DbContextOptionsBuilder<MentorCodeDbContext>()
        .UseNpgsql(connectionString).Options);

    public async Task InitializeAsync()
    {
        await using var db = OpenContext();
        await db.Database.MigrateAsync();
        await SeedAttemptsAsync(db, 1, 2, 3);
    }

    public async Task DisposeAsync()
    {
        await using var db = OpenContext();
        await db.Database.EnsureDeletedAsync();
    }

    private async Task<ServiceStatus> RecordAsync(int submissionId)
    {
        await using var db = OpenContext();
        var result = await TestDatabase.EvidenceService(db).CreateAsync(1, Observation(submissionId));
        return result.Status;
    }

    [PostgresFact]
    public async Task ConcurrentDistinctAndDuplicateEvidenceCommitExactlyOneTransition()
    {
        await using var blocker = OpenContext();
        await using var transaction = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("""SELECT 1 FROM "Misconceptions" WHERE "Id" = 1 FOR UPDATE""");
        var requests = new[] { RecordAsync(1), RecordAsync(2), RecordAsync(2) };
        ServiceStatus[] statuses;
        await using var observer = OpenContext();
        try
        {
            // Release the row only once all three independent sessions actually overlap.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            const string waiting = """
                SELECT count(*)::integer AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                """;
            while (await observer.Database.SqlQueryRaw<int>(waiting).SingleAsync(timeout.Token) < requests.Length)
                await Task.Delay(20, timeout.Token);
        }
        finally
        {
            await transaction.RollbackAsync();
            statuses = await Task.WhenAll(requests);
        }
        Assert.Equal(2, statuses.Count(status => status == ServiceStatus.Success));
        Assert.Single(statuses, status => status == ServiceStatus.Conflict);
        Assert.Equal(new[] { 1, 2 }, await observer.MisconceptionEvidence
            .OrderBy(e => e.SubmissionId).Select(e => e.SubmissionId).ToArrayAsync());
        var state = await observer.Misconceptions.SingleAsync();
        var change = await observer.MisconceptionHistories.SingleAsync();
        Assert.Equal((MisconceptionState.Possible, MisconceptionState.Persistent), (change.PreviousState, change.NewState));
        Assert.Equal((change.NewState, change.ChangedAt), (state.State, state.LastUpdatedAt));
    }

    [PostgresFact]
    public async Task CommitFailureRollsBackEvidenceStateAndHistoryAndAllowsRetry()
    {
        Assert.Equal(ServiceStatus.Success, await RecordAsync(1));
        Assert.Equal(ServiceStatus.Success, await RecordAsync(2));
        await using var writer = OpenContext();
        await using var reader = OpenContext();
        var before = await reader.Misconceptions.AsNoTracking().SingleAsync();
        var original = await reader.MisconceptionHistories.AsNoTracking().SingleAsync();
        // A deferred trigger fails at commit after EF has sent all three writes.
        await reader.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_test_transition() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'injected commit failure'; END; $$;
            CREATE CONSTRAINT TRIGGER fail_transition AFTER INSERT ON "MisconceptionHistories"
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_test_transition();
            """);
        var service = TestDatabase.EvidenceService(writer);
        var request = Observation(3, EvidenceType.ContradictsMisconception);
        var failure = await Assert.ThrowsAsync<PostgresException>(() => service.CreateAsync(1, request));
        Assert.Equal("injected commit failure", failure.MessageText);

        var after = await reader.Misconceptions.AsNoTracking().SingleAsync();
        Assert.Equal((before.State, before.LastUpdatedAt), (after.State, after.LastUpdatedAt));
        Assert.Equal(2, await reader.MisconceptionEvidence.CountAsync());
        Assert.Equal(original.Id, (await reader.MisconceptionHistories.SingleAsync()).Id);

        await reader.Database.ExecuteSqlRawAsync("""DROP TRIGGER fail_transition ON "MisconceptionHistories" """);
        Assert.Equal(ServiceStatus.Success, (await service.CreateAsync(1, request)).Status);
        var changes = (await service.GetTransitionHistoryAsync(1)).Value!;
        Assert.Equal(2, changes.Count);
        Assert.Equal(original.Id, changes[0].Id);
        Assert.Equal((MisconceptionState.Persistent, MisconceptionState.Improving),
            (changes[1].PreviousState, changes[1].NewState));
        Assert.Equal(3, await reader.MisconceptionEvidence.CountAsync());
        Assert.Equal(changes[1].NewState, (await reader.Misconceptions.AsNoTracking().SingleAsync()).State);
    }
}
