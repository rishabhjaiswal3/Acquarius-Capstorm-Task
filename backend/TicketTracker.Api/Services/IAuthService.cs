using TicketTracker.Api.Contracts;

namespace TicketTracker.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> SignupAsync(AuthRequest request, CancellationToken cancellationToken);

    Task<AuthResponse?> LoginAsync(AuthRequest request, CancellationToken cancellationToken);
}

public sealed class DuplicateEmailException : Exception
{
    public DuplicateEmailException()
        : base("An account with this email already exists.")
    {
    }
}
