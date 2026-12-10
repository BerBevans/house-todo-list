using HouseTodoList.Adapters;
using HouseTodoList.Core;

namespace HouseTodoList.Web;

/// <summary>
/// The composition root: the only type in this project that may use HouseTodoList.Adapters.
/// </summary>
internal static class Program
{
    /// <summary>The liveness endpoint the deploy calls on the server's loopback address.</summary>
    internal const string HealthPath = "/healthz";

    /// <summary>The configuration section listing the house's members, each with an Email and a Role.</summary>
    internal const string MembersKey = "Members";

    public static Task Main(string[] args) => BuildApp(args).RunAsync();

    /// <summary>
    /// Registers the services and builds the app. Unit tests call this directly, and may pass
    /// <paramref name="configureServices"/> to replace the clock or the handler that fetches the signing keys.
    /// </summary>
    internal static WebApplication BuildApp(string[] args, Action<IServiceCollection>? configureServices = null)
    {
        // Named after this assembly, not the entry one, so Razor Pages finds its pages when a test host builds the app.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ApplicationName = typeof(Program).Assembly.GetName().Name });
        builder.Services.AddHealthChecks();
        builder.Services.AddStorage(builder.Configuration[StorageExtensions.DatabasePathKey]);
        builder.Services.AddAccessAuthentication(builder.Configuration);
        builder.Services.AddScoped<HouseMembership>();
        builder.Services.AddRazorPages();
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        app.Services.MigrateAndSeedStorage();
        SeedMembers(app);

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<MembershipGate>(HoldingPageBranch(app));
        app.MapHealthChecks(HealthPath).AllowAnonymous();
        app.MapRazorPages();
        return app;
    }

    /// <summary>
    /// A branch of its own for the gate's holding page, built as UseExceptionHandler builds its own: routing and the
    /// page's endpoint. It starts after the gate, so the request it runs again never reaches the gate.
    /// </summary>
    private static RequestDelegate HoldingPageBranch(WebApplication app)
    {
        var branch = ((IApplicationBuilder)app).New();
        branch.UseRouting();
        branch.UseEndpoints(endpoints => endpoints.MapRazorPages());
        return branch.Build();
    }

    /// <summary>Stores the members listed in configuration. A failure is logged and thrown, so the app does not start.</summary>
    private static void SeedMembers(WebApplication app)
    {
        var configured = app.Configuration.GetSection(MembersKey).Get<List<ConfiguredMember>>() ?? [];
        using var scope = app.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Program));
        try
        {
            if (configured.Count == 0 && app.Environment.IsProduction())
            {
                throw new InvalidOperationException($"No members are configured. List them under {MembersKey}, for example {MembersKey}__0__Email and {MembersKey}__0__Role.");
            }

            var houseId = scope.ServiceProvider.GetRequiredService<IHouseRepository>().GetHouseAsync().GetAwaiter().GetResult().Id;
            new MemberSeeder(scope.ServiceProvider.GetRequiredService<IMemberRepository>()).SeedAsync(houseId, configured).GetAwaiter().GetResult();
        }
        catch (InvalidOperationException ex)
        {
            LogMembersFailed(logger, ex.Message, ex);
            throw;
        }
    }

    private static readonly Action<ILogger, string, Exception?> LogMembersFailed = LoggerMessage.Define<string>(
        LogLevel.Critical,
        new EventId(1, nameof(LogMembersFailed)),
        "The house's members could not be set up from configuration: {Problem}");
}
