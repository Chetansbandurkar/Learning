using ECommerce.Application.Interfaces;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Persistence.Repositories;
using ECommerce.Infrastructure.Authentication;
using ECommerce.Infrastructure.Caching;
using ECommerce.Infrastructure.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace ECommerce.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseSqlServer(connectionString);
        });

        services.AddScoped<IProductRepository, ProductRepository>();

        services.AddScoped<ICategoryRepository, CategoryRepository>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuthRepository, AuthRepository>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IIdempotencyRepository, IdempotencyRepository>();
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        var cacheOptions = configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>() ?? new CacheOptions();
        services.Configure<CacheOptions>(configuration.GetSection(CacheOptions.SectionName));

        if (cacheOptions.Enabled)
        {
            var redis = ConnectionMultiplexer.Connect(cacheOptions.RedisConnection);
            services.AddSingleton(redis);
            services.AddSingleton<ICacheService>(sp => new RedisCacheService(redis, cacheOptions));
        }
        else
        {
            services.AddSingleton<ICacheService, NoCacheService>();
        }

        var aiOptions = configuration.GetSection(AIOptions.SectionName).Get<AIOptions>() ?? new AIOptions();
        services.Configure<AIOptions>(configuration.GetSection(AIOptions.SectionName));

        if (aiOptions.Enabled && !string.IsNullOrWhiteSpace(aiOptions.ApiKey))
        {
            services.AddSingleton<IAIEmbeddingProvider>(new NoOpEmbeddingProvider(aiOptions.EmbeddingDimension));
            services.AddScoped<IAIAssistantService, AIAssistantService>();
        }
        else
        {
            services.AddSingleton<IAIEmbeddingProvider>(new NoOpEmbeddingProvider());
            services.AddSingleton<IAIAssistantService, NoOpAIAssistantService>();
        }

        return services;
    }
}