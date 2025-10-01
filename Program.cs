using ApiGatewayBB.Configuration;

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

// Configuração de logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Logging.SetMinimumLevel(LogLevel.Debug);

// Serviços da aplicação
builder.Services.AddApplicationServices();

// Integração com Banco do Brasil
builder.Services.AddBancoDoBrasilIntegration(builder.Configuration);

// Build da aplicação
var app = builder.Build();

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

// Log de inicialização
var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("API Gateway Banco do Brasil iniciada. Ambiente: {Environment}", app.Environment.EnvironmentName);

await app.RunAsync();
