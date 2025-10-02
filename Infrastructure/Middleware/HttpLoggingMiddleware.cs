using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace ApiGatewayBB.Infrastructure.Middleware;

public class HttpLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<HttpLoggingMiddleware> _logger;

    public HttpLoggingMiddleware(RequestDelegate next, ILogger<HttpLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var requestId = Guid.NewGuid().ToString("N")[..8];
        context.Items["RequestId"] = requestId;

        var stopwatch = Stopwatch.StartNew();

        // Log da requisição recebida
        await LogRequestAsync(context, requestId);

        // Capturar a response
        var originalResponseBodyStream = context.Response.Body;
        using var responseBodyStream = new MemoryStream();
        context.Response.Body = responseBodyStream;

        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "?? [REQ:{RequestId}] Erro não tratado na requisição", requestId);
            throw;
        }
        finally
        {
            stopwatch.Stop();
            
            // Log da resposta
            await LogResponseAsync(context, requestId, stopwatch.ElapsedMilliseconds);

            // Copiar resposta de volta para o stream original
            responseBodyStream.Seek(0, SeekOrigin.Begin);
            await responseBodyStream.CopyToAsync(originalResponseBodyStream);
            context.Response.Body = originalResponseBodyStream;
        }
    }

    private async Task LogRequestAsync(HttpContext context, string requestId)
    {
        try
        {
            var request = context.Request;
            
            _logger.LogInformation("?? [REQ:{RequestId}] Nova requisição: {Method} {Path}", 
                requestId, request.Method, request.Path + request.QueryString);

            // Log dos headers (exceto sensíveis)
            var sanitizedHeaders = request.Headers
                .Where(h => !IsSensitiveHeader(h.Key))
                .Select(h => $"{h.Key}: {string.Join(", ", h.Value)}")
                .ToList();

            if (sanitizedHeaders.Any())
            {
                _logger.LogDebug("?? [REQ:{RequestId}] Request Headers: {@Headers}", requestId, sanitizedHeaders);
            }

            // Log do body (se aplicável)
            if (request.ContentLength > 0 && request.ContentType?.Contains("application/json") == true)
            {
                request.EnableBuffering();
                var body = await ReadRequestBodyAsync(request);
                
                if (!string.IsNullOrEmpty(body))
                {
                    var sanitizedBody = SanitizeRequestBody(body);
                    _logger.LogInformation("?? [REQ:{RequestId}] Request Body:\n{Body}", requestId, sanitizedBody);
                }
                
                request.Body.Position = 0;
            }

            // Informações do cliente
            _logger.LogDebug("?? [REQ:{RequestId}] Client IP: {ClientIP} | User-Agent: {UserAgent}", 
                requestId, 
                GetClientIpAddress(context),
                request.Headers.UserAgent.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "?? [REQ:{RequestId}] Erro ao fazer log da requisição", requestId);
        }
    }

    private async Task LogResponseAsync(HttpContext context, string requestId, long elapsedMs)
    {
        try
        {
            var response = context.Response;
            
            _logger.LogInformation("?? [REQ:{RequestId}] Resposta enviada: {StatusCode} | ?? {ElapsedMs}ms", 
                requestId, response.StatusCode, elapsedMs);

            // Métricas de performance
            LogPerformanceMetrics(requestId, elapsedMs, response.StatusCode);

            // Log do response body (se aplicável)
            if (response.ContentType?.Contains("application/json") == true)
            {
                var responseBody = await ReadResponseBodyAsync(context.Response);
                
                if (!string.IsNullOrEmpty(responseBody))
                {
                    if (response.StatusCode >= 200 && response.StatusCode < 300)
                    {
                        _logger.LogDebug("?? [REQ:{RequestId}] Response Body:\n{Body}", requestId, responseBody);
                    }
                    else
                    {
                        _logger.LogWarning("? [REQ:{RequestId}] Error Response Body:\n{Body}", requestId, responseBody);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "?? [REQ:{RequestId}] Erro ao fazer log da resposta", requestId);
        }
    }

    private static async Task<string> ReadRequestBodyAsync(HttpRequest request)
    {
        using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }

    private static async Task<string> ReadResponseBodyAsync(HttpResponse response)
    {
        response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(response.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        response.Body.Seek(0, SeekOrigin.Begin);
        return body;
    }

    private static string SanitizeRequestBody(string body)
    {
        try
        {
            var jsonDoc = JsonDocument.Parse(body);
            var options = new JsonWriterOptions { Indented = true };
            
            using var stream = new MemoryStream();
            using var writer = new Utf8JsonWriter(stream, options);
            
            SanitizeJsonElement(writer, jsonDoc.RootElement);
            writer.Flush();
            
            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch
        {
            // Se não for JSON válido, retorna como está
            return body;
        }
    }

    private static void SanitizeJsonElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    if (IsSensitiveProperty(property.Name))
                    {
                        writer.WriteString(property.Name, "***MASKED***");
                    }
                    else
                    {
                        writer.WritePropertyName(property.Name);
                        SanitizeJsonElement(writer, property.Value);
                    }
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    SanitizeJsonElement(writer, item);
                }
                writer.WriteEndArray();
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool IsSensitiveHeader(string headerName)
    {
        var sensitiveHeaders = new[] 
        { 
            "authorization", "cookie", "x-api-key", "x-auth-token",
            "client-secret", "app-key"
        };
        
        return sensitiveHeaders.Contains(headerName.ToLowerInvariant());
    }

    private static bool IsSensitiveProperty(string propertyName)
    {
        var sensitiveProperties = new[] 
        { 
            "password", "senha", "cpfcnpj", "cpf", "cnpj", 
            "token", "secret", "key", "auth"
        };
        
        return sensitiveProperties.Any(sp => 
            propertyName.ToLowerInvariant().Contains(sp));
    }

    private static string GetClientIpAddress(HttpContext context)
    {
        var ipAddress = context.Connection.RemoteIpAddress?.ToString();
        
        // Verificar headers de proxy
        if (context.Request.Headers.ContainsKey("X-Forwarded-For"))
        {
            ipAddress = context.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0];
        }
        else if (context.Request.Headers.ContainsKey("X-Real-IP"))
        {
            ipAddress = context.Request.Headers["X-Real-IP"].FirstOrDefault();
        }

        return ipAddress ?? "Unknown";
    }

    private void LogPerformanceMetrics(string requestId, long elapsedMs, int statusCode)
    {
        var performanceLevel = elapsedMs switch
        {
            < 100 => "?? MUITO RÁPIDO",
            < 500 => "? RÁPIDO",
            < 1000 => "?? NORMAL",
            < 2000 => "?? LENTO",
            < 5000 => "?? MUITO LENTO",
            _ => "?? CRÍTICO"
        };

        var statusCategory = statusCode switch
        {
            >= 200 and < 300 => "? SUCESSO",
            >= 300 and < 400 => "?? REDIRECIONAMENTO", 
            >= 400 and < 500 => "? ERRO CLIENTE",
            >= 500 => "?? ERRO SERVIDOR",
            _ => "? DESCONHECIDO"
        };

        _logger.LogInformation("?? [REQ:{RequestId}] Métricas | Performance: {PerformanceLevel} | Status: {StatusCategory} | Tempo: {ElapsedMs}ms", 
            requestId, performanceLevel, statusCategory, elapsedMs);
    }
}

public static class HttpLoggingMiddlewareExtensions
{
    public static IApplicationBuilder UseHttpLogging(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<HttpLoggingMiddleware>();
    }
}