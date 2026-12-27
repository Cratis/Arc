// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.OptionsBinding;

public class when_starting_with_removed_settings : Specification
{
    [Theory]
    [InlineData("Cratis:Arc", "Introspection:TrustForwardedIdentityHeaders", "true", "Cratis:Arc:TrustForwardedIdentityHeaders")]
    [InlineData("Cratis:Arc", "Introspection:TrustForwardedIdentityHeaders", "yes", "Cratis:Arc:TrustForwardedIdentityHeaders")]
    [InlineData("Custom:Arc", "Tenancy:DevelopmentTenantId", "some-tenant", "Custom:Arc:Tenancy:FixedTenantId")]
    [InlineData("Cratis:Arc", "Switching:RehearsalRoles", "RehearsalOperator", "Authorize")]
    [InlineData("Cratis:Arc", "ConnectionResolution:Connection:Http:StrictTransport", "false", "Cratis:Arc:ConnectionResolution:Connection:Http:AllowLoopbackHttp")]
    [InlineData("Cratis:Arc", "ConnectionResolution:Connection:Http:Authentication:StrictTransport", "false", "Cratis:Arc:ConnectionResolution:Connection:Http:Authentication:AllowLoopbackHttp")]
    [InlineData("Custom:Arc", "ConnectionResolution:Identity:Http:StrictTransport", "false", "Custom:Arc:ConnectionResolution:Identity:Http:AllowLoopbackHttp")]
    [InlineData("Custom:Arc", "ConnectionResolution:Identity:Http:Authentication:StrictTransport", "false", "Custom:Arc:ConnectionResolution:Identity:Http:Authentication:AllowLoopbackHttp")]
    [InlineData("Cratis:Arc", "ConnectionResolution:Connection:Http:StrictTransport", "invalid", "Cratis:Arc:ConnectionResolution:Connection:Http:AllowLoopbackHttp")]
    [InlineData("Cratis:Arc", "ConnectionResolution:Connection:Http:Authentication:StrictTransport", "invalid", "Cratis:Arc:ConnectionResolution:Connection:Http:Authentication:AllowLoopbackHttp")]
    public async Task should_refuse_the_setting(string section, string key, string value, string replacement)
    {
        using var host = WithConfiguration(section, new Dictionary<string, string?> { [$"{section}:{key}"] = value });

        var exception = await Catch.Exception(() => host.StartAsync(global::Xunit.TestContext.Current.CancellationToken));

        exception.ShouldBeOfExactType<OptionsValidationException>();
        exception!.Message.ShouldContain($"{section}:{key}");
        exception.Message.ShouldContain(replacement);
        exception.Message.ShouldNotContain(value);
    }

    [Fact]
    public async Task should_start_with_the_replacement_configuration()
    {
        using var host = WithConfiguration("Custom:Arc", new Dictionary<string, string?>
        {
            ["Custom:Arc:Introspection:TrustForwardedIdentityHeaders"] = "false",
            ["Custom:Arc:Switching:RehearsalRoles"] = " , ",
            ["Custom:Arc:TrustForwardedIdentityHeaders"] = "true",
            ["Custom:Arc:Tenancy:FixedTenantId"] = "some-tenant",
            ["Custom:Arc:ConnectionResolution:Connection:Http:StrictTransport"] = "true",
            ["Custom:Arc:ConnectionResolution:Connection:Http:Authentication:StrictTransport"] = "true"
        });

        await host.StartAsync(global::Xunit.TestContext.Current.CancellationToken);

        var options = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value;
        options.TrustForwardedIdentityHeaders.ShouldBeTrue();
        options.Tenancy.FixedTenantId.ShouldEqual("some-tenant");
        await host.StopAsync(global::Xunit.TestContext.Current.CancellationToken);
    }

    static IHost WithConfiguration(string section, Dictionary<string, string?> values) => new HostBuilder()
        .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(values))
        .AddCratisArcCore(configSectionPath: section)
        .Build();
}
