using Agendamentos.Api.Operations;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Communications;
using Agendamentos.Api.AI;
using System.Text.Json.Serialization;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Health;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Services;
using Agendamentos.Api.Seed;
using Agendamentos.Api.Mcp;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var migrate = args.FirstOrDefault() == "migrate";
var admin = args.FirstOrDefault() is "provision-user" or "reset-password" or "grant-account-admin" or "record-operation" or "set-company-pilot" or "seed-staging" or "validate-staging" or PresentationDemoCommand.CommandName;
var builder = WebApplication.CreateBuilder(admin || migrate ? [] : args);
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Default antes de iniciar a API.");

if (Environment.GetEnvironmentVariable("PORT") is string configuredPort)
{
    if (!int.TryParse(configuredPort, out var port) || port is < 1 or > 65535) throw new InvalidOperationException("PORT inválida.");
    builder.WebHost.UseUrls($"http://*:{port}");
}
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (origins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
    uri.GetLeftPart(UriPartial.Authority) != origin || (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback))))
    throw new InvalidOperationException("Cors:AllowedOrigins deve conter origens HTTPS exatas (HTTP somente em localhost).");
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
{
    if (origins.Length > 0) policy.WithOrigins(origins).WithHeaders("Authorization", "Content-Type", "X-Agenda-Request").AllowCredentials().WithMethods("GET", "POST", "PUT", "DELETE");
}));

builder.Services.AddHttpContextAccessor();
builder.Services.AddTrustedProxies();
builder.Services.AddRouting(options => options.ConstraintMap["frontend"] = typeof(FrontendPathConstraint));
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
builder.Services.AddSingleton(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var environment = services.GetRequiredService<IHostEnvironment>();
    var enabled = StagingSyntheticSeedCommand.IsAllowed(
        [StagingSyntheticSeedCommand.ValidationCommandName, StagingSyntheticSeedCommand.ConfirmationArgument],
        StagingSyntheticSeedCommand.ReadContext(configuration, environment)) &&
        StagingSyntheticSeedCommand.IsDatabaseConfigurationSafe(configuration.GetConnectionString("Default"),
            configuration["SyntheticStaging:DatabaseHost"], configuration["AgendaAssistant:Enabled"]);
    return new SyntheticStagingActivity(services.GetRequiredService<TimeProvider>(), enabled);
});
builder.Services.AddScoped<AgendaClock>();
builder.Services.AddScoped<AccountProvisioner>();
builder.Services.AddOptions<AccountEmailOptions>().BindConfiguration("Email").ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AccountEmailOptions>, AccountEmailOptionsValidator>();
if (builder.Configuration["Email:Transport"] == "provider")
    builder.Services.AddHttpClient<IEmailTransport, ResendEmailTransport>()
        .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30))
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
else
    builder.Services.AddSingleton<IEmailTransport, LocalAccountEmailTransport>();
builder.Services.AddScoped<AccountMessageQueue>();
builder.Services.AddScoped<AccountMessageDispatcher>();
builder.Services.AddHostedService<AccountMessageWorker>();
builder.Services.AddOptions<SignupOptions>().BindConfiguration("Signup").ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<SignupOptions>, SignupOptionsValidator>();
builder.Services.AddScoped<SignupService>();
builder.Services.AddScoped<SignupCleanup>();
builder.Services.AddHostedService<SignupCleanupWorker>();
builder.Services.AddScoped<AccountMessageRetention>();
builder.Services.AddHostedService<AccountMessageRetentionWorker>();
builder.Services.AddScoped<StagingSyntheticSeed>();
builder.Services.AddScoped<PresentationDemoSeed>();
builder.Services.AddScoped<PersonalDataExportService>();
builder.Services.AddScoped<Agendamentos.Api.Privacy.PrivacyInventoryService>();
builder.Services.AddScoped<PersonalAuditService>();
builder.Services.AddScoped<ProfessionalAuditService>();
builder.Services.AddScoped<CompanyService>();
builder.Services.AddScoped<PlanEntitlementService>();
builder.Services.AddScoped<FinancialTermsService>();
builder.Services.AddScoped<BookingFinancialSnapshotService>();
builder.Services.AddScoped<ManualBookingReceiptService>();
builder.Services.AddScoped<PersonalExpenseService>();
builder.Services.AddScoped<ProfessionalFinanceSummaryService>();
builder.Services.AddScoped<ProfessionalPaymentSettingsService>();
builder.Services.AddScoped<ProfessionalProfileService>();
builder.Services.AddScoped<WorkingHoursService>();
builder.Services.AddScoped<PersonalTimeBlockService>();
builder.Services.AddScoped<CompanyPaidCycleService>();
builder.Services.AddScoped<PersonalPaidCycleService>();
builder.Services.AddScoped<Agendamentos.Api.Privacy.AccountErasureService>();
builder.Services.AddScoped<CompanyOperationalDataExportService>();
builder.Services.AddScoped<CompanyPilotAdministration>();
builder.Services.AddScoped<CompanyInvitationService>();
builder.Services.AddScoped<MembershipExitPolicy>();
builder.Services.AddScoped<MembershipExitService>();
builder.Services.AddHostedService<MembershipExitWorker>();
builder.Services.AddScoped<CompanyOnboardingService>();
builder.Services.AddScoped<ContextCustomerService>();
builder.Services.AddScoped<CustomerDuplicateReviewService>();
builder.Services.AddScoped<ContextServiceService>();
builder.Services.AddScoped<ContextBookingService>();
builder.Services.AddScoped<BookingProposalHoldPolicy>();
builder.Services.AddScoped<BookingChangeProposalService>();
builder.Services.AddHostedService<BookingProposalExpiryWorker>();
builder.Services.AddScoped<NotificationPlanner>();
builder.Services.AddSingleton<ILocalNotificationSink, DatabaseLocalNotificationSink>();
builder.Services.AddScoped<LocalNotificationDispatcher>();
builder.Services.AddScoped<NotificationManagementService>();
builder.Services.AddHostedService<LocalNotificationWorker>();
builder.Services.AddScoped<CompanyBookingService>();
builder.Services.AddScoped<CompanyBookingExceptionPreviewService>();
builder.Services.AddScoped<CompanyBookingExceptionProposalService>();
builder.Services.AddHostedService<CompanyBookingExceptionExpiryWorker>();
builder.Services.AddScoped<SeriesCancellationService>();
builder.Services.AddScoped<SeriesProposalService>();
builder.Services.AddScoped<CompanyClosurePreviewService>();
builder.Services.AddScoped<CompanyAuditService>();
builder.Services.AddScoped<CustomerBookingLinkService>();
builder.Services.AddScoped<MyContextCalendarService>();
builder.Services.AddOptions<AgendaAssistantOptions>().BindConfiguration("AgendaAssistant").ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AgendaAssistantOptions>, AgendaAssistantOptionsValidator>();
builder.Services.AddSingleton<AgendaAssistantQuota>();
builder.Services.AddScoped<AgendaAssistantService>();
builder.Services.AddScoped<IMcpTool, FinanceSummaryTool>();
builder.Services.AddScoped<IMcpTool, LoyalCustomersTool>();
builder.Services.AddScoped<IMcpTool, CreateBookingTool>();
builder.Services.AddScoped<McpServer>();
builder.Services.AddOptions<AnthropicRouterOptions>().BindConfiguration(AnthropicRouterOptions.Section).ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AnthropicRouterOptions>, AnthropicRouterOptionsValidator>();
builder.Services.AddSingleton<LocalKeywordRouter>();
builder.Services.AddSingleton<IAssistantModelQuota, AuditAssistantModelQuota>();
builder.Services.AddSingleton<IAssistantToolRouter>(AnthropicToolRouter.Create);
builder.Services.AddScoped<AssistantChatService>();
builder.Services.AddHttpClient<IAgendaAssistantModel, OllamaAgendaAssistantModel>()
    .ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
builder.Services.AddDataProtection();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ApiCounters>();
builder.Services.AddScoped<OperationsService>();
builder.Services.AddApplicationAuthentication();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

var app = builder.Build();
if (migrate)
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    return;
}
if (admin)
{
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = args[0] is "seed-staging" or "validate-staging"
        ? await StagingSyntheticSeedCommand.RunAsync(args, scope.ServiceProvider.GetRequiredService<StagingSyntheticSeed>(),
            app.Configuration, app.Environment)
        : args[0] == PresentationDemoCommand.CommandName
        ? await PresentationDemoCommand.RunAsync(args, scope.ServiceProvider.GetRequiredService<PresentationDemoSeed>())
        : args[0] == "set-company-pilot"
        ? await CompanyPilotCommand.RunAsync(args, scope.ServiceProvider.GetRequiredService<CompanyPilotAdministration>())
        : args[0] == "record-operation"
        ? await OperationCommand.RunAsync(scope.ServiceProvider.GetRequiredService<OperationsService>())
        : args[0] == "grant-account-admin"
        ? await GrantAccountAdmin.RunAsync(args, scope.ServiceProvider.GetRequiredService<AccountAdministration>())
        : await AdminCommands.RunAsync(args, scope.ServiceProvider.GetRequiredService<AccountProvisioner>());
    return;
}
app.UseExceptionHandler();
app.UseForwardedHeaders();
app.UseRailwayEdgeClientAddress();
var stagingActivity = app.Services.GetRequiredService<SyntheticStagingActivity>();
if (stagingActivity.Enabled)
    app.Use(async (context, next) =>
    {
        if (!context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
            stagingActivity.RecordActivity();
        await next(context);
    });
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/v2/financeiro") ||
        context.Request.Path.StartsWithSegments("/api/v2/particular/despesas") ||
        context.Request.Path.StartsWithSegments("/api/v2/administracao"))
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
    await next(context);
});
app.UseStatusCodePages(async context =>
{
    var code = context.HttpContext.Response.StatusCode;
    await context.HttpContext.Response.WriteAsJsonAsync(new ApiError(code == 404 ? "RECURSO_NAO_ENCONTRADO" : "REQUISICAO_INVALIDA", "Requisição não atendida."));
});
app.Use(async (context, next) =>
{
    var counters = context.RequestServices.GetRequiredService<ApiCounters>();
    counters.Request();
    try { await next(context); if (context.Response.StatusCode >= 500) counters.Failure(); }
    catch (Exception error)
    {
        if (error is not OperationCanceledException && (error is not BusinessException business || business.Status >= 500)) counters.Failure();
        throw;
    }
});
app.UseFrontendHosting();
app.UseRouting();
app.UseMiddleware<AccountFeatureGuard>();
app.UseMiddleware<Agendamentos.Api.Privacy.PrivacyInventoryResponseCache>();
app.UseMiddleware<CompanyBookingExceptionResponseCache>();
app.UseMiddleware<PersonalAuditResponseCache>();
app.UseMiddleware<ProfessionalAuditResponseCache>();
app.UseMiddleware<CompanyOperationalDataExportResponseCache>();
app.UseCors("Frontend");
app.UseMiddleware<BrowserRequestGuard>();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true) context.Response.Headers.CacheControl = "no-store";
    await next(context);
});
app.UseRateLimiter();
app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.MapFrontend();
app.Run();

public partial class Program { }
