using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ZVec.NET.DependencyInjection;
using ZVec.NET.Tests.Helpers;

namespace ZVec.NET.Tests.Unit.DependencyInjection;

public class ZVecDependencyInjectionTests
{
    [Fact]
    public void AddZVec_ShouldRegisterFactoryAsSingleton()
    {
        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            var services = new ServiceCollection();
            ZVecDefaults.Version.BypassAbiCheck = true;

            services.AddZVec(options =>
            {
                options.QueryThreads = 4;
            });

            var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IZvecFactory));
            descriptor.Should().NotBeNull();
            descriptor!.Lifetime.Should().Be(ServiceLifetime.Singleton);
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public void AddZVecCollection_ShouldRegisterKeyedCollection()
    {
        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            var services = new ServiceCollection();
            ZVecDefaults.Version.BypassAbiCheck = true;

            services.AddZVec();
            services.AddZVecCollection("test-collection", options =>
            {
                options.Path = "test_path";
            });

            var descriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(IZvecCollection) &&
                d.IsKeyedService &&
                Equals(d.ServiceKey, "test-collection"));

            descriptor.Should().NotBeNull();
            descriptor!.Lifetime.Should().Be(ServiceLifetime.Singleton);
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public void AddZVec_WithConfiguration_BindsOptionsSection()
    {
        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            ZVecDefaults.Version.BypassAbiCheck = true;

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"{ZVecDefaults.GlobalOptions.ConfigurationSection}:QueryThreads"] = "8",
                    [$"{ZVecDefaults.GlobalOptions.ConfigurationSection}:LogLevel"] = "Debug"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddZVec(configuration);

            using var provider = services.BuildServiceProvider();
            var options = provider.GetRequiredService<IOptions<ZVecOptions>>().Value;
            options.QueryThreads.Should().Be(8);
            options.LogLevel.Should().Be(ZVecLogLevel.Debug);
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public void AddZVec_WithConfiguration_BindsEveryOptionKey()
    {
        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            ZVecDefaults.Version.BypassAbiCheck = true;

            const string sectionName = ZVecDefaults.GlobalOptions.ConfigurationSection;
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"{sectionName}:LogType"] = "File",
                    [$"{sectionName}:LogLevel"] = "Warn",
                    [$"{sectionName}:QueryThreads"] = "6",
                    [$"{sectionName}:MaxConcurrentNativeCalls"] = "3",
                    [$"{sectionName}:MemoryLimitMb"] = "512",
                    [$"{sectionName}:JiebaDictDir"] = "/data/jieba",
                    [$"{sectionName}:LogDir"] = "/data/logs",
                    [$"{sectionName}:LogBasename"] = "zvec-test",
                    [$"{sectionName}:LogFileSizeMb"] = "20",
                    [$"{sectionName}:LogOverdueDays"] = "14",
                    [$"{sectionName}:NativeTeardownPolicy"] = "Suppress"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddZVec(configuration);

            using var provider = services.BuildServiceProvider();
            var options = provider.GetRequiredService<IOptions<ZVecOptions>>().Value;

            options.LogType.Should().Be(ZVecLogType.File);
            options.LogLevel.Should().Be(ZVecLogLevel.Warn);
            options.QueryThreads.Should().Be(6);
            options.MaxConcurrentNativeCalls.Should().Be(3);
            options.MemoryLimitMb.Should().Be(512);
            options.JiebaDictDir.Should().Be("/data/jieba");
            options.LogDir.Should().Be("/data/logs");
            options.LogBasename.Should().Be("zvec-test");
            options.LogFileSizeMb.Should().Be(20);
            options.LogOverdueDays.Should().Be(14);
            options.NativeTeardownPolicy.Should().Be(ZVecNativeTeardownPolicy.Suppress);
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public void AddZVec_WithConfiguration_MissingKeysKeepDefaults()
    {
        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            ZVecDefaults.Version.BypassAbiCheck = true;

            var services = new ServiceCollection();
            services.AddZVec(new ConfigurationBuilder().Build());

            using var provider = services.BuildServiceProvider();
            var options = provider.GetRequiredService<IOptions<ZVecOptions>>().Value;

            options.LogType.Should().Be(ZVecDefaults.GlobalOptions.LogType);
            options.LogLevel.Should().Be(ZVecDefaults.GlobalOptions.LogLevel);
            options.QueryThreads.Should().Be(ZVecDefaults.GlobalOptions.QueryThreads);
            options.MaxConcurrentNativeCalls.Should().Be(ZVecDefaults.GlobalOptions.MaxConcurrentNativeCalls);
            options.MemoryLimitMb.Should().BeNull();
            options.LogFileSizeMb.Should().Be(10);
            options.LogOverdueDays.Should().Be(7);
            options.NativeTeardownPolicy.Should().Be(ZVecNativeTeardownPolicy.Auto);
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public void AddZVec_WithConfiguration_InvalidNumberThrows()
    {
        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            ZVecDefaults.Version.BypassAbiCheck = true;

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"{ZVecDefaults.GlobalOptions.ConfigurationSection}:QueryThreads"] = "many"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddZVec(configuration);

            using var provider = services.BuildServiceProvider();
            var act = () => provider.GetRequiredService<IOptions<ZVecOptions>>().Value;
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*QueryThreads*")
                .WithMessage("*'many'*");
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public async Task HostShutdown_DisposesFactory()
    {
        RealNativeAvailability.SkipIfUnavailable();

        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            ZVecDefaults.Version.BypassAbiCheck = true;

            using var host = Host.CreateDefaultBuilder()
                .ConfigureServices(services => services.AddZVec())
                .Build();

            await host.StartAsync(TestContext.Current.CancellationToken);
            var factory = host.Services.GetRequiredService<IZvecFactory>();
            factory.IsInitialized.Should().BeTrue();

            await host.StopAsync(TestContext.Current.CancellationToken);
            factory.IsInitialized.Should().BeFalse();
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public async Task ZVecHealthCheck_WhenInitialized_ReturnsHealthy()
    {
        RealNativeAvailability.SkipIfUnavailable();

        var previousBypass = ZVecDefaults.Version.BypassAbiCheck;
        try
        {
            ZVec.NET.Interop.NativeLibraryResolver.UseRealLibrary();
            ZVecDefaults.Version.BypassAbiCheck = true;

            var services = new ServiceCollection();
            services.AddZVec();
            await using var provider = services.BuildServiceProvider();

            var factory = provider.GetRequiredService<IZvecFactory>();
            factory.IsInitialized.Should().BeTrue();

            var check = new ZVecHealthCheck(factory);
            var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
            result.Status.Should().Be(HealthStatus.Healthy);
        }
        finally
        {
            ZVecDefaults.Version.BypassAbiCheck = previousBypass;
        }
    }

    [Fact]
    public async Task ZVecHealthCheck_WhenNotInitialized_ReturnsUnhealthy()
    {
        var factory = new ZVecFactory();
        var check = new ZVecHealthCheck(factory);

        var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain(ZVecDefaults.Errors.FactoryNotInitialized);
    }
}
