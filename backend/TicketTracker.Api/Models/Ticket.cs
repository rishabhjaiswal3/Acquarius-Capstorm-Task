namespace TicketTracker.Api.Models;

public sealed class Ticket
{
    public int Id { get; set; }

    public string Title { get; set; } = "";

    public string? Description { get; set; }

    public string Status { get; set; } = TicketStatusExtensions.Open;

    public string Priority { get; set; } = TicketPriorityExtensions.Medium;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
