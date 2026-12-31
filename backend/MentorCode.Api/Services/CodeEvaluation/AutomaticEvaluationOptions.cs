namespace MentorCode.Api.Services.CodeEvaluation;

public class AutomaticEvaluationOptions
{
    public bool Enabled { get; set; }
    public int Capacity { get; set; } = 32;
}
