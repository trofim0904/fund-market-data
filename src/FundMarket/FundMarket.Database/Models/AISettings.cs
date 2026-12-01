using System.ComponentModel.DataAnnotations;

namespace FundMarket.Database.Models;

public class AISettings
{
    public int Id { get; set; }

    [MaxLength(64)]
    public string Provider { get; set; } = "OpenAI";

    [MaxLength(512)]
    public string ApiKey { get; set; } = string.Empty;

    [MaxLength(128)]
    public string Model { get; set; } = string.Empty;

    public decimal RiskTolerancePercent { get; set; }
}

