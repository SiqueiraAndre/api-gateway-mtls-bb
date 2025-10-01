using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
        var uri = new Uri("pagamentos/guia/cartao", UriKind.Relative);

        using var httpRequest = CreateHttpRequest(HttpMethod.Post, uri, payload);
        
        LogRequest(client, httpRequest);

        try
        {
            using var response = await client.SendAsync(httpRequest, cancellationToken);
            
            await LogResponseAsync(response, cancellationToken);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<PaymentResponse>(content, JsonOptions);
            
            if (result == null)
                throw new InvalidOperationException("Resposta inválida do serviço de pagamentos");

            _logger.LogInformation("Link de pagamento criado com sucesso. Código: {CodigoSolicitacao}", result.CodigoSolicitacao);
            return result;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Erro HTTP ao criar link de pagamento: {Message}", ex.Message);
            LogInnerException(ex);
            throw;
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            _logger.LogError(ex, "Timeout ao criar link de pagamento");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao criar link de pagamento");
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
        var uri = new Uri(url, UriKind.Relative);

        using var httpRequest = CreateHttpRequest(HttpMethod.Get, uri);
        
        LogRequest(client, httpRequest);

        try
        {
            using var response = await client.SendAsync(httpRequest, cancellationToken);
            
            await LogResponseAsync(response, cancellationToken);
            response.EnsureSuccessStatusCode();
            
            var result = await response.Content.ReadFromJsonAsync<PaymentInfo>(JsonOptions, cancellationToken);
            
            if (result == null)
                throw new InvalidOperationException("Resposta inválida do serviço de consulta");

            _logger.LogInformation("Consulta de pagamento realizada com sucesso. Código: {CodigoSolicitacao}, Situação: {Situacao}", 
                result.CodigoSolicitacao, result.Situacao);
            
            return result;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Erro HTTP ao consultar pagamento {CodigoSolicitacao}: {Message}", codigoSolicitacao, ex.Message);
            LogInnerException(ex);
            throw;
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            _logger.LogError(ex, "Timeout ao consultar pagamento {CodigoSolicitacao}", codigoSolicitacao);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao consultar pagamento {CodigoSolicitacao}", codigoSolicitacao);
            throw;
        }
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

    private void LogRequest(HttpClient client, HttpRequestMessage request)
    {
        try
        {
            var fullUrl = client.BaseAddress != null && request.RequestUri != null
                ? new Uri(client.BaseAddress, request.RequestUri).ToString()
                : request.RequestUri?.ToString();

            _logger.LogInformation("Enviando requisição: {Method} {Url}", request.Method, fullUrl);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Erro ao fazer log da requisição");
        }
    }

    private async Task LogResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var contentLength = response.Content.Headers.ContentLength ?? 0;
            _logger.LogInformation("Resposta recebida - Status: {StatusCode}, Tamanho: {ContentLength} bytes", 
                (int)response.StatusCode, contentLength);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Conteúdo da resposta de erro: {ErrorContent}", errorContent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Erro ao fazer log da resposta");
        }
    }

    private void LogInnerException(Exception ex)
    {
        if (ex.InnerException != null)
        {
            _logger.LogError(ex.InnerException, "Exceção interna: {Message}", ex.InnerException.Message);
        }
    }
}