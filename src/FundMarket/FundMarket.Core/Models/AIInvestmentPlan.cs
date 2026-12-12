namespace FundMarket.Core.Models;

public class AIInvestmentPlan
{
    public string PortfolioAssessment { get; init; } = string.Empty;

    public IReadOnlyList<string> ShortTermIdeas { get; init; } = [];

    public IReadOnlyList<string> MidTermIdeas { get; init; } = [];

    public IReadOnlyList<string> LongTermIdeas { get; init; } = [];

    public IReadOnlyList<string> NextSteps { get; init; } = [];

    public IReadOnlyList<string> KeyRisks { get; init; } = [];

    public bool HasContent =>
        !string.IsNullOrWhiteSpace(PortfolioAssessment)
        || ShortTermIdeas.Count > 0
        || MidTermIdeas.Count > 0
        || LongTermIdeas.Count > 0
        || NextSteps.Count > 0
        || KeyRisks.Count > 0;
}
