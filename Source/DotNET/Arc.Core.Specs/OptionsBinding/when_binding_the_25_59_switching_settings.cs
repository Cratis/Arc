// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// The switching settings kept from 25.59 bind again, and an override permission naming nothing is kept for the startup warning
/// instead of failing the host: the setting grants nothing either way.
/// </summary>
#pragma warning disable CS0618 // Exercises the settings kept for 25.59 configuration
[Collection("MutatesTypeDiscovery")]
public class when_binding_the_25_59_switching_settings : Specification
{
    ArcOptions _named;
    ArcOptions _unreadable;
    ArcOptions _whitespace;

    void Because()
    {
        _named = Bind("Widen");
        _unreadable = Bind("Everything");
        _whitespace = Bind("  ");
    }

    [Fact] void should_bind_the_rehearsal_roles() => _named.Switching.RehearsalRoles.ShouldEqual("Admin,Tester");
    [Fact] void should_bind_the_override_roles() => _named.Switching.OverrideRoles.ShouldEqual("Lead");
    [Fact] void should_bind_a_named_override_permission() => _named.Switching.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Widen);
    [Fact] void should_leave_an_unreadable_override_permission_at_none() => _unreadable.Switching.OverridePermission.ShouldEqual(AvailabilityOverridePermission.None);
    [Fact] void should_mark_an_unreadable_override_permission_for_the_warning() => _unreadable.Switching.HasUnreadableOverridePermission.ShouldBeTrue();
    [Fact] void should_mark_a_blank_override_permission_for_the_warning() => _whitespace.Switching.HasUnreadableOverridePermission.ShouldBeTrue();
    [Fact] void should_not_mark_a_named_override_permission() => _named.Switching.HasUnreadableOverridePermission.ShouldBeFalse();

    static ArcOptions Bind(string permission)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cratis:Arc:Switching:RehearsalRoles"] = "Admin,Tester",
            ["Cratis:Arc:Switching:OverridePermission"] = permission,
            ["Cratis:Arc:Switching:OverrideRoles"] = "Lead"
        }).Build().GetSection("Cratis:Arc");
        var options = new ArcOptions();
        ArcOptionsBinder.Bind(options, configuration);
        return options;
    }
}
