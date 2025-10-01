using System.Net;
using System.Security.Authentication;
using ApiGatewayBB.Infrastructure.Security;

namespace ApiGatewayBB.Infrastructure.Http;

public static class HttpClientConfiguration
{
    public static IServiceCollection AddBancoDoBrasilHttpClients(
        this IServiceCollection services, 
        IConfiguration configuration)
    {
        // HttpClient para autenticação (token) - sem certificado de cliente
        services.AddHttpClient(HttpClientNames.BbAuth, client =>
        {
            ConfigureCommonHttpClient(client, configuration);
        });

        // HttpClient para chamadas BB Pay (mTLS)
        services.AddHttpClient(HttpClientNames.BbPay, client =>
        {
            ConfigureBbPayClient(client, configuration);
        })
        .AddHttpMessageHandler<BbAuthHandler>()
        .ConfigurePrimaryHttpMessageHandler(serviceProvider =>
        {
            var certificateLoader = serviceProvider.GetRequiredService<CertificateLoader>();
            return CreateMtlsHandler(certificateLoader, configuration);
        });

        return services;
    }

    private static void ConfigureCommonHttpClient(HttpClient client, IConfiguration configuration)
    {
        client.Timeout = TimeSpan.FromSeconds(
            configuration.GetValue("Bb:TimeoutSeconds", 30));
    }

    private static void ConfigureBbPayClient(HttpClient client, IConfiguration configuration)
    {
        var baseUrl = configuration["Bb:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Bb:BaseUrl não configurado");

        client.BaseAddress = new Uri(baseUrl);
        ConfigureCommonHttpClient(client, configuration);

        var authToken = configuration["Bb:AuthToken"];
        if (!string.IsNullOrWhiteSpace(authToken))
        {
            client.DefaultRequestHeaders.Authorization = 
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", authToken);
        }
    }

    private static HttpClientHandler CreateMtlsHandler(
        CertificateLoader certificateLoader, 
        IConfiguration configuration)
    {
        var certificate = certificateLoader.LoadClientCertificate();
        var config = configuration.GetSection("Bb");

        var handler = new HttpClientHandler
        {
            ClientCertificateOptions = ClientCertificateOption.Manual,
            CheckCertificateRevocationList = config.GetValue("CheckCrl", false),
            SslProtocols = SslProtocols.Tls12,
            ServerCertificateCustomValidationCallback = (sender, cert, chain, errors) =>
            {
                // Em desenvolvimento, pode ser necessário relaxar a validação
                var allowInvalidCert = config.GetValue("AllowInvalidServerCertificate", false);
                return allowInvalidCert || errors == System.Net.Security.SslPolicyErrors.None;
            }
        };

        handler.ClientCertificates.Add(certificate);

        return handler;
    }
}

public static class HttpClientNames
{
    public const string BbAuth = "BbAuth";
    public const string BbPay = "BbPay";
}