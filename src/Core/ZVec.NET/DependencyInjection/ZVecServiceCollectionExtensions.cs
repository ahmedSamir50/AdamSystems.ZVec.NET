using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZVec.NET.Mapping;

namespace ZVec.NET.DependencyInjection;

/// <summary>
/// Extension methods for registering ZVec services in an <see cref="IServiceCollection"/>.
/// </summary>
public static class ZVecServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="IZvecFactory"/> as a singleton service and initializes it
    /// from the <c>ZVec</c> configuration section.
    /// </summary>
    public static IServiceCollection AddZVec(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddZVec(configuration.GetSection(ZVecDefaults.GlobalOptions.ConfigurationSection));
    }

    /// <summary>
    /// Registers the <see cref="IZvecFactory"/> as a singleton service and initializes it
    /// from the supplied configuration section.
    /// </summary>
    public static IServiceCollection AddZVec(this IServiceCollection services, IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);

        services.AddOptions<ZVecOptions>().Configure(options => ApplyConfiguration(options, section));
        return services.AddZVecCore();
    }

    /// <summary>
    /// Registers the <see cref="IZvecFactory"/> as a singleton service and initializes it.
    /// </summary>
    public static IServiceCollection AddZVec(
        this IServiceCollection services,
        Action<ZVecOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (configure is not null)
            services.Configure(configure);

        return services.AddZVecCore();
    }

    /// <summary>
    /// Registers an <see cref="IZvecCollection"/> as a keyed singleton service.
    /// </summary>
    public static IServiceCollection AddZVecCollection(
        this IServiceCollection services,
        string serviceKey,
        Action<ZVecCollectionRegistrationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(serviceKey);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddKeyedSingleton(serviceKey, (sp, key) =>
        {
            var factory = sp.GetRequiredService<IZvecFactory>();
            var regOptions = new ZVecCollectionRegistrationOptions();
            configure(regOptions);
            return OpenCollection(factory, regOptions);
        });

        return services;
    }

    /// <summary>
    /// Registers <see cref="IZvecCollection{T}"/> as a singleton (and keyed by the mapped collection name).
    /// Schema defaults to <see cref="ZVecCollectionSchemaBuilder.From{T}"/> when not supplied.
    /// </summary>
    /// <typeparam name="T">Mapped document type.</typeparam>
    public static IServiceCollection AddZVecCollection<
        [DynamicallyAccessedMembers(
            DynamicallyAccessedMemberTypes.PublicProperties |
            DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T
    >(
        this IServiceCollection services,
        Action<ZVecCollectionRegistrationOptions> configure)
        where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var model = ZVecTypeModel.Get<T>();
        var serviceKey = model.CollectionName;

        services.AddSingleton<IZvecCollection<T>>(sp =>
        {
            var factory = sp.GetRequiredService<IZvecFactory>();
            var regOptions = new ZVecCollectionRegistrationOptions();
            configure(regOptions);

            // Create / OpenOrCreate need a schema; Open loads schema from on-disk metadata.
            if (regOptions.OpenMode != ZVecCollectionOpenMode.OpenOnly)
                regOptions.Schema ??= ZVecCollectionSchemaBuilder.From<T>().Build();

            var untyped = OpenCollection(factory, regOptions);
            return new ZVecCollection<T>(untyped);
        });

        services.AddKeyedSingleton<IZvecCollection<T>>(serviceKey, (sp, _) =>
            sp.GetRequiredService<IZvecCollection<T>>());

        services.AddKeyedSingleton<IZvecCollection>(serviceKey, (sp, _) =>
            sp.GetRequiredService<IZvecCollection<T>>().Untyped);

        return services;
    }

    private static IZvecCollection OpenCollection(IZvecFactory factory, ZVecCollectionRegistrationOptions regOptions)
    {
        if (string.IsNullOrWhiteSpace(regOptions.Path))
            throw new ArgumentException(ZVecDefaults.Errors.CollectionPathRequired, nameof(regOptions));

        var options = regOptions.ResolveOptions();
        switch (regOptions.OpenMode)
        {
            case ZVecCollectionOpenMode.OpenOnly:
                return factory.Open(regOptions.Path, options);

            case ZVecCollectionOpenMode.CreateOnly:
                if (regOptions.Schema is null)
                    throw new ArgumentException(ZVecDefaults.Errors.CollectionSchemaRequired, nameof(regOptions));
                return factory.CreateAndOpen(regOptions.Path, regOptions.Schema, options);

            case ZVecCollectionOpenMode.OpenOrCreate:
            default:
                if (regOptions.Schema is null)
                    throw new ArgumentException(ZVecDefaults.Errors.CollectionSchemaRequired, nameof(regOptions));
                return factory.OpenOrCreate(regOptions.Path, regOptions.Schema, options);
        }
    }

    private static IServiceCollection AddZVecCore(this IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, ZVecFactoryLifetimeService>());
        services.TryAddSingleton<IZvecFactory>(CreateAndInitializeFactory);
        return services;
    }

    private static IZvecFactory CreateAndInitializeFactory(IServiceProvider sp)
    {
        var logger = sp.GetService<ILogger<ZVecFactory>>();
        var options = sp.GetService<IOptions<ZVecOptions>>()?.Value ?? new ZVecOptions();

        logger?.LogInformation("Initializing ZVec factory.");
        var factory = new ZVecFactory();
        factory.Initialize(options);
        logger?.LogInformation("ZVec factory initialized.");
        return factory;
    }

    // Native-AOT-safe configuration binding: key lookup + typed parsing instead of
    // OptionsBuilder.Bind(section), which is annotated RequiresUnreferencedCode/RequiresDynamicCode
    // (IL2026/IL3050). Only keys present in the section override ZVecOptions defaults.
    private static void ApplyConfiguration(ZVecOptions options, IConfigurationSection section)
    {
        if (TryGetRaw(section, nameof(ZVecOptions.LogType), out var logType))
            options.LogType = ParseEnum<ZVecLogType>(logType, nameof(ZVecOptions.LogType));

        if (TryGetRaw(section, nameof(ZVecOptions.LogLevel), out var logLevel))
            options.LogLevel = ParseEnum<ZVecLogLevel>(logLevel, nameof(ZVecOptions.LogLevel));

        if (TryGetRaw(section, nameof(ZVecOptions.QueryThreads), out var queryThreads))
            options.QueryThreads = ParseInt(queryThreads, nameof(ZVecOptions.QueryThreads));

        if (TryGetRaw(section, nameof(ZVecOptions.MaxConcurrentNativeCalls), out var maxCalls))
            options.MaxConcurrentNativeCalls = ParseInt(maxCalls, nameof(ZVecOptions.MaxConcurrentNativeCalls));

        if (TryGetRaw(section, nameof(ZVecOptions.MemoryLimitMb), out var memoryLimit))
            options.MemoryLimitMb = ParseInt(memoryLimit, nameof(ZVecOptions.MemoryLimitMb));

        if (TryGetRaw(section, nameof(ZVecOptions.JiebaDictDir), out var jiebaDir))
            options.JiebaDictDir = jiebaDir;

        if (TryGetRaw(section, nameof(ZVecOptions.LogDir), out var logDir))
            options.LogDir = logDir;

        if (TryGetRaw(section, nameof(ZVecOptions.LogBasename), out var logBasename))
            options.LogBasename = logBasename;

        if (TryGetRaw(section, nameof(ZVecOptions.LogFileSizeMb), out var logFileSize))
            options.LogFileSizeMb = ParseUInt(logFileSize, nameof(ZVecOptions.LogFileSizeMb));

        if (TryGetRaw(section, nameof(ZVecOptions.LogOverdueDays), out var logOverdueDays))
            options.LogOverdueDays = ParseUInt(logOverdueDays, nameof(ZVecOptions.LogOverdueDays));

        if (TryGetRaw(section, nameof(ZVecOptions.NativeTeardownPolicy), out var teardownPolicy))
            options.NativeTeardownPolicy = ParseEnum<ZVecNativeTeardownPolicy>(
                teardownPolicy,
                nameof(ZVecOptions.NativeTeardownPolicy));
    }

    private static bool TryGetRaw(IConfigurationSection section, string key, out string value)
    {
        var raw = section[key];
        value = raw ?? string.Empty;
        return raw is not null;
    }

    private static TEnum ParseEnum<TEnum>(string raw, string key) where TEnum : struct, Enum
        => Enum.TryParse<TEnum>(raw, ignoreCase: true, out var value)
            ? value
            : throw InvalidConfiguration(key, raw, typeof(TEnum).Name);

    private static int ParseInt(string raw, string key)
        => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw InvalidConfiguration(key, raw, "Int32");

    private static uint ParseUInt(string raw, string key)
        => uint.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw InvalidConfiguration(key, raw, "UInt32");

    private static InvalidOperationException InvalidConfiguration(string key, string raw, string type)
        => new(string.Format(
            CultureInfo.InvariantCulture,
            "Failed to convert configuration value '{0}' for key '{1}' to type {2}.",
            raw,
            key,
            type));
}
