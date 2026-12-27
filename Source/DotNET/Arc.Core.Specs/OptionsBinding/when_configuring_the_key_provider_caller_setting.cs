// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.OptionsBinding;

[Collection("MutatesTypeDiscovery")]
public class when_configuring_the_key_provider_caller_setting : Specification
{
    const string Setting = "Cratis:Arc:Command:RefuseUnidentifiedKeyProviderCallers";

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public void should_bind_the_value(string? value, bool expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [Setting] = value }).Build();
        var options = new ArcOptions();

        ArcOptionsConfiguration.Bind(options, configuration.GetSection("Cratis:Arc"));

        options.Command.RefuseUnidentifiedKeyProviderCallers.ShouldEqual(expected);
    }

    [Theory]
    [InlineData(Setting, "true", false)]
    [InlineData(Setting, "false", true)]
    [InlineData(Setting, "maybe", true)]
    [InlineData($"{Setting}:Child", "x", false)]
    [InlineData($"{Setting}:Child", "x", true)]
    public void should_match_the_reflection_binder_for_non_empty_values(string key, string value, bool preconfigured)
    {
        var run = new ParityRun(
            new Dictionary<string, string?> { [key] = value },
            options => options.Command.RefuseUnidentifiedKeyProviderCallers = preconfigured);

        run.ReflectionFreeSnapshot.ShouldEqual(run.ReflectionSnapshot);
        run.ReflectionFreeFailure.ShouldEqual(run.ReflectionFailure);
    }
}
