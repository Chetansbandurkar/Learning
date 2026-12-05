using ECommerce.Application.Interfaces;
using ECommerce.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Repositories;

public sealed class AuthRepository(AppDbContext context) : IAuthRepository
{
    public Task<User?> FindUserByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        context.Users.SingleOrDefaultAsync(user => user.Email == email, cancellationToken);

    public Task<User?> FindUserByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        context.RefreshTokens.Include(token => token.User).SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public Task AddUserAsync(User user, CancellationToken cancellationToken = default) => context.Users.AddAsync(user, cancellationToken).AsTask();
    public Task AddRefreshTokenAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default) => context.RefreshTokens.AddAsync(refreshToken, cancellationToken).AsTask();
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);
}
