namespace MentorCode.Api.DTOs;

public record ProblemTestCaseRequest(string? Input, string? ExpectedOutput, bool IsSample = false);
