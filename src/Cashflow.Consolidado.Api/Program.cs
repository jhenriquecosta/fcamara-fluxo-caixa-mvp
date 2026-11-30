using Cashflow.Consolidado.Api.Data;
using Cashflow.Consolidado.Api.Endpoints;
using Cashflow.Consolidado.Api.Messaging;
using Cashflow.Consolidado.Api.Observability;
using Cashflow.Consolidado.Api.UseCases;
using Cashflow.ServiceDefaults;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.AddCashflowServiceDefaults("consolidado", ConsolidadoMetrics.MeterName);

builder.Services.AddSingleton<ConsolidadoMetrics>();
builder.Services.AddScoped<ConsolidadoRepository>();
builder.Services.AddScoped<ProjetarMovimentoUseCase>();
builder.Services.AddScoped<ConsultarConsolidadoDoDiaUseCase>();
builder.Services.AddHostedService<LancamentoEventConsumerWorker>();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    await ConsolidadoDatabaseMigration.ApplySchemaAsync(
        app.Services.GetRequiredService<NpgsqlDataSource>());
}

app.UseCashflowServiceDefaults();
app.MapCashflowOperationalEndpoints();
app.MapConsolidadoEndpoints();

await app.RunAsync();
