using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Endpoints;
using Cashflow.Lancamentos.Api.Observability;
using Cashflow.Lancamentos.Api.Outbox;
using Cashflow.Lancamentos.Api.UseCases;
using Cashflow.ServiceDefaults;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.AddCashflowServiceDefaults("lancamentos", LancamentosMetrics.MeterName);

builder.Services.AddSingleton<LancamentosMetrics>();
builder.Services.AddScoped<LancamentosRepository>();
builder.Services.AddScoped<IdempotenciaRepository>();
builder.Services.AddScoped<OutboxRepository>();
builder.Services.AddScoped<RegistrarLancamentoUseCase>();
builder.Services.AddScoped<EstornarLancamentoUseCase>();
builder.Services.AddScoped<ListarLancamentosDoDiaUseCase>();
builder.Services.AddHostedService<OutboxPublisherWorker>();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    await LancamentosDatabaseMigration.ApplySchemaAsync(
        app.Services.GetRequiredService<NpgsqlDataSource>());
}

app.UseCashflowServiceDefaults();
app.MapCashflowOperationalEndpoints();
app.MapLancamentosEndpoints();

await app.RunAsync();
