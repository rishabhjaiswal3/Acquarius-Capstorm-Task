using System.Text.Json.Serialization;

namespace TicketTracker.Api.Models;

[JsonConverter(typeof(WireEnumConverter))]
public enum TicketStatus
{
    [JsonStringEnumMemberName("open")]
    Open,

    [JsonStringEnumMemberName("in_progress")]
    InProgress,

    [JsonStringEnumMemberName("closed")]
    Closed
}

public static class TicketStatusExtensions
{
    public const string Open = "open";
    public const string InProgress = "in_progress";
    public const string Closed = "closed";

    public static readonly string[] All = [Open, InProgress, Closed];

    public static bool TryParse(string text, out TicketStatus status)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case Open:
                status = TicketStatus.Open;
                return true;
            case InProgress:
                status = TicketStatus.InProgress;
                return true;
            case Closed:
                status = TicketStatus.Closed;
                return true;
            default:
                status = default;
                return false;
        }
    }

    public static string ToValue(TicketStatus status) => status switch
    {
        TicketStatus.Open => Open,
        TicketStatus.InProgress => InProgress,
        TicketStatus.Closed => Closed,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static TicketStatus Parse(string value)
    {
        if (!TryParse(value, out var status))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown ticket status.");
        }

        return status;
    }
}
