namespace TicketTracker.Api.Contracts;

public sealed record TicketSummaryResponse(
    IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<string, int> ByPriority);
