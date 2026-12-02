using System.Text.Json.Serialization;

namespace TicketTracker.Api.Models;

[JsonConverter(typeof(WireEnumConverter))]
public enum TicketPriority
{
    [JsonStringEnumMemberName("low")]
    Low,

    [JsonStringEnumMemberName("medium")]
    Medium,

    [JsonStringEnumMemberName("high")]
    High
}

public static class TicketPriorityExtensions
{
    public const string Low = "low";
    public const string Medium = "medium";
    public const string High = "high";

    public static readonly string[] All = [Low, Medium, High];

    public static bool TryParse(string text, out TicketPriority priority)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case Low:
                priority = TicketPriority.Low;
                return true;
            case Medium:
                priority = TicketPriority.Medium;
                return true;
            case High:
                priority = TicketPriority.High;
                return true;
            default:
                priority = default;
                return false;
        }
    }

    public static string ToValue(TicketPriority priority) => priority switch
    {
        TicketPriority.Low => Low,
        TicketPriority.Medium => Medium,
        TicketPriority.High => High,
        _ => throw new ArgumentOutOfRangeException(nameof(priority))
    };

    public static TicketPriority Parse(string value)
    {
        if (!TryParse(value, out var priority))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown ticket priority.");
        }

        return priority;
    }
}
