# ?? API Gateway Banco do Brasil

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet)]()
[![C#](https://img.shields.io/badge/C%23-12.0-239120?style=flat-square&logo=c-sharp)]()
[![License](https://img.shields.io/badge/License-MIT-green?style=flat-square)]()
[![Build Status](https://img.shields.io/badge/Build-Passing-brightgreen?style=flat-square)]()

API Gateway robusta e escalável para integração com os serviços de pagamento do Banco do Brasil, implementada seguindo os princípios de **Clean Architecture** e **Clean Code**.

## ?? Índice

- [Visão Geral](#-visão-geral)
- [Arquitetura](#-arquitetura)
- [Tecnologias e Padrões](#-tecnologias-e-padrões)
- [Configuração e Instalação](#-configuração-e-instalação)
- [Documentação da API](#-documentação-da-api)
- [Segurança](#-segurança)
- [Estrutura do Projeto](#-estrutura-do-projeto)
- [Exemplos de Uso](#-exemplos-de-uso)
- [Monitoramento e Logs](#-monitoramento-e-logs)
- [Contribuição](#-contribuição)

## ?? Visão Geral

Esta API Gateway serve como um intermediário seguro entre aplicações cliente e os serviços de pagamento do Banco do Brasil, oferecendo:

- **?? Autenticação OAuth 2.0** com renovação automática de tokens
- **??? Comunicação mTLS** com certificados digitais
- **? Performance otimizada** com cache inteligente
- **?? Logging estruturado** para observabilidade
- **?? Resiliência** com tratamento robusto de erros
- **?? Documentação OpenAPI/Swagger** completa

## ??? Arquitetura

A aplicação segue os princípios da **Clean Architecture**, garantindo:

```
???????????????????????????????????????????????????????????
?                    Presentation Layer                   ?
?              (Controllers, DTOs, Swagger)               ?
???????????????????????????????????????????????????????????
?                   Application Layer                     ?
?              (Services, Use Cases, Mapping)             ?
???????????????????????????????????????????????????????????
?                    Domain Layer                         ?
?              (Entities, Interfaces, Models)             ?
???????????????????????????????????????????????????????????
?                 Infrastructure Layer                    ?
?         (HTTP Clients, Security, Configuration)         ?
???????????????????????????????????????????????????????????
```

### Princípios Aplicados

- ? **SOLID Principles**
- ? **Dependency Inversion**
- ? **Separation of Concerns**
- ? **Single Responsibility**
- ? **Interface Segregation**

## ??? Tecnologias e Padrões

### Stack Principal
- **Framework**: .NET 8.0 / ASP.NET Core
- **Linguagem**: C# 12.0
- **Documentação**: Swagger/OpenAPI
- **Cache**: In-Memory Cache
- **Logging**: Microsoft.Extensions.Logging

### Padrões de Design Implementados

| Padrão | Descrição | Localização |
|--------|-----------|-------------|
| **Repository Pattern** | Abstração de acesso a dados | `Domain/Interfaces` |
| **Factory Pattern** | Criação de HttpClients | `Infrastructure/Http` |
| **Strategy Pattern** | Carregamento de certificados | `Infrastructure/Security` |
| **Decorator Pattern** | Middleware de autenticação | `Infrastructure/Http/BbAuthHandler` |
| **Singleton Pattern** | Cache de tokens | `Application/Services/TokenService` |

### Melhores Práticas

- ?? **Secure by Design**: mTLS, OAuth 2.0, validação de certificados
- ?? **Dependency Injection**: IoC Container nativo do .NET
- ?? **Async/Await**: Programação assíncrona para alta performance
- ??? **Exception Handling**: Tratamento centralizado e estruturado
- ?? **Structured Logging**: Logs correlacionados e observáveis
- ? **Input Validation**: Validação robusta de entrada
- ?? **Resource Management**: Uso adequado de `using` e `IDisposable`

## ?? Configuração e Instalação

### Pré-requisitos

- **.NET 8.0 SDK** ou superior
- **Visual Studio 2022** ou **VS Code**
- **Certificado Digital** (PFX, PEM ou Certificate Store)

### 1. Clone do Repositório

```bash
git clone https://github.com/seu-usuario/apigatewaybb.git
cd apigatewaybb
```

### 2. Configuração de Certificados

Crie a estrutura de diretórios para certificados:

```bash
mkdir certificates
mkdir certificates/client
mkdir certificates/ca
```

Organize seus certificados seguindo esta estrutura:

```
certificates/
??? client/                             # Certificados cliente (mTLS)
?   ??? client.crt                      # Certificado público
?   ??? client.key                      # Chave privada
?   ??? client.pfx                      # Certificado + chave (formato PKCS#12)
??? ca/                                 # Certificate Authorities (opcional)
    ??? bb-root-ca.crt                  # CA raiz do Banco do Brasil
    ??? bb-intermediate-ca.crt          # CA intermediária
```

### 3. Configuração da Aplicação

Edite o arquivo `appsettings.json`:

```json
{
  "Bb": {
    "BaseUrl": "https://bbpay-arrecadacao.mtls.api.hm.bb.com.br/v1/",
    "TokenEndpoint": "https://oauth.hm.bb.com.br/oauth/token",
    "ClientId": "seu_client_id",
    "ClientSecret": "seu_client_secret",
    "AppKey": "sua_app_key",
    "TimeoutSeconds": 30,
    
    // Opção 1: Certificado PEM (Recomendado para Linux/macOS)
    "UsePem": true,
    "ClientCertPemCrtPath": "certificates/client/client.crt",
    "ClientCertPemKeyPath": "certificates/client/client.key",
    "ClientCertPemKeyPassword": "senha_se_chave_encriptada",
    
    // Opção 2: Certificado PFX (Recomendado para Windows)
    "ClientCertPath": "certificates/client/client.pfx",
    "ClientCertPassword": "senha_do_certificado",
    
    // Opção 3: Certificate Store (Windows)
    "ClientCertThumbprint": "ABCD1234...",
    "ClientCertStoreLocation": "CurrentUser",
    "ClientCertStoreName": "My"
  }
}
```

### 4. Execução

```bash
dotnet restore
dotnet build
dotnet run
```

A API estará disponível em: `https://localhost:7188`

Documentação Swagger: `https://localhost:7188/swagger`

## ?? Documentação da API

### Endpoints Disponíveis

#### ?? Criar Link de Pagamento

```http
POST /api/pagamentos/cartao
Content-Type: application/json

{
  "tipoPessoa": 1,
  "cpfCnpj": "12345678901",
  "debitos": [
    {
      "codigoBarra": "123456789012345678901234567890123456789012345678",
      "valor": 100.50,
      "descricao": "Taxa de serviço"
    }
  ]
}
```

**Resposta:**
```json
{
  "codigoSolicitacao": "ABC123DEF456",
  "linkCartao": "https://pagamento.bb.com.br/link/ABC123DEF456"
}
```

#### ?? Consultar Pagamento

```http
GET /api/pagamentos?codigoSolicitacao=ABC123DEF456
```

**Resposta:**
```json
{
  "codigoSolicitacao": "ABC123DEF456",
  "situacao": "PAGO",
  "valor": 100.50
}
```

### Status Codes

| Código | Descrição |
|--------|-----------|
| `200` | Sucesso |
| `400` | Dados inválidos |
| `401` | Não autorizado |
| `404` | Não encontrado |
| `502` | Erro de comunicação com BB |
| `504` | Timeout |
| `500` | Erro interno |

## ?? Segurança

### Autenticação OAuth 2.0

A API implementa o fluxo **Client Credentials** do OAuth 2.0:

```mermaid
sequenceDiagram
    participant Client as Cliente
    participant API as API Gateway
    participant Auth as BB OAuth
    participant BB as BB Pay API

    Client->>API: POST /api/pagamentos/cartao
    API->>Auth: POST /oauth/token (Basic Auth)
    Auth-->>API: access_token + expires_in
    API->>BB: POST /pagamentos/guia/cartao (Bearer Token)
    BB-->>API: payment_link
    API-->>Client: payment_response
```

### Comunicação mTLS

- **Autenticação mútua** com certificados X.509
- **Validação de cadeia** de certificados
- **Suporte multiplataforma** (Windows, Linux, macOS)
- **Fallback automático** entre formatos (PEM ? PFX ? Store)

### Gerenciamento de Certificados

A aplicação suporta múltiplos formatos de certificados com fallback automático:

1. **PEM** (`.crt` + `.key`) - Recomendado para Linux/macOS
2. **PFX/PKCS#12** (`.pfx`) - Recomendado para Windows
3. **Certificate Store** - Integração com Windows Certificate Store

### Características de Segurança

- ?? **TLS 1.2+** obrigatório
- ??? **Certificate Pinning** opcional
- ?? **Token caching** seguro com expiração
- ?? **Audit logging** para compliance
- ?? **Sanitização** de logs sensíveis

## ?? Estrutura do Projeto

```
ApiGatewayBB/
??? ?? certificates/                    # ?? Certificados digitais
?   ??? ?? client/                      # Certificados cliente (mTLS)
?   ?   ??? client.crt                  # Certificado público PEM
?   ?   ??? client.key                  # Chave privada PEM
?   ?   ??? client.pfx                  # Certificado PKCS#12
?   ??? ?? ca/                          # Certificate Authorities
?       ??? bb-root-ca.crt
?       ??? bb-intermediate-ca.crt
??? ?? Domain/                          # Camada de Domínio
?   ??? ?? Entities/                    # Entidades de negócio
?   ?   ??? PaymentRequest.cs
?   ?   ??? PaymentResponse.cs
?   ??? ?? Interfaces/                  # Contratos do domínio
?       ??? IServices.cs
??? ?? Application/                     # Camada de Aplicação
?   ??? ?? DTOs/                        # Data Transfer Objects
?   ?   ??? PaymentDTOs.cs
?   ??? ?? Services/                    # Serviços de aplicação
?       ??? PaymentGatewayService.cs
?       ??? TokenService.cs
??? ?? Infrastructure/                  # Camada de Infraestrutura
?   ??? ?? Http/                        # Configuração HTTP
?   ?   ??? BbAuthHandler.cs
?   ?   ??? HttpClientConfiguration.cs
?   ??? ?? Security/                    # Segurança e certificados
?       ??? CertificateLoader.cs
??? ?? Controllers/                     # Camada de Apresentação
?   ??? PagamentosController.cs
??? ?? Configuration/                   # Configurações e DI
?   ??? DependencyInjectionExtensions.cs
??? Program.cs                          # Ponto de entrada
??? appsettings.json                    # Configurações
??? README.md                           # Documentação
```

### ?? Boas Práticas para Certificados

#### Organização por Ambiente
```
certificates/
??? client/
?   ??? development/
?   ?   ??? client.crt
?   ?   ??? client.key
?   ?   ??? client.pfx
?   ??? staging/
?   ?   ??? client.crt
?   ?   ??? client.key
?   ?   ??? client.pfx
?   ??? production/
?       ??? client.crt
?       ??? client.key
?       ??? client.pfx
??? ca/
    ??? bb-root-ca.crt
    ??? bb-intermediate-ca.crt
```

#### Segurança dos Certificados
- ? **Nunca commite** certificados no Git (`.gitignore`)
- ? **Permissões restritivas** (600 para chaves privadas)
- ? **Backup seguro** em vault/HSM em produção
- ? **Rotação regular** conforme política de segurança
- ? **Monitoramento** de expiração

## ?? Exemplos de Uso

### Cliente C#

```csharp
public class PaymentClient
{
    private readonly HttpClient _httpClient;

    public PaymentClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> CreatePaymentLinkAsync(PaymentRequest request)
    {
        var response = await _httpClient.PostAsJsonAsync("/api/pagamentos/cartao", request);
        response.EnsureSuccessStatusCode();
        
        var result = await response.Content.ReadFromJsonAsync<PaymentResponse>();
        return result.LinkCartao;
    }
}
```

### Cliente JavaScript

```javascript
async function createPaymentLink(paymentData) {
    const response = await fetch('/api/pagamentos/cartao', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(paymentData)
    });

    if (!response.ok) {
        throw new Error(`HTTP error! status: ${response.status}`);
    }

    const result = await response.json();
    return result.linkCartao;
}
```

### cURL

```bash
curl -X POST "https://localhost:7188/api/pagamentos/cartao" \
     -H "Content-Type: application/json" \
     -d '{
       "tipoPessoa": 1,
       "cpfCnpj": "12345678901",
       "debitos": [{
         "codigoBarra": "123456789012345678901234567890123456789012345678",
         "valor": 100.50,
         "descricao": "Taxa de serviço"
       }]
     }'
```

## ?? Monitoramento e Logs

### Estrutura de Logs

A aplicação gera logs estruturados para facilitar monitoramento:

```json
{
  "timestamp": "2024-01-15T10:30:00.000Z",
  "level": "Information",
  "message": "Link de pagamento criado com sucesso",
  "properties": {
    "CodigoSolicitacao": "ABC123DEF456",
    "CpfCnpj": "***78901",
    "Valor": 100.50,
    "RequestId": "REQ-123456"
  }
}
```

### Métricas Importantes

- ?? **Tempo de resposta** das APIs do BB
- ?? **Taxa de retry** por timeout
- ?? **Taxa de sucesso** das transações
- ?? **Renovações de token** OAuth
- ?? **Throughput** de requisições

### Health Checks

```http
GET /health
```

Retorna o status da aplicação e dependências externas.

## ?? Performance e Otimizações

### Cache Strategy

- **Token OAuth**: Cache com renovação automática 30s antes da expiração
- **Configurações**: Singleton pattern para configurações estáticas
- **HttpClient**: Reutilização via HttpClientFactory

### Async Programming

- **100% Async**: Todas as operações I/O são assíncronas
- **CancellationToken**: Suporte a cancelamento de operações
- **ConfigureAwait(false)**: Otimização de context switching

### Resource Management

- **Disposable Pattern**: Gestão adequada de recursos
- **Connection Pooling**: Reutilização de conexões HTTP
- **Memory Efficiency**: Minimal allocation patterns

## ?? Testes e Qualidade

### Estratégia de Testes

```
Tests/
??? ?? Unit/                    # Testes unitários
?   ??? Services/
?   ??? Controllers/
??? ?? Integration/             # Testes de integração
?   ??? Http/
?   ??? Security/
??? ?? E2E/                     # Testes end-to-end
    ??? Scenarios/
```

### Code Quality

- **Nullable Reference Types** habilitado
- **Code Analysis** com regras customizadas
- **SonarQube** compliance
- **EditorConfig** para consistência

## ?? CI/CD e Deploy

### Pipeline Sugerido

```yaml
stages:
  - build
  - test
  - security-scan
  - deploy-staging
  - integration-tests
  - deploy-production

build:
  script:
    - dotnet restore
    - dotnet build --no-restore
    - dotnet test --no-build

security-scan:
  script:
    - dependency-check
    - static-code-analysis
    - vulnerability-scan
```

### Configurações de Ambiente

| Ambiente | URL Base | Certificado | Observações |
|----------|----------|-------------|-------------|
| **Development** | `localhost:7188` | Self-signed | Swagger habilitado |
| **Staging** | `api-staging.empresa.com` | Let's Encrypt | Logs detalhados |
| **Production** | `api.empresa.com` | Certificado válido | Logs auditoria |

## ?? Troubleshooting

### Problemas Comuns

#### ?? Erro de Certificado

```
System.Security.Authentication.AuthenticationException: The remote certificate is invalid according to the validation procedure
```

**Solução**: Verificar configuração `AllowInvalidServerCertificate` em desenvolvimento.

#### ?? Token Expirado

```
HTTP 401 Unauthorized
```

**Solução**: O token é renovado automaticamente. Verificar configurações de OAuth.

#### ?? Timeout de Conexão

```
System.Threading.Tasks.TaskCanceledException: The operation was canceled
```

**Solução**: Ajustar `TimeoutSeconds` no appsettings.json.

#### ?? Certificado Não Encontrado

```
InvalidOperationException: Não foi possível carregar o certificado de cliente
```

**Solução**: 
1. Verificar se os arquivos existem no diretório `certificates/client/`
2. Verificar permissões de leitura dos arquivos
3. Validar configurações no `appsettings.json`

### Logs para Investigação

```bash
# Habilitar logs detalhados
export ASPNETCORE_ENVIRONMENT=Development
export Logging__LogLevel__Default=Debug
```

## ?? Contribuição

### Como Contribuir

1. **Fork** o repositório
2. Crie uma **branch** para sua feature (`git checkout -b feature/nova-funcionalidade`)
3. **Commit** suas mudanças (`git commit -m 'Add: nova funcionalidade'`)
4. **Push** para a branch (`git push origin feature/nova-funcionalidade`)
5. Abra um **Pull Request**

### Padrões de Commit

```
feat: nova funcionalidade
fix: correção de bug
docs: atualização de documentação
style: formatação, sem mudança de código
refactor: refatoração de código
test: adição ou correção de testes
chore: atualizações de dependências
```

### Code Review Checklist

- [ ] ? Segue os princípios SOLID
- [ ] ? Testes unitários incluídos
- [ ] ? Documentação atualizada
- [ ] ? Logs estruturados implementados
- [ ] ? Tratamento de erro adequado
- [ ] ? Performance analisada
- [ ] ? Segurança validada

## ?? Suporte

### Contatos

- **Tech Lead**: [seu-email@empresa.com](mailto:seu-email@empresa.com)
- **DevOps**: [devops@empresa.com](mailto:devops@empresa.com)
- **Documentação**: [Wiki Interno](https://wiki.empresa.com/apigateway-bb)

### Links Úteis

- ?? [Documentação Banco do Brasil](https://developers.bb.com.br)
- ?? [Microsoft .NET Documentation](https://docs.microsoft.com/dotnet/)
- ??? [Clean Architecture Guide](https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html)

---

## ?? Licença

Este projeto está licenciado sob a [MIT License](LICENSE) - veja o arquivo LICENSE para detalhes.

---

## ?? Reconhecimentos

Desenvolvido seguindo as melhores práticas da indústria e padrões de **Clean Code** e **Clean Architecture**.

**Tecnologias e Padrões Demonstrados:**
- ? Clean Architecture & SOLID Principles
- ?? Enterprise Security (mTLS, OAuth 2.0)
- ? High Performance & Scalability
- ?? Observability & Monitoring
- ??? Resilience & Error Handling
- ?? Comprehensive Documentation
- ?? Testability & Quality Assurance

---

**Última atualização**: Janeiro 2024  
**Versão da API**: v1.0.0  
**Compatibilidade**: .NET 8.0+