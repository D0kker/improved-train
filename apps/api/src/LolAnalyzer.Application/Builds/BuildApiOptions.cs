namespace LolAnalyzer.Application.Builds;

public sealed class BuildApiOptions
{
    public const string SectionName = "BuildIntelligence:Api";
    public bool Enabled { get; set; }
    public int CacheTtlSeconds { get; set; } = 60;
    public int MaxLimit { get; set; } = 50;
    public int MaxMinimumSampleSize { get; set; } = 1000;
    public string? DefaultPatch { get; set; }

    public void Validate()
    {
        if (CacheTtlSeconds is < 1 or > 3600 || MaxLimit is < 1 or > 100 || MaxMinimumSampleSize is < 1 or > 10000)
            throw new InvalidOperationException("Historical build API limits are invalid.");
        if (DefaultPatch is not null && MatchBuildNormalizer.NormalizePatch(DefaultPatch) is null)
            throw new InvalidOperationException("Historical build API default patch is invalid.");
    }
}
