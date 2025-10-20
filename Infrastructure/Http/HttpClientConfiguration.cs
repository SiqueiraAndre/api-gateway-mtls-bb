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
        // Registrar o DetailedLoggingHandler
        services.AddTransient<DetailedLoggingHandler>();

        // HttpClient para autenticação (token) - sem certificado de cliente
        services.AddHttpClient(HttpClientNames.BbAuth, client =>
        {
            ConfigureCommonHttpClient(client, configuration);
        })
        .AddHttpMessageHandler<DetailedLoggingHandler>();

        // HttpClient para chamadas BB Pay (mTLS)
        services.AddHttpClient(HttpClientNames.BbPay, client =>
        {
            ConfigureBbPayClient(client, configuration);
        })
        .AddHttpMessageHandler<DetailedLoggingHandler>()  // Adicionar logging detalhado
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

        // Adicionar gw-app-key como query parameter automaticamente
        var appKey = configuration["Bb:AppKey"];
        var appKeyQueryName = configuration["Bb:AppKeyQueryName"];
        
        if (!string.IsNullOrWhiteSpace(appKey) && !string.IsNullOrWhiteSpace(appKeyQueryName))
        {
            // O gw-app-key será adicionado na URL específica do endpoint
            client.DefaultRequestHeaders.Add("X-App-Key", appKey);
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
            //UseProxy = true,
            //Proxy = new WebProxy("http://proxy:3128"),
            //UseDefaultCredentials = true,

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