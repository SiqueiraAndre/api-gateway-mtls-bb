using System.Net.Http.Headers;
using System.Web;
using ApiGatewayBB.Domain.Interfaces;

namespace ApiGatewayBB.Infrastructure.Http;

public sealed class BbAuthHandler : DelegatingHandler
{
    private readonly ITokenService _tokenService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BbAuthHandler> _logger;

    public BbAuthHandler(
        ITokenService tokenService, 
        IConfiguration configuration, 
        ILogger<BbAuthHandler> logger)
    {
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, 
        CancellationToken cancellationToken)
    {
        await AttachAuthorizationAsync(request);
        AttachAcceptHeader(request);
        AttachAppKeyQueryParameter(request);

        return await base.SendAsync(request, cancellationToken);
    }

    private async Task AttachAuthorizationAsync(HttpRequestMessage request)
    {
        try
        {
            // Não propaga o cancellation token original para evitar timeouts prematuros
            var token = await _tokenService.GetTokenAsync(CancellationToken.None);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            
            _logger.LogDebug("Token de acesso anexado à requisição");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao obter token de acesso");
            throw;
        }
    }

    private static void AttachAcceptHeader(HttpRequestMessage request)
    {
        if (!request.Headers.Accept.Any())
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }
    }

    private void AttachAppKeyQueryParameter(HttpRequestMessage request)
    {
        var appKeyParamName = _configuration["Bb:AppKeyQueryName"] ?? "gw-app-key";
        var appKey = _configuration["Bb:AppKey"] ?? _configuration["Bb:GwDevAppKey"];
        
        if (string.IsNullOrEmpty(appKey) || request.RequestUri == null)
            return;

        var uriBuilder = new UriBuilder(request.RequestUri);
        var query = HttpUtility.ParseQueryString(uriBuilder.Query);
        query[appKeyParamName] = appKey;
        uriBuilder.Query = query.ToString();
        request.RequestUri = uriBuilder.Uri;
    }
}