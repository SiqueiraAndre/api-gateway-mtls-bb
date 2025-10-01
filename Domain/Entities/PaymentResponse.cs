namespace ApiGatewayBB.Domain.Entities;

public sealed class PaymentResponse
{
    public string CodigoSolicitacao { get; init; } = string.Empty;
    public string LinkCartao { get; init; } = string.Empty;
}

public sealed class PaymentInfo
{
    public string CodigoSolicitacao { get; init; } = string.Empty;
    public string Situacao { get; init; } = string.Empty;
    public decimal Valor { get; init; }
}