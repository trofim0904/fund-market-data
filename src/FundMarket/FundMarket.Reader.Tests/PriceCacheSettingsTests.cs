using FundMarket.Core;

namespace FundMarket.Reader.Tests;

public class PriceCacheSettingsTests
{
    [Theory]
    [InlineData("60", 60)]
    [InlineData(" 300 ", 300)]
    [InlineData("0", 0)]
    [InlineData(null, Constants.DefaultPriceCacheTtlSeconds)]
    [InlineData("", Constants.DefaultPriceCacheTtlSeconds)]
    [InlineData("abc", Constants.DefaultPriceCacheTtlSeconds)]
    [InlineData("-5", Constants.DefaultPriceCacheTtlSeconds)]
    public void ResolveTimeToLive_ParsesSecondsOrFallsBackToDefault(string? raw, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), PriceCacheSettings.ResolveTimeToLive(raw));
    }
}
