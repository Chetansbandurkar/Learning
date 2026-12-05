namespace ECommerce.Application.Interfaces;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, System.Threading.CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, System.Threading.CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, System.Threading.CancellationToken cancellationToken = default);
    Task RemoveByPatternAsync(string pattern, System.Threading.CancellationToken cancellationToken = default);
}
