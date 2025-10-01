using ApiGatewayBB.Domain.Entities;

namespace ApiGatewayBB.Application.DTOs;

public sealed class CardLinkRequestDto
{
    public int TipoPessoa { get; set; }
    public string CpfCnpj { get; set; } = string.Empty;
    public List<DebitoDto> Debitos { get; set; } = new();

    public PaymentRequest ToEntity()
    {
        return new PaymentRequest
        {
            TipoPessoa = TipoPessoa,
            CpfCnpj = CpfCnpj,
            Debts = Debitos.Select(d => new Debt
            {
                CodigoBarra = d.CodigoBarra,
                Valor = d.Valor,
                Descricao = d.Descricao
            }).ToList()
        };
    }
}

public sealed class DebitoDto
{
    public string CodigoBarra { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public string Descricao { get; set; } = string.Empty;
}

public sealed class CardLinkResponseDto
{
    public string CodigoSolicitacao { get; set; } = string.Empty;
    public string LinkCartao { get; set; } = string.Empty;

    public static CardLinkResponseDto FromEntity(PaymentResponse entity)
    {
        return new CardLinkResponseDto
        {
            CodigoSolicitacao = entity.CodigoSolicitacao,
            LinkCartao = entity.LinkCartao
        };
    }
}

public sealed class PaymentInfoResponseDto
{
    public string CodigoSolicitacao { get; set; } = string.Empty;
    public string Situacao { get; set; } = string.Empty;
    public decimal Valor { get; set; }

    public static PaymentInfoResponseDto FromEntity(PaymentInfo entity)
    {
        return new PaymentInfoResponseDto
        {
            CodigoSolicitacao = entity.CodigoSolicitacao,
            Situacao = entity.Situacao,
            Valor = entity.Valor
        };
    }
}