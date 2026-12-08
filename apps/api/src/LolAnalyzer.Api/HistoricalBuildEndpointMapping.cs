using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Api;

public static class HistoricalBuildEndpointMapping
{
    public static bool TryParseView(string? value, out HistoricalBuildView view)
    {
        view = value?.Trim().ToLowerInvariant() switch
        {
            null or "" or "summary" => HistoricalBuildView.Summary,
            "items" => HistoricalBuildView.Items,
            "runes" => HistoricalBuildView.Runes,
            "summoner-spells" => HistoricalBuildView.SummonerSpells,
            "purchase-order" => HistoricalBuildView.PurchaseOrder,
            _ => default
        };
        return string.IsNullOrWhiteSpace(value) || value.Trim().ToLowerInvariant() is "summary" or "items" or "runes" or "summoner-spells" or "purchase-order";
    }
}
