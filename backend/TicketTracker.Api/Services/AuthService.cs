using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Data;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Services;

public sealed class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwords;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly SymmetricSecurityKey _signingKey;

    public AuthService(AppDbContext db, IPasswordHasher<User> passwords, IConfiguration configuration)
    {
        _db = db;
        _passwords = passwords;
        _issuer = RequiredSetting(configuration, "Jwt:Issuer");
        _audience = RequiredSetting(configuration, "Jwt:Audience");
        var key = RequiredSetting(configuration, "Jwt:Key");
        if (key.Length < 32)
        {
            throw new InvalidOperationException("Jwt:Key must be at least 32 characters.");
        }

        _signingKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(key));
    }

    public async Task<AuthResponse> SignupAsync(AuthRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var exists = await _db.Users.AnyAsync(user => user.Email == email, cancellationToken);
        if (exists)
        {
            throw new DuplicateEmailException();
        }

        var user = new User
        {
            Email = email,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwords.HashPassword(user, request.Password);

        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new DuplicateEmailException();
        }

        return new AuthResponse(CreateToken(user), user.Email);
    }

    public async Task<AuthResponse?> LoginAsync(AuthRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var user = await _db.Users.FirstOrDefaultAsync(item => item.Email == email, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var result = _passwords.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return new AuthResponse(CreateToken(user), user.Email);
    }

    private string CreateToken(User user)
    {
        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email)
            ],
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string RequiredSetting(IConfiguration configuration, string name)
    {
        var value = configuration[name];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{name} is not configured.");
        }

        return value;
    }
}
