namespace TicketTracker.Api.Contracts;

public sealed record TicketListResponse(
    IReadOnlyList<TicketResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);
