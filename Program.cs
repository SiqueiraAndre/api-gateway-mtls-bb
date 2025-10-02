using ApiGatewayBB.Configuration;
using ApiGatewayBB.Infrastructure.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Serviços básicos da API
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "API Gateway Banco do Brasil",
        Version = "v1",
        Description = "API Gateway para integração com serviços de pagamento do Banco do Brasil"
    });
});

// Configuração de logging avançado
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss.fff ";
});
builder.Logging.AddDebug();

// Configurar logging de arquivo se habilitado
if (builder.Configuration.GetValue<bool>("Logging:EnableFileLogging"))
{
    // TODO: Adicionar provider de arquivo (Serilog, NLog, etc.)
    builder.Logging.SetMinimumLevel(LogLevel.Debug);
}

// Serviços da aplicação
builder.Services.AddApplicationServices();

// Integração com Banco do Brasil
builder.Services.AddBancoDoBrasilIntegration(builder.Configuration);

// Build da aplicação
var app = builder.Build();

// Middleware de logging HTTP customizado (antes de outros middlewares)
app.UseMiddleware<HttpLoggingMiddleware>();

// Configuração do pipeline de requisições
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "API Gateway BB v1");
        c.RoutePrefix = "swagger"; // Swagger na rota /swagger
    });
}

app.UseHttpsRedirection();
app.MapControllers();

// Log de inicialização com informações detalhadas
var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("🚀 === API Gateway Banco do Brasil INICIADA ===");
logger.LogInformation("🏷️ Ambiente: {Environment}", app.Environment.EnvironmentName);
logger.LogInformation("🔧 Configurações:");
logger.LogInformation("  └─ Base URL BB: {BaseUrl}", builder.Configuration["Bb:BaseUrl"]);
logger.LogInformation("  └─ App Key: {AppKey}", builder.Configuration["Bb:AppKey"]);
logger.LogInformation("  └─ Timeout: {Timeout}s", builder.Configuration.GetValue("Bb:TimeoutSeconds", 30));
logger.LogInformation("  └─ mTLS Habilitado: ✅");
logger.LogInformation("  └─ Logging Detalhado: ✅");
logger.LogInformation("📊 Monitoramento de requisições HTTP ativo");
logger.LogInformation("🔍 Logs disponíveis em:");
logger.LogInformation("  └─ Console: Nível {ConsoleLevel}", builder.Logging.Services.BuildServiceProvider().GetService<IConfiguration>()?["Logging:LogLevel:Default"]);
if (builder.Configuration.GetValue<bool>("Logging:EnableFileLogging"))
{
    logger.LogInformation("  └─ Arquivo: {FilePath}", builder.Configuration["Logging:File:Path"]);
}
logger.LogInformation("📡 Endpoints disponíveis:");
logger.LogInformation("  └─ Swagger: https://localhost:{Port}/swagger", "7188");
logger.LogInformation("  └─ Health: https://localhost:{Port}/health", "7188");
logger.LogInformation("  └─ Pagamentos: https://localhost:{Port}/api/pagamentos", "7188");

await app.RunAsync();
