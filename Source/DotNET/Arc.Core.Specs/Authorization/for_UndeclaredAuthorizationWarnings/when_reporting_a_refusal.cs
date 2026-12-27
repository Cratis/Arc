// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization.for_UndeclaredAuthorizationWarnings;

public class when_reporting_a_refusal : Specification
{
    Exception? _failure;

    async Task Because()
    {
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Warning).Returns(_ => throw new InvalidOperationException());
        await using var services = new ServiceCollection()
            .AddOptions()
            .AddSingleton<ILogger<UndeclaredAuthorizationWarnings>>(new LoggerForSpecs<UndeclaredAuthorizationWarnings>(logger))
            .AddSingleton<UndeclaredAuthorizationWarnings>()
            .BuildServiceProvider();
        _failure = Catch.Exception(() => UndeclaredAuthorizationWarnings.WarnWhenRefused(services, typeof(when_reporting_a_refusal)));
    }

    [Fact] void should_not_fail_an_execution_when_logging_fails() => _failure.ShouldBeNull();
}
