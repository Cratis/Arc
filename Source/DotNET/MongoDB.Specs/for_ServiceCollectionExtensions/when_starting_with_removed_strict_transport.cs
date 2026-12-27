// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions;

public class when_starting_with_removed_strict_transport
{
    [Theory]
    [InlineData("false")]
    [InlineData("invalid")]
    public async Task should_refuse_the_setting(string value)
    {
        const string key = "Custom:MongoDB:ConnectionResolution:Identity:Http:StrictTransport";
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value });
        builder.Services.AddCratisMongoDB(
            configureOptions: options =>
            {
                options.Server = "mongodb://localhost";
                options.Database = "test";
            },
            mongoDBConfigSectionPath: "Custom:MongoDB");
        using var host = builder.Build();

        var exception = await Catch.Exception(() => host.StartAsync(global::Xunit.TestContext.Current.CancellationToken));

        exception.ShouldBeOfExactType<OptionsValidationException>();
        exception!.Message.ShouldContain(key);
    }
}
