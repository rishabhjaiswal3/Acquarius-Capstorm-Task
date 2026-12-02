using TicketTracker.Api.Models;

namespace TicketTracker.Api.Contracts;

public sealed record TicketResponse(
    int Id,
    string Title,
    string? Description,
    TicketStatus Status,
    TicketPriority Priority,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static TicketResponse From(Ticket ticket) => new(
        ticket.Id,
        ticket.Title,
        ticket.Description,
        TicketStatusExtensions.Parse(ticket.Status),
        TicketPriorityExtensions.Parse(ticket.Priority),
        ticket.CreatedAt,
        ticket.UpdatedAt);
}
