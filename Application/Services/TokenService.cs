using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ApiGatewayBB.Domain.Interfaces;
using ApiGatewayBB.Infrastructure.Http;
using Microsoft.Extensions.Caching.Memory;

namespace ApiGatewayBB.Application.Services;

public sealed class TokenService : ITokenService
{
    private readonly IMemoryCache _cache;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TokenService> _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    
    private const string CacheKey = "bbpay_token";

    public TokenService(
        IMemoryCache cache, 
        IHttpClientFactory httpClientFactory, 
        IConfiguration configuration, 
        ILogger<TokenService> logger)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        if (TryGetCachedToken(out var cachedToken))
        {
            _logger.LogDebug("Token obtido do cache, expira em: {ExpiresAt}", cachedToken.ExpiresAt);
            return cachedToken.AccessToken;
        }

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            // Double-check pattern
            if (TryGetCachedToken(out cachedToken))
            {
                _logger.LogDebug("Token obtido do cache após lock, expira em: {ExpiresAt}", cachedToken.ExpiresAt);
                return cachedToken.AccessToken;
            }

            return await RequestNewTokenAsync(cancellationToken);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private bool TryGetCachedToken(out TokenResult token)
    {
        if (_cache.TryGetValue<TokenResult>(CacheKey, out token!) && 
            token.ExpiresAt > DateTime.UtcNow.AddSeconds(30))
        {
            return true;
        }

        token = null!;
        return false;
    }

    private async Task<string> RequestNewTokenAsync(CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient(HttpClientNames.BbAuth);
        
        var tokenEndpoint = GetRequiredConfig("Bb:TokenEndpoint");
        var clientId = GetRequiredConfig("Bb:ClientId");
        var clientSecret = GetRequiredConfig("Bb:ClientSecret");
        var scope = _configuration["Bb:Scope"] ?? "bbpay-arrecadacao.requisicao bbpay-arrecadacao.info";

        using var request = CreateTokenRequest(tokenEndpoint, clientId, clientSecret, scope);
        
        _logger.LogInformation("Solicitando novo token de acesso");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Falha na obtenção do token. Status: {StatusCode}, Resposta: {Response}", 
                    response.StatusCode, errorContent);
                response.EnsureSuccessStatusCode();
            }

            var tokenData = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
            if (tokenData == null)
                throw new InvalidOperationException("Resposta inválida do servidor de tokens");

            var accessToken = tokenData.RootElement.GetProperty("access_token").GetString()
                ?? throw new InvalidOperationException("Access token não encontrado na resposta");
            
            var expiresIn = tokenData.RootElement.GetProperty("expires_in").GetInt32();

            var tokenResult = new TokenResult
            {
                AccessToken = accessToken,
                ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn)
            };

            // Cache por um tempo menor que a validade para renovar antecipadamente
            var cacheExpiration = TimeSpan.FromSeconds(Math.Max(expiresIn - 60, 10));
            _cache.Set(CacheKey, tokenResult, cacheExpiration);
            
            _logger.LogInformation("Token obtido com sucesso. Expira em {ExpiresIn}s", expiresIn);
            
            return accessToken;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Solicitação de token cancelada");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao solicitar token");
            throw;
        }
    }

    private string GetRequiredConfig(string key)
    {
        return _configuration[key] ?? throw new InvalidOperationException($"Configuração obrigatória não encontrada: {key}");
    }

    private static HttpRequestMessage CreateTokenRequest(
        string tokenEndpoint, 
        string clientId, 
        string clientSecret, 
        string scope)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint);
        
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.Add("cache-control", "no-cache");

        var formData = new Dictionary<string, string>
        {
            { "grant_type", "client_credentials" },
            { "client_id", clientId },
            { "client_secret", clientSecret },
            { "scope", scope }
        };

        request.Content = new FormUrlEncodedContent(formData);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

        return request;
    }

    private sealed class TokenResult
    {
        public string AccessToken { get; init; } = string.Empty;
        public DateTime ExpiresAt { get; init; }
    }
}