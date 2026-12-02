using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Data;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Services;

public sealed class TicketService : ITicketService
{
    private readonly AppDbContext _db;

    public TicketService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<TicketResponse> CreateAsync(TicketWriteRequest request, CancellationToken cancellationToken)
    {
        var ticket = new Ticket
        {
            Title = request.Title.Trim(),
            Description = NormalizeDescription(request.Description),
            Status = TicketStatusExtensions.ToValue(Required(request.Status, nameof(request.Status))),
            Priority = TicketPriorityExtensions.ToValue(Required(request.Priority, nameof(request.Priority)))
        };

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(cancellationToken);
        return TicketResponse.From(ticket);
    }

    public async Task<TicketResponse?> GetAsync(int id, CancellationToken cancellationToken)
    {
        var ticket = await _db.Tickets.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        return ticket is null ? null : TicketResponse.From(ticket);
    }

    public async Task<TicketListResponse> ListAsync(TicketListQuery query, CancellationToken cancellationToken)
    {
        var tickets = _db.Tickets.AsNoTracking();

        if (query.Status is TicketStatus status)
        {
            var statusValue = TicketStatusExtensions.ToValue(status);
            tickets = tickets.Where(t => t.Status == statusValue);
        }

        if (query.Priority is TicketPriority priority)
        {
            var priorityValue = TicketPriorityExtensions.ToValue(priority);
            tickets = tickets.Where(t => t.Priority == priorityValue);
        }

        if (!string.IsNullOrEmpty(query.Search))
        {
            var term = query.Search;
            tickets = tickets.Where(t => t.Title.Contains(term));
        }

        var totalCount = await tickets.CountAsync(cancellationToken);
        var items = await tickets
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new TicketListResponse(
            items.Select(TicketResponse.From).ToArray(),
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<TicketResponse?> UpdateAsync(int id, TicketWriteRequest request, CancellationToken cancellationToken)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (ticket is null)
        {
            return null;
        }

        ticket.Title = request.Title.Trim();
        ticket.Description = NormalizeDescription(request.Description);
        ticket.Status = TicketStatusExtensions.ToValue(Required(request.Status, nameof(request.Status)));
        ticket.Priority = TicketPriorityExtensions.ToValue(Required(request.Priority, nameof(request.Priority)));

        await _db.SaveChangesAsync(cancellationToken);
        return TicketResponse.From(ticket);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (ticket is null)
        {
            return false;
        }

        _db.Tickets.Remove(ticket);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var statusRows = await _db.Tickets
            .GroupBy(t => t.Status)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var priorityRows = await _db.Tickets
            .GroupBy(t => t.Priority)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new TicketSummaryResponse(
            WithZeros(TicketStatusExtensions.All, statusRows.Select(row => (row.Key, row.Count))),
            WithZeros(TicketPriorityExtensions.All, priorityRows.Select(row => (row.Key, row.Count))));
    }

    private static Dictionary<string, int> WithZeros(
        IReadOnlyList<string> keys,
        IEnumerable<(string Key, int Count)> rows)
    {
        var counts = rows.ToDictionary(row => row.Key, row => row.Count);
        return keys.ToDictionary(key => key, key => counts.GetValueOrDefault(key));
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        return description.Trim();
    }

    private static T Required<T>(T? value, string name) where T : struct
    {
        return value ?? throw new ArgumentException($"{name} is required.");
    }
}
