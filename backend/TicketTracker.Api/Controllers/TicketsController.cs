using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Models;
using TicketTracker.Api.Services;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("tickets")]
public sealed class TicketsController : ControllerBase
{
    private readonly ITicketService _tickets;

    public TicketsController(ITicketService tickets)
    {
        _tickets = tickets;
    }

    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketResponse>> Create(
        TicketWriteRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _tickets.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet]
    [ProducesResponseType(typeof(TicketListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketListResponse>> List(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (ValidateList(status, priority, search, page, pageSize, out var parsedStatus, out var parsedPriority, out var normalizedSearch) is { } error)
        {
            return error;
        }

        var result = await _tickets.ListAsync(
            new TicketListQuery(parsedStatus, parsedPriority, normalizedSearch, page, pageSize),
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(TicketSummaryResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketSummaryResponse>> Summary(CancellationToken cancellationToken)
    {
        return Ok(await _tickets.GetSummaryAsync(cancellationToken));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var ticket = await _tickets.GetAsync(id, cancellationToken);
        return ticket is null ? NotFoundTicket() : Ok(ticket);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketResponse>> Update(
        int id,
        TicketWriteRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _tickets.UpdateAsync(id, request, cancellationToken);
        return updated is null ? NotFoundTicket() : Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _tickets.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFoundTicket();
    }

    private ActionResult? ValidateList(
        string? status,
        string? priority,
        string? search,
        int page,
        int pageSize,
        out TicketStatus? parsedStatus,
        out TicketPriority? parsedPriority,
        out string? normalizedSearch)
    {
        parsedStatus = null;
        parsedPriority = null;
        normalizedSearch = null;

        if (page < 1 || page > ITicketService.MaxPage)
        {
            ModelState.AddModelError(nameof(page), $"Page must be between 1 and {ITicketService.MaxPage}.");
        }

        if (pageSize < 1 || pageSize > ITicketService.MaxPageSize)
        {
            ModelState.AddModelError(nameof(pageSize), $"Page size must be between 1 and {ITicketService.MaxPageSize}.");
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!TicketStatusExtensions.TryParse(status, out var value))
            {
                ModelState.AddModelError(nameof(status), "Status must be open, in_progress, or closed.");
            }
            else
            {
                parsedStatus = value;
            }
        }

        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (!TicketPriorityExtensions.TryParse(priority, out var value))
            {
                ModelState.AddModelError(nameof(priority), "Priority must be low, medium, or high.");
            }
            else
            {
                parsedPriority = value;
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            if (term.Length > 120)
            {
                ModelState.AddModelError(nameof(search), "Search must be at most 120 characters.");
            }
            else
            {
                normalizedSearch = term;
            }
        }

        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }

    private ActionResult NotFoundTicket()
    {
        return Problem(statusCode: StatusCodes.Status404NotFound, title: "Ticket not found");
    }
}
