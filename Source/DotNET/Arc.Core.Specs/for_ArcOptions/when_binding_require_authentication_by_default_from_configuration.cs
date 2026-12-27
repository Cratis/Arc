// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.OptionsBinding;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.for_ArcOptions;

public class when_binding_require_authentication_by_default_from_configuration : Specification
{
    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    void should_bind_the_value(string? value, bool expected) => Bind(value).RequireAuthenticationByDefault.ShouldEqual(expected);

    [Fact] void should_require_authentication_without_configuration() => new ArcOptions().RequireAuthenticationByDefault.ShouldBeTrue();
    [Fact] void should_refuse_a_value_it_cannot_read() => Catch.Exception(() => Bind("yes please")).ShouldBeOfExactType<InvalidOperationException>();

    static ArcOptions Bind(string? value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Cratis:Arc:RequireAuthenticationByDefault"] = value })
            .Build();
        var options = new ArcOptions();
        ArcOptionsBinder.Bind(options, configuration.GetSection("Cratis:Arc"));
        return options;
    }
}
