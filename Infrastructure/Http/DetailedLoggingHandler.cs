using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;

namespace ApiGatewayBB.Infrastructure.Http;

public class DetailedLoggingHandler : DelegatingHandler
{
    private readonly ILogger<DetailedLoggingHandler> _logger;

    public DetailedLoggingHandler(ILogger<DetailedLoggingHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, 
        CancellationToken cancellationToken)
    {
        var requestId = GetOrCreateRequestId(request);
        var stopwatch = Stopwatch.StartNew();

        // Log detalhado da requisição HTTP externa
        await LogHttpRequestAsync(request, requestId);

        HttpResponseMessage? response = null;
        Exception? exception = null;

        try
        {
            // Enviar a requisição
            response = await base.SendAsync(request, cancellationToken);
            return response;
        }
        catch (Exception ex)
        {
            exception = ex;
            throw;
        }
        finally
        {
            stopwatch.Stop();
            
            if (response != null)
            {
                await LogHttpResponseAsync(response, requestId, stopwatch.ElapsedMilliseconds);
            }
            
            if (exception != null)
            {
                LogHttpException(exception, requestId, stopwatch.ElapsedMilliseconds);
            }
        }
    }

    private static string GetOrCreateRequestId(HttpRequestMessage request)
    {
        // Tentar obter o ID da requisição existente
        if (request.Headers.TryGetValues("X-Request-ID", out var values))
        {
            return values.First();
        }

        // Criar novo ID se não existir
        var requestId = Guid.NewGuid().ToString("N")[..8];
        request.Headers.Add("X-Request-ID", requestId);
        return requestId;
    }

    private async Task LogHttpRequestAsync(HttpRequestMessage request, string requestId)
    {
        try
        {
            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] === REQUISIÇÃO HTTP EXTERNA ===", requestId);
            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] {Method} {Uri}", requestId, request.Method, request.RequestUri);
            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] HTTP Version: {Version}", requestId, request.Version);

            // Log de headers (mascarando sensíveis)
            await LogRequestHeadersAsync(request, requestId);

            // Log do conteúdo da requisição
            if (request.Content != null)
            {
                await LogRequestContentAsync(request, requestId);
            }

            _logger.LogInformation("? [HTTP-OUT:{RequestId}] Enviando requisição...", requestId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "?? [HTTP-OUT:{RequestId}] Erro ao fazer log da requisição HTTP", requestId);
        }
    }

    private async Task LogRequestHeadersAsync(HttpRequestMessage request, string requestId)
    {
        var allHeaders = new Dictionary<string, string>();

        // Request headers
        foreach (var header in request.Headers)
        {
            var value = IsSensitiveHeader(header.Key) ? "***MASKED***" : string.Join(", ", header.Value);
            allHeaders[header.Key] = value;
        }

        // Content headers
        if (request.Content?.Headers != null)
        {
            foreach (var header in request.Content.Headers)
            {
                var value = IsSensitiveHeader(header.Key) ? "***MASKED***" : string.Join(", ", header.Value);
                allHeaders[header.Key] = value;
            }
        }

        if (allHeaders.Any())
        {
            _logger.LogDebug("?? [HTTP-OUT:{RequestId}] Headers: {@Headers}", requestId, allHeaders);
        }
    }

    private async Task LogRequestContentAsync(HttpRequestMessage request, string requestId)
    {
        try
        {
            var content = await request.Content!.ReadAsStringAsync();
            var contentType = request.Content.Headers.ContentType?.MediaType;
            var contentLength = request.Content.Headers.ContentLength ?? content.Length;

            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] Content-Type: {ContentType} | Size: {ContentLength} bytes", 
                requestId, contentType, contentLength);

            // Log do conteúdo se for JSON
            if (contentType?.Contains("application/json") == true && !string.IsNullOrEmpty(content))
            {
                var sanitizedContent = SanitizeJsonContent(content);
                _logger.LogInformation("?? [HTTP-OUT:{RequestId}] Request Body:\n{Content}", requestId, sanitizedContent);
            }
            else if (!string.IsNullOrEmpty(content) && contentLength < 1024)
            {
                // Log outros tipos de conteúdo pequenos
                _logger.LogDebug("?? [HTTP-OUT:{RequestId}] Request Body: {Content}", requestId, content);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "?? [HTTP-OUT:{RequestId}] Erro ao ler conteúdo da requisição", requestId);
        }
    }

    private async Task LogHttpResponseAsync(HttpResponseMessage response, string requestId, long elapsedMs)
    {
        try
        {
            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] === RESPOSTA HTTP RECEBIDA === (?? {ElapsedMs}ms)", requestId, elapsedMs);
            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] Status: {StatusCode} ({StatusName}) | HTTP {Version}", 
                requestId, (int)response.StatusCode, response.StatusCode, response.Version);

            // Log de headers da resposta
            await LogResponseHeadersAsync(response, requestId);

            // Log do conteúdo da resposta
            await LogResponseContentAsync(response, requestId);

            // Métricas de rede
            LogNetworkMetrics(requestId, elapsedMs, response);

            // Análise de performance
            LogPerformanceAnalysis(requestId, elapsedMs, response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "?? [HTTP-OUT:{RequestId}] Erro ao fazer log da resposta HTTP", requestId);
        }
    }

    private async Task LogResponseHeadersAsync(HttpResponseMessage response, string requestId)
    {
        var allHeaders = new Dictionary<string, string>();

        // Response headers
        foreach (var header in response.Headers)
        {
            allHeaders[header.Key] = string.Join(", ", header.Value);
        }

        // Content headers
        if (response.Content?.Headers != null)
        {
            foreach (var header in response.Content.Headers)
            {
                allHeaders[header.Key] = string.Join(", ", header.Value);
            }
        }

        if (allHeaders.Any())
        {
            _logger.LogDebug("?? [HTTP-OUT:{RequestId}] Response Headers: {@Headers}", requestId, allHeaders);
        }
    }

    private async Task LogResponseContentAsync(HttpResponseMessage response, string requestId)
    {
        try
        {
            if (response.Content == null) return;

            var contentType = response.Content.Headers.ContentType?.MediaType;
            var contentLength = response.Content.Headers.ContentLength;

            _logger.LogInformation("?? [HTTP-OUT:{RequestId}] Response Content-Type: {ContentType} | Size: {ContentLength} bytes", 
                requestId, contentType, contentLength);

            // Ler conteúdo apenas se necessário para logs
            if (ShouldLogResponseContent(response, contentType))
            {
                var content = await response.Content.ReadAsStringAsync();
                
                if (!string.IsNullOrEmpty(content))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        if (_logger.IsEnabled(LogLevel.Debug))
                        {
                            var sanitizedContent = SanitizeJsonContent(content);
                            _logger.LogDebug("?? [HTTP-OUT:{RequestId}] Success Response Body:\n{Content}", requestId, sanitizedContent);
                        }
                        else
                        {
                            _logger.LogInformation("? [HTTP-OUT:{RequestId}] Resposta de sucesso recebida (use Debug para ver conteúdo)", requestId);
                        }
                    }
                    else
                    {
                        var sanitizedContent = SanitizeJsonContent(content);
                        _logger.LogWarning("? [HTTP-OUT:{RequestId}] Error Response Body:\n{Content}", requestId, sanitizedContent);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "?? [HTTP-OUT:{RequestId}] Erro ao ler conteúdo da resposta", requestId);
        }
    }

    private void LogHttpException(Exception exception, string requestId, long elapsedMs)
    {
        switch (exception)
        {
            case HttpRequestException httpEx:
                _logger.LogError(httpEx, "?? [HTTP-OUT:{RequestId}] Erro HTTP após {ElapsedMs}ms: {Message}", 
                    requestId, elapsedMs, httpEx.Message);
                break;

            case TaskCanceledException timeoutEx when timeoutEx.InnerException is TimeoutException:
                _logger.LogError(timeoutEx, "?? [HTTP-OUT:{RequestId}] Timeout após {ElapsedMs}ms", 
                    requestId, elapsedMs);
                break;

            case TaskCanceledException cancelEx:
                _logger.LogWarning(cancelEx, "?? [HTTP-OUT:{RequestId}] Operação cancelada após {ElapsedMs}ms", 
                    requestId, elapsedMs);
                break;

            default:
                _logger.LogError(exception, "?? [HTTP-OUT:{RequestId}] Erro inesperado após {ElapsedMs}ms: {Message}", 
                    requestId, elapsedMs, exception.Message);
                break;
        }
    }

    private void LogNetworkMetrics(string requestId, long elapsedMs, HttpResponseMessage response)
    {
        var contentLength = response.Content?.Headers.ContentLength ?? 0;
        var throughput = contentLength > 0 && elapsedMs > 0 
            ? Math.Round((double)contentLength / elapsedMs * 1000 / 1024, 2) // KB/s
            : 0;

        _logger.LogInformation("?? [HTTP-OUT:{RequestId}] Network | Bytes: {ContentLength} | Throughput: {Throughput} KB/s | RTT: {ElapsedMs}ms", 
            requestId, contentLength, throughput, elapsedMs);
    }

    private void LogPerformanceAnalysis(string requestId, long elapsedMs, HttpStatusCode statusCode)
    {
        var performanceCategory = elapsedMs switch
        {
            < 100 => "?? EXCELENTE",
            < 500 => "? BOM", 
            < 1000 => "?? ACEITÁVEL",
            < 2000 => "?? LENTO",
            < 5000 => "?? MUITO LENTO",
            _ => "?? CRÍTICO"
        };

        var statusCategory = statusCode switch
        {
            HttpStatusCode.OK => "? SUCESSO",
            >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError => "?? ERRO CLIENTE",
            >= HttpStatusCode.InternalServerError => "? ERRO SERVIDOR",
            _ => "?? OUTROS"
        };

        _logger.LogInformation("?? [HTTP-OUT:{RequestId}] Performance: {PerformanceCategory} | Status: {StatusCategory} | Tempo: {ElapsedMs}ms", 
            requestId, performanceCategory, statusCategory, elapsedMs);

        // Alertas para problemas de performance
        if (elapsedMs > 5000)
        {
            _logger.LogWarning("?? [HTTP-OUT:{RequestId}] ALERTA: Requisição muito lenta ({ElapsedMs}ms) - Investigar possível problema de rede ou sobrecarga do servidor", 
                requestId, elapsedMs);
        }
    }

    private static bool ShouldLogResponseContent(HttpResponseMessage response, string? contentType)
    {
        // Log sempre para erros
        if (!response.IsSuccessStatusCode) return true;

        // Log para JSON sempre que possível  
        if (contentType?.Contains("application/json") == true) return true;

        // Log para conteúdo pequeno de texto
        var contentLength = response.Content?.Headers.ContentLength;
        return contentType?.StartsWith("text/") == true && contentLength < 1024;
    }

    private static string SanitizeJsonContent(string content)
    {
        try
        {
            // Tentar formatar como JSON
            var jsonDoc = JsonDocument.Parse(content);
            var options = new JsonSerializerOptions 
            { 
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            
            return JsonSerializer.Serialize(jsonDoc, options);
        }
        catch
        {
            // Se não for JSON válido, retorna como está
            return content;
        }
    }

    private static bool IsSensitiveHeader(string headerName)
    {
        var sensitiveHeaders = new[]
        {
            "authorization", "cookie", "set-cookie", "x-api-key", "x-auth-token",
            "client-secret", "app-key", "bearer", "basic"
        };

        return sensitiveHeaders.Any(sh => 
            headerName.ToLowerInvariant().Contains(sh));
    }
}