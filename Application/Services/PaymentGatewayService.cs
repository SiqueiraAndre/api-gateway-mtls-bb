using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Diagnostics;
using System.Text.RegularExpressions;
using ApiGatewayBB.Domain.Entities;
using ApiGatewayBB.Domain.Interfaces;
using ApiGatewayBB.Infrastructure.Http;

namespace ApiGatewayBB.Application.Services;

public sealed class PaymentGatewayService : IPaymentGatewayService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PaymentGatewayService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public PaymentGatewayService(
        IHttpClientFactory httpClientFactory, 
        ILogger<PaymentGatewayService> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PaymentResponse> CreateCardPaymentLinkAsync(
        PaymentRequest request, 
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var client = _httpClientFactory.CreateClient(HttpClientNames.BbPay);
        
        var payload = CreatePaymentPayload(request);
        
        // Construir URL com gw-app-key como query parameter
        var uri = CreateUriWithAppKey(client, "pagamentos/guia/cartao");

        using var httpRequest = CreateHttpRequest(HttpMethod.Post, uri, payload);
        
        // Gerar ID único para rastrear essa requisição
        var requestId = Guid.NewGuid().ToString("N")[..8];
        httpRequest.Headers.Add("X-Request-ID", requestId);

        var stopwatch = Stopwatch.StartNew();
        
        await LogDetailedRequestAsync(client, httpRequest, payload, requestId);

        try
        {
            using var response = await client.SendAsync(httpRequest, cancellationToken);
            
            stopwatch.Stop();
            await LogDetailedResponseAsync(response, requestId, stopwatch.ElapsedMilliseconds, cancellationToken);
            
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<PaymentResponse>(content, JsonOptions);
            
            if (result == null)
                throw new InvalidOperationException("Resposta inválida do serviço de pagamentos");

            _logger.LogInformation("? [REQ:{RequestId}] Link de pagamento criado com sucesso. Código: {CodigoSolicitacao} | Tempo: {ElapsedMs}ms", 
                requestId, result.CodigoSolicitacao, stopwatch.ElapsedMilliseconds);
            
            return result;
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "? [REQ:{RequestId}] Erro HTTP ao criar link de pagamento: {Message} | Tempo: {ElapsedMs}ms", 
                requestId, ex.Message, stopwatch.ElapsedMilliseconds);
            LogInnerException(ex, requestId);
            throw;
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "?? [REQ:{RequestId}] Timeout ao criar link de pagamento | Tempo: {ElapsedMs}ms", 
                requestId, stopwatch.ElapsedMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "?? [REQ:{RequestId}] Erro inesperado ao criar link de pagamento | Tempo: {ElapsedMs}ms", 
                requestId, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    public async Task<PaymentInfo> GetPaymentByCodigoAsync(
        string codigoSolicitacao, 
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoSolicitacao);

        using var client = _httpClientFactory.CreateClient(HttpClientNames.BbPay);
        
        var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers
            .AddQueryString("pagamentos", "codigoSolicitacao", codigoSolicitacao);
        
        // Adicionar gw-app-key também para a consulta
        var uri = CreateUriWithAppKey(client, url);

        using var httpRequest = CreateHttpRequest(HttpMethod.Get, uri);
        
        // Gerar ID único para rastrear essa requisição
        var requestId = Guid.NewGuid().ToString("N")[..8];
        httpRequest.Headers.Add("X-Request-ID", requestId);
        
        var stopwatch = Stopwatch.StartNew();
        await LogDetailedRequestAsync(client, httpRequest, null, requestId);

        try
        {
            using var response = await client.SendAsync(httpRequest, cancellationToken);
            
            stopwatch.Stop();
            await LogDetailedResponseAsync(response, requestId, stopwatch.ElapsedMilliseconds, cancellationToken);
            response.EnsureSuccessStatusCode();
            
            var result = await response.Content.ReadFromJsonAsync<PaymentInfo>(JsonOptions, cancellationToken);
            
            if (result == null)
                throw new InvalidOperationException("Resposta inválida do serviço de consulta");

            _logger.LogInformation("? [REQ:{RequestId}] Consulta de pagamento realizada com sucesso. Código: {CodigoSolicitacao}, Situação: {Situacao} | Tempo: {ElapsedMs}ms", 
                requestId, result.CodigoSolicitacao, result.Situacao, stopwatch.ElapsedMilliseconds);
            
            return result;
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "? [REQ:{RequestId}] Erro HTTP ao consultar pagamento {CodigoSolicitacao}: {Message} | Tempo: {ElapsedMs}ms", 
                requestId, codigoSolicitacao, ex.Message, stopwatch.ElapsedMilliseconds);
            LogInnerException(ex, requestId);
            throw;
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "?? [REQ:{RequestId}] Timeout ao consultar pagamento {CodigoSolicitacao} | Tempo: {ElapsedMs}ms", 
                requestId, codigoSolicitacao, stopwatch.ElapsedMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "?? [REQ:{RequestId}] Erro inesperado ao consultar pagamento {CodigoSolicitacao} | Tempo: {ElapsedMs}ms", 
                requestId, codigoSolicitacao, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    private Uri CreateUriWithAppKey(HttpClient client, string relativePath)
    {
        // Obter configurações do cliente
        var appKey = client.DefaultRequestHeaders.GetValues("X-App-Key").FirstOrDefault();
        
        if (!string.IsNullOrWhiteSpace(appKey))
        {
            // Adicionar gw-app-key como query parameter
            var urlWithAppKey = Microsoft.AspNetCore.WebUtilities.QueryHelpers
                .AddQueryString(relativePath, "gw-app-key", appKey);
            
            return new Uri(urlWithAppKey, UriKind.Relative);
        }
        
        return new Uri(relativePath, UriKind.Relative);
    }

    private static object CreatePaymentPayload(PaymentRequest request)
    {
        return new
        {
            tipoPessoa = request.TipoPessoa,
            cpfCnpj = request.CpfCnpj,
            debitos = request.Debts.Select(d => new
            {
                codigoBarra = d.CodigoBarra,
                valor = d.Valor,
                descricao = d.Descricao
            }).ToArray()
        };
    }

    private static HttpRequestMessage CreateHttpRequest(HttpMethod method, Uri uri, object? content = null)
    {
        var request = new HttpRequestMessage(method, uri)
        {
            Version = HttpVersion.Version11,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };

        if (content != null)
        {
            request.Content = JsonContent.Create(content);
        }

        return request;
    }

    private async Task LogDetailedRequestAsync(HttpClient client, HttpRequestMessage request, object payload, string requestId)
    {
        try
        {
            var fullUrl = client.BaseAddress != null && request.RequestUri != null
                ? new Uri(client.BaseAddress, request.RequestUri).ToString()
                : request.RequestUri?.ToString();

            _logger.LogInformation("?? [REQ:{RequestId}] === REQUISIÇÃO INICIADA ===", requestId);
            _logger.LogInformation("?? [REQ:{RequestId}] URL: {Method} {Url}", requestId, request.Method, fullUrl);
            
            // Log dos Headers (sem dados sensíveis)
            if (request.Headers.Any())
            {
                var sanitizedHeaders = request.Headers
                    .Where(h => !h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
                    .Select(h => $"{h.Key}: {string.Join(", ", h.Value)}")
                    .ToList();
                
                if (sanitizedHeaders.Any())
                {
                    _logger.LogDebug("?? [REQ:{RequestId}] Request Headers: {@Headers}", requestId, sanitizedHeaders);
                }
            }

            // Log do Content Headers
            if (request.Content?.Headers.Any() == true)
            {
                var contentHeaders = request.Content.Headers
                    .Select(h => $"{h.Key}: {string.Join(", ", h.Value)}")
                    .ToList();
                
                _logger.LogDebug("?? [REQ:{RequestId}] Content Headers: {@ContentHeaders}", requestId, contentHeaders);
            }

            // Log do Payload (mascarando dados sensíveis)
            if (payload != null)
            {
                var payloadJson = JsonSerializer.Serialize(payload, new JsonSerializerOptions 
                { 
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
                
                // Mascarar CPF/CNPJ para privacidade
                var sanitizedPayload = payloadJson.Replace(
                    Regex.Match(payloadJson, @"""cpfCnpj""\s*:\s*""(\d+)""").Groups[1].Value,
                    "***" + Regex.Match(payloadJson, @"""cpfCnpj""\s*:\s*""(\d+)""").Groups[1].Value[^3..]
                );
                
                _logger.LogInformation("?? [REQ:{RequestId}] Payload:\n{Payload}", requestId, sanitizedPayload);
            }

            _logger.LogInformation("? [REQ:{RequestId}] Enviando requisição para BB Pay API...", requestId);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "?? [REQ:{RequestId}] Erro ao fazer log detalhado da requisição", requestId);
        }
    }

    private async Task LogDetailedResponseAsync(HttpResponseMessage response, string requestId, long elapsedMs, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("?? [REQ:{RequestId}] === RESPOSTA RECEBIDA === (?? {ElapsedMs}ms)", requestId, elapsedMs);
            _logger.LogInformation("?? [REQ:{RequestId}] Status: {StatusCode} ({StatusCodeName})", 
                requestId, (int)response.StatusCode, response.StatusCode);

            // Log dos Response Headers (sem dados sensíveis)
            if (response.Headers.Any())
            {
                var responseHeaders = response.Headers
                    .Select(h => $"{h.Key}: {string.Join(", ", h.Value)}")
                    .ToList();
                
                _logger.LogDebug("?? [REQ:{RequestId}] Response Headers: {@Headers}", requestId, responseHeaders);
            }

            // Informações de rede e performance
            _logger.LogInformation("?? [REQ:{RequestId}] Versão HTTP: {Version} | Tamanho: {ContentLength} bytes", 
                requestId, response.Version, response.Content.Headers.ContentLength ?? 0);

            // Log do conteúdo da resposta
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            
            if (response.IsSuccessStatusCode)
            {
                // Para sucesso, apenas log estruturado sem dados sensíveis
                _logger.LogInformation("? [REQ:{RequestId}] Resposta de sucesso recebida", requestId);
                
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    // Log completo apenas em modo Debug
                    _logger.LogDebug("?? [REQ:{RequestId}] Response Body:\n{ResponseBody}", requestId, responseContent);
                }
            }
            else
            {
                // Para erro, sempre logar o conteúdo
                _logger.LogWarning("? [REQ:{RequestId}] Resposta de erro:\n{ErrorContent}", requestId, responseContent);
            }

            // Métricas de performance
            LogPerformanceMetrics(requestId, elapsedMs, response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "?? [REQ:{RequestId}] Erro ao fazer log detalhado da resposta", requestId);
        }
    }

    private void LogPerformanceMetrics(string requestId, long elapsedMs, HttpStatusCode statusCode)
    {
        var performanceLevel = elapsedMs switch
        {
            < 1000 => "?? RÁPIDO",
            < 3000 => "?? NORMAL", 
            < 5000 => "?? LENTO",
            _ => "?? MUITO LENTO"
        };

        _logger.LogInformation("?? [REQ:{RequestId}] Performance: {PerformanceLevel} | Tempo: {ElapsedMs}ms | Status: {StatusCode}", 
            requestId, performanceLevel, elapsedMs, statusCode);
    }

    private void LogInnerException(Exception ex, string requestId)
    {
        if (ex.InnerException != null)
        {
            _logger.LogError(ex.InnerException, "?? [REQ:{RequestId}] Exceção interna: {Message}", requestId, ex.InnerException.Message);
        }
    }
}