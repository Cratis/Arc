// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.EntityFrameworkCore.for_EntityFrameworkCoreArcBuilderExtensions;

public class when_configuring_removed_strict_transport
{
    [Theory]
    [InlineData("false")]
    [InlineData("invalid")]
    public void should_refuse_the_setting(string value)
    {
        const string key = "Cratis:EntityFrameworkCore:ConnectionResolution:Connection:Http:StrictTransport";
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value });
        var arc = new ArcBuilder(builder, Substitute.For<ITypes>());

        var exception = Catch.Exception(() => arc.WithEntityFrameworkCore());

        exception.ShouldBeOfExactType<OptionsValidationException>();
        exception!.Message.ShouldContain(key);
    }
}
