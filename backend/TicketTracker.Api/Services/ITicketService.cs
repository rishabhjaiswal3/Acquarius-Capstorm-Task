using TicketTracker.Api.Contracts;

namespace TicketTracker.Api.Services;

public interface ITicketService
{
    public const int MaxPageSize = 100;
    public const int MaxPage = 10_000;

    Task<TicketResponse> CreateAsync(TicketWriteRequest request, CancellationToken cancellationToken);

    Task<TicketResponse?> GetAsync(int id, CancellationToken cancellationToken);

    Task<TicketListResponse> ListAsync(TicketListQuery query, CancellationToken cancellationToken);

    Task<TicketResponse?> UpdateAsync(int id, TicketWriteRequest request, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);

    Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken);
}
