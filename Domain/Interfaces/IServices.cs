using ApiGatewayBB.Domain.Entities;

namespace ApiGatewayBB.Domain.Interfaces;

public interface IPaymentGatewayService
{
    Task<PaymentResponse> CreateCardPaymentLinkAsync(PaymentRequest request, CancellationToken cancellationToken = default);
    Task<PaymentInfo> GetPaymentByCodigoAsync(string codigoSolicitacao, CancellationToken cancellationToken = default);
}

public interface ITokenService
{
    Task<string> GetTokenAsync(CancellationToken cancellationToken = default);
}