namespace MentorCode.Api.DTOs;

public record SubmissionTestResponse(int TestCaseId, bool IsSample, string Verdict, TimeSpan Duration);
public record SubmissionEvaluationResponse(int Id, int SubmissionId, string Status, int Total, int Passed,
    int Failed, int Unexecuted, TimeSpan Duration, DateTime EvaluatedAt, List<SubmissionTestResponse> Tests);
