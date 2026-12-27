using MentorCode.Api.Models;

namespace MentorCode.Api.DTOs;

public record EvidenceCounts(int Supporting, int Contradicting, int Inconclusive)
{
    public int Total => Supporting + Contradicting + Inconclusive;
}

public record StateCounts(int Possible, int Persistent, int Improving, int Resolved, int Recurrence)
{
    public int Total => Possible + Persistent + Improving + Resolved + Recurrence;
}

public record StudentStatistics(int StudentId, int TotalSubmissions, int DistinctProblems,
    StateCounts States, EvidenceCounts Evidence, int TotalTransitions, int RecurrenceTransitions)
{
    public int TotalMisconceptions => States.Total;
    public decimal ResolvedPercentage => States.Total == 0 ? 0 : 100m * States.Resolved / States.Total;
}

public record MisconceptionStatistics(int MisconceptionId, int StudentId, string Concept, string Description,
    MisconceptionState State, DateTime FirstDetectedAt, DateTime LastUpdatedAt, EvidenceCounts Evidence,
    int DistinctProblems, int TotalTransitions);
