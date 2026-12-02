using System.ComponentModel.DataAnnotations;
using TicketTracker.Api.Models;
using TicketTracker.Api.Validation;

namespace TicketTracker.Api.Contracts;

public sealed class TicketWriteRequest
{
    [RequiredTrimmedString(120)]
    public string Title { get; set; } = "";

    [MaxLength(4000)]
    public string? Description { get; set; }

    [Required]
    public TicketStatus? Status { get; set; }

    [Required]
    public TicketPriority? Priority { get; set; }
}
