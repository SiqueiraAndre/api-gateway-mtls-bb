using ApiGatewayBB.Application.Services;
using ApiGatewayBB.Domain.Interfaces;
using ApiGatewayBB.Infrastructure.Http;
using ApiGatewayBB.Infrastructure.Security;

namespace ApiGatewayBB.Configuration;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // Cache
        services.AddMemoryCache();

        // Domain Services
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IPaymentGatewayService, PaymentGatewayService>();

        // Infrastructure Services
        services.AddScoped<CertificateLoader>();
        services.AddTransient<BbAuthHandler>();

        return services;
    }

    public static IServiceCollection AddBancoDoBrasilIntegration(
        this IServiceCollection services, 
        IConfiguration configuration)
    {
        services.AddBancoDoBrasilHttpClients(configuration);
        return services;
    }

    public static IServiceCollection AddLogging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddConsole();
            
            if (configuration.GetValue<bool>("Logging:EnableFileLogging"))
            {
                // Adicionar outros providers de logging se necessário
            }
        });

        return services;
    }
}