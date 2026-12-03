// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Localization.for_RequestLocalization;

public class when_starting_with_invalid_options
{
    [Theory]
    [InlineData(null, null, "en", null, null)]
    [InlineData("en", "en", "en", null, null)]
    [InlineData("nb-no", "en", "en", null, null)]
    [InlineData("made-up", "en", "en", null, null)]
    [InlineData("en", "nb-NO", "fr", null, null)]
    [InlineData("en", "nb-NO", "en", "made-up", null)]
    [InlineData("en", "nb-NO", "en", null, 99)]
    public async Task should_refuse_to_start(string? first, string? second, string fallback, string? formatting, int? provider)
    {
        using var host = new HostBuilder()
            .AddCratisArcCore(options => options.Localization = new LocalizationOptions
            {
                SupportedUICultures = new[] { first, second }.OfType<string>().ToList(),
                DefaultUICulture = fallback,
                FormattingCulture = formatting,
                Providers = provider is null ? null : [(RequestCultureProvider)provider.Value]
            })
            .Build();
        var failure = await Catch.Exception(() => host.StartAsync(global::Xunit.TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<OptionsValidationException>();
    }

    [Theory]
    [InlineData("nb", "no")]
    [InlineData("nb", "no-Latn")]
    [InlineData("nb", "nb_NO")]
    public async Task should_reject_cyclic_or_invalid_aliases(string source, string target)
    {
        using var host = new HostBuilder()
            .AddCratisArcCore(options => options.Localization = new LocalizationOptions
            {
                SupportedUICultures = ["en", "nb-NO"],
                DefaultUICulture = "en",
                Aliases = new Dictionary<string, string> { ["no"] = "nb", [source] = target }
            })
            .Build();
        var failure = await Catch.Exception(() => host.StartAsync(global::Xunit.TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<OptionsValidationException>();
    }

    [Theory]
    [InlineData("", typeof(OptionsValidationException))]
    [InlineData("UnknownProvider", typeof(InvalidOperationException))]
    public async Task should_reject_invalid_configuration_without_ignoring_it(string provider, Type expected)
    {
        var values = new Dictionary<string, string?> { ["Cratis:Arc:Localization"] = null };
        if (provider.Length > 0)
        {
            values["Cratis:Arc:Localization:SupportedUICultures:0"] = "en";
            values["Cratis:Arc:Localization:DefaultUICulture"] = "en";
            values["Cratis:Arc:Localization:Providers:0"] = provider;
        }

        using var host = new HostBuilder()
            .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(values))
            .AddCratisArcCore()
            .Build();
        var failure = await Catch.Exception(() => host.StartAsync(global::Xunit.TestContext.Current.CancellationToken));
        failure!.GetType().ShouldEqual(expected);
    }
}
