using System.Text;
using Amazon.DynamoDBv2.Model;

namespace LolAnalyzer.Infrastructure.Builds;

/// <summary>Local estimate using AWS attribute sizing rules; numeric encoding is approximate.</summary>
public static class DynamoDbSizeEstimate
{
    public static int ItemBytes(Dictionary<string, AttributeValue> item) =>
        item.Sum(pair => Encoding.UTF8.GetByteCount(pair.Key) + ValueBytes(pair.Value));

    public static int StorageBytes(Dictionary<string, AttributeValue> item) => ItemBytes(item) + 100;
    public static int WriteUnits(Dictionary<string, AttributeValue> item) => (ItemBytes(item) + 1023) / 1024;
    public static double QueryReadUnits(IEnumerable<Dictionary<string, AttributeValue>> evaluated) =>
        Math.Max(1, (evaluated.Sum(ItemBytes) + 4095) / 4096) * 0.5;

    private static int ValueBytes(AttributeValue value)
    {
        if (value.S is not null) return Encoding.UTF8.GetByteCount(value.S);
        if (value.N is not null)
        {
            var digits = value.N.Count(char.IsDigit);
            return (digits + 1) / 2 + 1 + (value.N.StartsWith('-') ? 1 : 0);
        }
        if (value.L is not null) return 3 + value.L.Sum(element => 1 + ValueBytes(element));
        if (value.M is not null) return 3 + value.M.Sum(pair => 1 + Encoding.UTF8.GetByteCount(pair.Key) + ValueBytes(pair.Value));
        return 1; // BOOL / NULL; current build schema has no sets or binary values.
    }
}
