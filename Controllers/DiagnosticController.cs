using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace ApiGatewayBB.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DiagnosticController : ControllerBase
{
    private readonly ILogger<DiagnosticController> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public DiagnosticController(
        ILogger<DiagnosticController> logger,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    /// <summary>
    /// Testa a conectividade com a API do Banco do Brasil
    /// </summary>
    [HttpGet("test-bb-connectivity")]
    public async Task<IActionResult> TestBbConnectivity()
    {
        var requestId = Guid.NewGuid().ToString("N")[..8];
        
        _logger.LogInformation("?? [DIAG:{RequestId}] Iniciando teste de conectividade com BB", requestId);

        try
        {
            using var client = _httpClientFactory.CreateClient("BbPay");
            
            var stopwatch = Stopwatch.StartNew();
            
            // Teste simples de conectividade (pode usar HEAD ou OPTIONS se disponível)
            var testUri = new Uri("https://bbpay-arrecadacao.mtls.api.hm.bb.com.br/v1/health");
            
            using var request = new HttpRequestMessage(HttpMethod.Get, testUri);
            request.Headers.Add("X-Request-ID", requestId);

            _logger.LogInformation("?? [DIAG:{RequestId}] Enviando requisição de teste para: {Url}", requestId, testUri);

            using var response = await client.SendAsync(request);
            
            stopwatch.Stop();

            var result = new
            {
                Success = response.IsSuccessStatusCode,
                StatusCode = (int)response.StatusCode,
                StatusName = response.StatusCode.ToString(),
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                RequestId = requestId,
                Timestamp = DateTime.UtcNow,
                Headers = response.Headers.ToDictionary(h => h.Key, h => string.Join(", ", h.Value))
            };

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("? [DIAG:{RequestId}] Teste de conectividade SUCESSO em {ElapsedMs}ms", 
                    requestId, stopwatch.ElapsedMilliseconds);
                return Ok(result);
            }
            else
            {
                _logger.LogWarning("?? [DIAG:{RequestId}] Teste de conectividade FALHOU - Status: {StatusCode}", 
                    requestId, response.StatusCode);
                return BadRequest(result);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "? [DIAG:{RequestId}] Erro no teste de conectividade: {Message}", requestId, ex.Message);
            
            return StatusCode(500, new 
            { 
                Success = false,
                Error = ex.Message,
                RequestId = requestId,
                Timestamp = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Testa uma requisição completa de criação de pagamento (modo simulação)
    /// </summary>
    [HttpPost("test-payment-request")]
    public async Task<IActionResult> TestPaymentRequest([FromBody] TestPaymentRequest testRequest)
    {
        var requestId = Guid.NewGuid().ToString("N")[..8];
        
        _logger.LogInformation("?? [DIAG:{RequestId}] Iniciando teste de requisição de pagamento", requestId);

        try
        {
            using var client = _httpClientFactory.CreateClient("BbPay");
            
            var payload = new
            {
                tipoPessoa = testRequest.TipoPessoa,
                cpfCnpj = testRequest.CpfCnpj,
                debitos = testRequest.Debitos.Select(d => new
                {
                    codigoBarra = d.CodigoBarra,
                    valor = d.Valor,
                    descricao = d.Descricao
                }).ToArray()
            };

            // Construir URL completa com gw-app-key
            var appKey = _configuration["Bb:AppKey"];
            var url = $"pagamentos/guia/cartao?gw-app-key={appKey}";
            
            var stopwatch = Stopwatch.StartNew();

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("X-Request-ID", requestId);
            request.Content = JsonContent.Create(payload);

            _logger.LogInformation("?? [DIAG:{RequestId}] Enviando requisição de teste para: {Url}", requestId, 
                client.BaseAddress + url);
            _logger.LogInformation("?? [DIAG:{RequestId}] Payload: {@Payload}", requestId, payload);

            using var response = await client.SendAsync(request);
            
            stopwatch.Stop();

            var responseContent = await response.Content.ReadAsStringAsync();

            var result = new
            {
                Success = response.IsSuccessStatusCode,
                StatusCode = (int)response.StatusCode,
                StatusName = response.StatusCode.ToString(),
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                RequestId = requestId,
                Timestamp = DateTime.UtcNow,
                ResponseContent = responseContent,
                RequestPayload = payload
            };

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("? [DIAG:{RequestId}] Teste de pagamento SUCESSO em {ElapsedMs}ms", 
                    requestId, stopwatch.ElapsedMilliseconds);
                return Ok(result);
            }
            else
            {
                _logger.LogWarning("?? [DIAG:{RequestId}] Teste de pagamento FALHOU - Status: {StatusCode}, Response: {Response}", 
                    requestId, response.StatusCode, responseContent);
                return BadRequest(result);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "? [DIAG:{RequestId}] Erro no teste de pagamento: {Message}", requestId, ex.Message);
            
            return StatusCode(500, new 
            { 
                Success = false,
                Error = ex.Message,
                RequestId = requestId,
                Timestamp = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Retorna informações de configuração (sem dados sensíveis)
    /// </summary>
    [HttpGet("config-info")]
    public IActionResult GetConfigInfo()
    {
        var configInfo = new
        {
            BaseUrl = _configuration["Bb:BaseUrl"],
            TokenEndpoint = _configuration["Bb:TokenEndpoint"],
            HasClientId = !string.IsNullOrEmpty(_configuration["Bb:ClientId"]),
            HasClientSecret = !string.IsNullOrEmpty(_configuration["Bb:ClientSecret"]),
            HasAppKey = !string.IsNullOrEmpty(_configuration["Bb:AppKey"]),
            AppKeyQueryName = _configuration["Bb:AppKeyQueryName"],
            TimeoutSeconds = _configuration.GetValue("Bb:TimeoutSeconds", 30),
            UsePem = _configuration.GetValue("Bb:UsePem", false),
            ClientCertStoreLocation = _configuration["Bb:ClientCertStoreLocation"],
            ClientCertStoreName = _configuration["Bb:ClientCertStoreName"],
            HasClientCertThumbprint = !string.IsNullOrEmpty(_configuration["Bb:ClientCertThumbprint"]),
            CheckCrl = _configuration.GetValue("Bb:CheckCrl", false),
            AllowInvalidServerCertificate = _configuration.GetValue("Bb:AllowInvalidServerCertificate", false),
            LoggingLevel = _configuration["Logging:LogLevel:Default"],
            FileLoggingEnabled = _configuration.GetValue("Logging:EnableFileLogging", false)
        };

        _logger.LogInformation("?? Informações de configuração solicitadas");
        
        return Ok(configInfo);
    }
}

public class TestPaymentRequest
{
    public int TipoPessoa { get; set; } = 1;
    public string CpfCnpj { get; set; } = "12345678901";
    public List<TestDebtRequest> Debitos { get; set; } = new();
}

public class TestDebtRequest
{
    public string CodigoBarra { get; set; } = "";
    public decimal Valor { get; set; }
    public string Descricao { get; set; } = "";
}