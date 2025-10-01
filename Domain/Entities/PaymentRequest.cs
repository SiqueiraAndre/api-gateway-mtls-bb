namespace ApiGatewayBB.Domain.Entities;

public sealed class PaymentRequest
{
    public int TipoPessoa { get; init; }
    public string CpfCnpj { get; init; } = string.Empty;
    public IReadOnlyList<Debt> Debts { get; init; } = Array.Empty<Debt>();
}

public sealed class Debt
{
    public string CodigoBarra { get; init; } = string.Empty;
    public decimal Valor { get; init; }
    public string Descricao { get; init; } = string.Empty;
}