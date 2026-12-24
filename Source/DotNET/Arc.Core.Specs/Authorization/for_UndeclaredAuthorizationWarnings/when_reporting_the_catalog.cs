// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization.for_UndeclaredAuthorizationWarnings;

public class when_reporting_the_catalog : Specification
{
    Exception? _startupFailure;
    Exception? _executionFailure;

    async Task Because()
    {
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Warning).Returns(_ => throw new InvalidOperationException());
        await using var services = ServicesWith(logger);
        _startupFailure = Catch.Exception(() => UndeclaredAuthorizationWarnings.WarnAtStartup(services, Catalog(1)));
        _executionFailure = Catch.Exception(() => UndeclaredAuthorizationWarnings.WarnWhenUnauthenticated(services, typeof(when_reporting_the_catalog), null));
    }

    [Fact] void should_not_fail_the_host_when_logging_fails() => _startupFailure.ShouldBeNull();
    [Fact] void should_not_fail_an_execution_when_logging_fails() => _executionFailure.ShouldBeNull();

    [Theory]
    [InlineData(0, null)]
    [InlineData(20, "20 commands and queries")]
    [InlineData(23, "Target19 and 3 more.")]
    void should_name_at_most_twenty_targets(int count, string? expected)
    {
        var warnings = new List<string>();
        using var services = ServicesWith(new RecordingLogger(warnings));

        UndeclaredAuthorizationWarnings.WarnAtStartup(services, Catalog(count));

        warnings.Count.ShouldEqual(expected is null ? 0 : 1);
        if (expected is not null)
        {
            warnings[0].ShouldContain(expected);
            warnings[0].Contains("Target20", StringComparison.Ordinal).ShouldBeFalse();
        }
    }

    static ServiceProvider ServicesWith(ILogger logger) => new ServiceCollection()
        .AddOptions()
        .AddSingleton<ILogger<UndeclaredAuthorizationWarnings>>(new LoggerForSpecs<UndeclaredAuthorizationWarnings>(logger))
        .AddSingleton<UndeclaredAuthorizationWarnings>()
        .BuildServiceProvider();

    static IEnumerable<(string Name, MemberInfo Target, AuthorizationDeclaration Declaration)> Catalog(int count) =>
        Enumerable.Range(0, count).Select(index => ($"Target{index:00}", (MemberInfo)typeof(when_reporting_the_catalog), new AuthorizationDeclaration(false, false, [])));
}
