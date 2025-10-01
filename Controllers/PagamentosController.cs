using Microsoft.AspNetCore.Mvc;
using ApiGatewayBB.Application.DTOs;
using ApiGatewayBB.Domain.Interfaces;

namespace ApiGatewayBB.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class PagamentosController : ControllerBase
{
    private readonly IPaymentGatewayService _paymentService;
    private readonly ILogger<PagamentosController> _logger;

    public PagamentosController(
        IPaymentGatewayService paymentService,
        ILogger<PagamentosController> logger)
    {
        _paymentService = paymentService ?? throw new ArgumentNullException(nameof(paymentService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Cria um link de pagamento via cartão
    /// </summary>
    /// <param name="request">Dados do pagamento</param>
    /// <param name="cancellationToken">Token de cancelamento</param>
    /// <returns>Informações do link de pagamento criado</returns>
    [HttpPost("cartao")]
    [ProducesResponseType(typeof(CardLinkResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CriarLinkCartao(
        [FromBody] CardLinkRequestDto request, 
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            _logger.LogWarning("Dados inválidos recebidos para criação de link de pagamento");
            return BadRequest(ModelState);
        }

        try
        {
            _logger.LogInformation("Iniciando criação de link de pagamento para CPF/CNPJ: {CpfCnpj}", request.CpfCnpj);
            
            var paymentRequest = request.ToEntity();
            var result = await _paymentService.CreateCardPaymentLinkAsync(paymentRequest, cancellationToken);
            var response = CardLinkResponseDto.FromEntity(result);

            return Ok(response);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Erro de comunicação ao criar link de pagamento");
            return StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "Erro de comunicação",
                Detail = "Erro ao comunicar com o serviço de pagamentos",
                Status = StatusCodes.Status502BadGateway
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao criar link de pagamento");
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Title = "Erro interno",
                Detail = "Ocorreu um erro inesperado",
                Status = StatusCodes.Status500InternalServerError
            });
        }
    }

    /// <summary>
    /// Consulta informações de um pagamento pelo código de solicitação
    /// </summary>
    /// <param name="codigoSolicitacao">Código de solicitação do pagamento</param>
    /// <param name="cancellationToken">Token de cancelamento</param>
    /// <returns>Informações do pagamento</returns>
    [HttpGet]
    [ProducesResponseType(typeof(PaymentInfoResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Consultar(
        [FromQuery] string codigoSolicitacao, 
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(codigoSolicitacao))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Parâmetro obrigatório",
                Detail = "O código de solicitação deve ser informado",
                Status = StatusCodes.Status400BadRequest
            });
        }

        try
        {
            _logger.LogInformation("Consultando pagamento com código: {CodigoSolicitacao}", codigoSolicitacao);
            
            var result = await _paymentService.GetPaymentByCodigoAsync(codigoSolicitacao, cancellationToken);
            var response = PaymentInfoResponseDto.FromEntity(result);
            
            return Ok(response);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Erro de comunicação ao consultar pagamento {CodigoSolicitacao}", codigoSolicitacao);
            return StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "Erro de comunicação",
                Detail = "Erro ao comunicar com o serviço de pagamentos",
                Status = StatusCodes.Status502BadGateway
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao consultar pagamento {CodigoSolicitacao}", codigoSolicitacao);
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Title = "Erro interno",
                Detail = "Ocorreu um erro inesperado",
                Status = StatusCodes.Status500InternalServerError
            });
        }
    }
}
