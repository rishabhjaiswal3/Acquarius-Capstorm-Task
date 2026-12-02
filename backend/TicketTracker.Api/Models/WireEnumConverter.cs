using System.Text.Json.Serialization;

namespace TicketTracker.Api.Models;

public sealed class WireEnumConverter : JsonStringEnumConverter
{
    public WireEnumConverter()
        : base(namingPolicy: null, allowIntegerValues: false)
    {
    }
}
