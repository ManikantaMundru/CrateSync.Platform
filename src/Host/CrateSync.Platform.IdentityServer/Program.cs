using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Identity.Infrastructure;
using CrateSync.Platform.IdentityServer;
using CrateSync.Platform.IdentityServer.Services;

var builder =
    WebApplication.CreateBuilder(args);

builder.Services
    .AddCrateSyncIdentityInfrastructure(
        builder.Configuration);

builder.Services
    .AddCrateSyncIdentityServer(
        builder.Configuration,
        builder.Environment);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseIdentityServer();
app.UseAuthorization();

app.MapRazorPages();

app.MapGet(
    "/health",
    () => Results.Ok(
        new
        {
            Application =
                "CrateSync.Platform.IdentityServer",
            Status = "Healthy"
        }));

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

using (var scope = app.Services.CreateScope())
{
    var seeder =
        scope.ServiceProvider
            .GetRequiredService<
                BootstrapSuperAdminSeeder>();

    await seeder.SeedAsync();
}

app.Run();

public partial class Program;
