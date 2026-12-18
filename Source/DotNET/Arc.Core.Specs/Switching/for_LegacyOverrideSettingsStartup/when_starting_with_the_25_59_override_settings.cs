// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching.for_LegacyOverrideSettingsStartup;

#pragma warning disable CS0618 // Exercises the settings kept for 25.59 configuration
public class when_starting_with_the_25_59_override_settings : Specification
{
    (LogLevel Level, string Message)[] _permission = [];
    (LogLevel Level, string Message)[] _roles = [];
    (LogLevel Level, string Message)[] _none = [];
    (LogLevel Level, string Message)[] _unreadable = [];
    (LogLevel Level, string Message)[] _rehearsalRoles = [];
    readonly SwitchingOptions _named = new();
    bool _registered;

    async Task Because()
    {
        _permission = await Start(new() { OverridePermission = AvailabilityOverridePermission.Widen });
        _roles = await Start(new() { OverrideRoles = "Tester" });
        _none = await Start(new());
        _rehearsalRoles = await Start(new() { RehearsalRoles = "ReleaseManager" });
        var unreadable = new SwitchingOptions();
        unreadable.ReadLegacyOverridePermission("Everything");
        _unreadable = await Start(unreadable);
        _named.ReadLegacyOverridePermission("narrow");
        _registered = new ServiceCollection().AddRehearsalServices().Any(_ => _.ServiceType == typeof(IHostedService) && _.ImplementationType == typeof(LegacyOverrideSettingsStartup));
    }

    [Fact] void should_warn_when_an_override_permission_is_configured() => _permission.Single().Level.ShouldEqual(LogLevel.Warning);
    [Fact] void should_warn_when_override_roles_are_configured() => _roles.Single().Level.ShouldEqual(LogLevel.Warning);
    [Fact] void should_point_to_allows_overrides() => _permission.Single().Message.ShouldContain("AllowsOverrides");
    [Fact] void should_warn_instead_of_failing_for_a_value_naming_no_permission() => _unreadable.Single().Message.ShouldContain("names no permission");
    [Fact] void should_not_echo_the_configured_value() => _unreadable.Single().Message.ShouldNotContain("Everything");
    [Fact] void should_read_a_named_permission() => _named.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Narrow);
    [Fact] void should_warn_when_rehearsal_roles_are_configured() => _rehearsalRoles.Single().Level.ShouldEqual(LogLevel.Warning);
    [Fact] void should_say_rehearsal_roles_narrow_selection() => _rehearsalRoles.Single().Message.ShouldContain("narrows rehearsal selection");
    [Fact] void should_not_echo_the_configured_rehearsal_roles() => _rehearsalRoles.Single().Message.ShouldNotContain("ReleaseManager");
    [Fact] void should_not_warn_without_the_settings() => _none.ShouldBeEmpty();
    [Fact] void should_register_the_warning_with_the_rehearsal_services() => _registered.ShouldBeTrue();

    static async Task<(LogLevel Level, string Message)[]> Start(SwitchingOptions switching)
    {
        var logger = new RecordingLogger();
        await new LegacyOverrideSettingsStartup(Options.Create(new ArcOptions { Switching = switching }), logger).StartAsync(CancellationToken.None);
        return [.. logger.Entries];
    }

    sealed class RecordingLogger : ILogger<LegacyOverrideSettingsStartup>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
