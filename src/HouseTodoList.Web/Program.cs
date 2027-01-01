using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.AspNetCore.DataProtection;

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

    /// <summary>The folder, beside the database file, that holds the Data Protection keys.</summary>
    internal const string KeysFolderName = "keys";

    /// <summary>Fixed, so the keys don't depend on where the app is installed.</summary>
    internal const string DataProtectionApplicationName = "HouseTodoList";

    /// <summary>The framework's key for the app's endpoint route builder, which UseRouting reads from the builder's properties.</summary>
    private const string GlobalEndpointRouteBuilderKey = "__GlobalEndpointRouteBuilder";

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
        var keysFolder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(builder.Configuration[StorageExtensions.DatabasePathKey]!))!, KeysFolderName);
        builder.Services.AddDataProtection().SetApplicationName(DataProtectionApplicationName).PersistKeysToFileSystem(new DirectoryInfo(keysFolder));
        builder.Services.AddAccessAuthentication(builder.Configuration);
        builder.Services.AddScoped<HouseMembership>();
        builder.Services.AddScoped<AddJob>();
        builder.Services.AddScoped<AddArea>();
        builder.Services.AddScoped<RenameArea>();
        builder.Services.AddScoped<EditJob>();
        builder.Services.AddRazorPages();
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        try
        {
            app.Services.MigrateAndSeedStorage();
            EnsureKeyRing(app, keysFolder);
            SeedMembers(app);
        }
        catch
        {
            // The console logger writes from a background thread. Disposing it writes what it still holds before the process ends.
            ((IDisposable)app).Dispose();
            throw;
        }

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.Use(next => new MembershipGate(next, HoldingPageBranch(app)).InvokeAsync);
        app.MapHealthChecks(HealthPath).AllowAnonymous();
        app.MapRazorPages();
        return app;
    }

    /// <summary>
    /// A branch of its own for the gate's holding page, built as UseExceptionHandler builds its own: routing and an
    /// empty set of endpoints of its own. It is given the app's global endpoint route builder, so it matches the
    /// endpoints the app maps (here the holding page) and maps none itself. It starts after the gate, so the
    /// request it runs again never reaches the gate. It is built when the app's pipeline is built, once every
    /// endpoint is mapped, because routing takes the list of endpoint data sources when it is built.
    /// </summary>
    private static RequestDelegate HoldingPageBranch(WebApplication app)
    {
        var main = (IApplicationBuilder)app;
        var branch = main.New();
        branch.Properties[GlobalEndpointRouteBuilderKey] = main.Properties.TryGetValue(GlobalEndpointRouteBuilderKey, out var global) ? global : app;
        branch.UseRouting();
        branch.UseEndpoints(_ => { });
        return branch.Build();
    }

    /// <summary>
    /// Makes the key ring exist by protecting a throwaway value, so an unusable keys folder fails now rather than
    /// on the first form. The failure is logged with the folder's full path and thrown.
    /// </summary>
    private static void EnsureKeyRing(WebApplication app, string keysFolder)
    {
        try
        {
            app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(DataProtectionApplicationName).Protect("startup check");
        }
        catch (Exception ex)
        {
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Program));
            LogKeysFailed(logger, keysFolder, ex);
            throw new InvalidOperationException($"The Data Protection keys folder {keysFolder} could not be used. The inner exception says why.", ex);
        }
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

    private static readonly Action<ILogger, string, Exception?> LogKeysFailed = LoggerMessage.Define<string>(
        LogLevel.Critical,
        new EventId(2, nameof(LogKeysFailed)),
        "The Data Protection keys folder {KeysFolder} could not be used.");

    private static readonly Action<ILogger, string, Exception?> LogMembersFailed = LoggerMessage.Define<string>(
        LogLevel.Critical,
        new EventId(1, nameof(LogMembersFailed)),
        "The house's members could not be set up from configuration: {Problem}");
}
