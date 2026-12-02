using TicketTracker.Api.Models;

namespace TicketTracker.Api.Contracts;

public sealed record TicketListQuery(
    TicketStatus? Status,
    TicketPriority? Priority,
    string? Search,
    int Page,
    int PageSize);
