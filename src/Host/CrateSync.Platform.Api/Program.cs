using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using CrateSync.Platform.Reports.Application.Delivery;
using CrateSync.Platform.Reports.Infrastructure.Delivery;
using CrateSync.Platform.Reports.Application.Recipients;
using CrateSync.Platform.Reports.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CrateSync.Platform.Reports.Application.RunReport;
using CrateSync.Platform.Reports.Infrastructure.Read;
using CrateSync.Platform.Reports.Infrastructure.Export;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Api.Activity;
using CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Background;
using CrateSync.Platform.Api.Orchestration;
using CrateSync.Platform.IntegrationContracts.Sales;
using CrateSync.Platform.Api.ExceptionHandling;
using CrateSync.Platform.Api.Tenancy;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Behaviors;
using CrateSync.Platform.BuildingBlocks.Infrastructure;
using CrateSync.Platform.Catalog.Application;
using CrateSync.Platform.Catalog.Infrastructure;
using CrateSync.Platform.Dashboard.Application;
using CrateSync.Platform.Dashboard.Infrastructure;
using CrateSync.Platform.Finance.Application;
using CrateSync.Platform.Finance.Infrastructure;
using CrateSync.Platform.Invoicing.Application;
using CrateSync.Platform.Invoicing.Infrastructure;
using CrateSync.Platform.Identity.Infrastructure;
using CrateSync.Platform.InboundLogistics.Application;
using CrateSync.Platform.InboundLogistics.Infrastructure;
using CrateSync.Platform.Inventory.Application;
using CrateSync.Platform.Inventory.Infrastructure;
using CrateSync.Platform.Sales.Application;
using CrateSync.Platform.Sales.Infrastructure;
using CrateSync.Platform.Tenancy.Application;
using CrateSync.Platform.Tenancy.Infrastructure;
using CrateSync.Platform.TradingPartners.Application;
using CrateSync.Platform.TradingPartners.Infrastructure;
using CrateSync.Platform.Warehousing.Application;
using CrateSync.Platform.Warehousing.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();

var webBaseUrl =
    builder.Configuration["Web:BaseUrl"]
    ?? "http://localhost:5173";

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "CrateSyncWeb",
        policy =>
            policy
                .WithOrigins(webBaseUrl)
                .AllowAnyHeader()
                .AllowAnyMethod());
});

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(
        JwtBearerDefaults.AuthenticationScheme,
        options =>
        {
            options.Authority =
                builder.Configuration[
                    "Identity:Authority"]
                ?? "https://localhost:7201";

            options.Audience =
                builder.Configuration[
                    "Identity:Audience"]
                ?? "cratesync.api";

            options.RequireHttpsMetadata = true;
            options.MapInboundClaims = false;

            options.TokenValidationParameters =
                new TokenValidationParameters
                {
                    NameClaimType = "name",
                    RoleClaimType =
                        CrateSyncClaimTypes.Role
                };
        });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy =
        new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();

    options.AddPolicy(
        AuthorizationPolicies.SuperAdmin,
        policy =>
            policy.RequireClaim(
                CrateSyncClaimTypes.PlatformRole,
                "SuperAdmin"));

    options.AddPolicy(
        AuthorizationPolicies.TenantAdmin,
        policy =>
            policy.AddRequirements(
                new TenantAdminRequirement()));
});

builder.Services.AddScoped<BackgroundReportTenant>();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<ICurrentTenantAccessService, CurrentTenantAccessService>();
builder.Services.AddScoped<ISalesCreditOverrideAuthorization, SalesCreditOverrideAuthorization>();
builder.Services.AddScoped<IAuthorizationHandler, TenantAdminAuthorizationHandler>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddBuildingBlocksInfrastructure(builder.Configuration);
builder.Services.AddCrateSyncIdentityApiInfrastructure(builder.Configuration);
builder.Services.AddCatalogApplication();
builder.Services.AddCatalogInfrastructure(builder.Configuration);

builder.Services.AddTradingPartnersApplication();
builder.Services.AddTradingPartnersInfrastructure(builder.Configuration);

builder.Services.AddWarehousingApplication();
builder.Services.AddWarehousingInfrastructure(builder.Configuration);

builder.Services.AddInboundLogisticsApplication();
builder.Services.AddInboundLogisticsInfrastructure(builder.Configuration);

builder.Services.AddInventoryApplication();
builder.Services.AddInventoryInfrastructure(builder.Configuration);

builder.Services.AddSalesApplication();
builder.Services.AddSalesInfrastructure(builder.Configuration);
builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddHostedService<OutboxRetentionWorker>();
builder.Services.AddSingleton<DailyReportWorker>();
builder.Services.AddHostedService<DailyReportWorker>(services => services.GetRequiredService<DailyReportWorker>());

builder.Services.AddScoped<ProfitabilityReportService>();
builder.Services.AddDashboardApplication();
builder.Services.AddDashboardInfrastructure();
builder.Services.AddScoped<ReportReader>();
builder.Services.AddScoped<IReportReader, FinancialReportReader>();
builder.Services.AddScoped<IReportWorkbook, ReportWorkbook>();
builder.Services.AddDbContext<ReportsDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("CrateSync")
            ?? throw new InvalidOperationException("Connection string 'CrateSync' was not found."),
        sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "reports")));
builder.Services.AddScoped<IReportRecipientStore, ReportRecipientStore>();
builder.Services.AddScoped<IReportEmailSender, MailKitReportEmailSender>();
builder.Services.AddScoped<IReportEmailSettings, ReportEmailSettings>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("report-email-test", limiter =>
    {
        limiter.PermitLimit = 5;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddFinanceApplication();
builder.Services.AddFinanceInfrastructure(builder.Configuration);

builder.Services.AddInvoicingApplication();
builder.Services.AddInvoicingInfrastructure(builder.Configuration);
builder.Services.AddScoped<INotificationHandler<SalesOrderFulfilledIntegrationEvent>, SalesOrderInvoiceIssuanceHandler>();

builder.Services.AddTenancyApplication();
builder.Services.AddTenancyInfrastructure(builder.Configuration);

builder.Services.AddTransient(
    typeof(IPipelineBehavior<,>),
    typeof(ValidationBehavior<,>));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();

app.UseHttpsRedirection();
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("CrateSyncWeb");

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        Application = "CrateSync.Platform",
        Status = "Running"
    });
}).AllowAnonymous();

app.MapGet("/health", () =>
{
    return Results.Ok(new
    {
        Status = "Healthy"
    });
}).AllowAnonymous();

app.MapGet("/health/ready", async (
    ISqlConnectionFactory connectionFactory,
    CancellationToken cancellationToken) =>
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeout.CancelAfter(TimeSpan.FromSeconds(5));

    try
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(timeout.Token);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        command.CommandTimeout = 5;
        await command.ExecuteScalarAsync(timeout.Token);
        return Results.Ok(new { Status = "Ready" });
    }
    catch (Exception) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Json(new { Status = "NotReady" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();

app.UseMiddleware<TenantValidationMiddleware>();
app.UseMiddleware<TenantActivityMiddleware>();

app.MapControllers();

app.Run();

public partial class Program;
