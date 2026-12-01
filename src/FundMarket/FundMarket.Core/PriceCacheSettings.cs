using System.Globalization;

namespace FundMarket.Core;

public static class PriceCacheSettings
{
    /// <summary>
    /// Resolves the price cache time-to-live from a raw number of seconds (e.g. an environment variable value).
    /// Falls back to <see cref="Constants.DefaultPriceCacheTtlSeconds"/> when the value is missing or invalid.
    /// A value of <c>0</c> disables caching.
    /// </summary>
    public static TimeSpan ResolveTimeToLive(string? rawSeconds)
    {
        if (int.TryParse(rawSeconds?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds >= 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }
        return TimeSpan.FromSeconds(Constants.DefaultPriceCacheTtlSeconds);
    }
}
