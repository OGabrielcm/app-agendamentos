using System.Text.Json.Serialization;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Health;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Repositories;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var admin = args.FirstOrDefault() is "provision-user" or "reset-password";
var builder = WebApplication.CreateBuilder(admin ? [] : args);
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Default antes de iniciar a API.");

builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    options.JsonSerializerOptions.Converters.Add(new TimeOnlyJsonConverter());
});
builder.Services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = _ =>
    new BadRequestObjectResult(new ApiError("DADOS_INVALIDOS", "Dados inválidos. Confira os campos informados.")));
builder.Services.AddOptions<AgendaOptions>().BindConfiguration(AgendaOptions.SectionName).ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AgendaOptions>, AgendaOptionsValidator>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AgendaClock>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddScoped<IAgendaService, AgendaService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<AccountProvisioner>();
builder.Services.AddDataProtection();
builder.Services.AddApplicationAuthentication();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

var app = builder.Build();
if (admin)
{
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = await AdminCommands.RunAsync(args, scope.ServiceProvider.GetRequiredService<AccountProvisioner>());
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages(async context =>
{
    var code = context.HttpContext.Response.StatusCode;
    await context.HttpContext.Response.WriteAsJsonAsync(new ApiError(code == 404 ? "RECURSO_NAO_ENCONTRADO" : "REQUISICAO_INVALIDA", "Requisição não atendida."));
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.Run();

public partial class Program { }
