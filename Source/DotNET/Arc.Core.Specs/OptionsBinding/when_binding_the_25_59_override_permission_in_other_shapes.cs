// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// The 25.59 override permission is reported the same way when it is written with child keys, or when the application replaces
/// the option objects with subclasses that the stock binder binds: a value naming no permission never fails the host.
/// </summary>
#pragma warning disable CS0618 // Exercises the settings kept for 25.59 configuration
[Collection("MutatesTypeDiscovery")]
public class when_binding_the_25_59_override_permission_in_other_shapes : Specification
{
    ArcOptions _childKeys;
    SubclassedSwitchingOptions _unreadableSwitchingSubclass;
    SubclassedSwitchingOptions _namedSwitchingSubclass;
    SubclassedArcOptions _unreadableArcSubclass;
    SubclassedArcOptions _childKeysArcSubclass;

    void Because()
    {
        _childKeys = Bind(new ArcOptions(), new() { ["Cratis:Arc:Switching:OverridePermission:Value"] = "Widen" });
        _unreadableSwitchingSubclass = BindSwitching("Everything");
        _namedSwitchingSubclass = BindSwitching("Widen");
        _unreadableArcSubclass = Bind(new SubclassedArcOptions(), new()
        {
            ["Cratis:Arc:Switching:OverridePermission"] = "Everything",
            ["Cratis:Arc:Switching:AllowRehearsalSwitching"] = "true",
            ["Cratis:Arc:Extra"] = "extra"
        });
        _childKeysArcSubclass = Bind(new SubclassedArcOptions(), new() { ["Cratis:Arc:Switching:OverridePermission:Value"] = "Widen" });
    }

    [Fact] void should_mark_child_keys_for_the_warning() => _childKeys.Switching.HasUnreadableOverridePermission.ShouldBeTrue();
    [Fact] void should_leave_child_keys_at_none() => _childKeys.Switching.OverridePermission.ShouldEqual(AvailabilityOverridePermission.None);
    [Fact] void should_mark_an_unreadable_value_of_a_switching_subclass() => _unreadableSwitchingSubclass.HasUnreadableOverridePermission.ShouldBeTrue();
    [Fact] void should_leave_an_unreadable_value_of_a_switching_subclass_at_none() => _unreadableSwitchingSubclass.OverridePermission.ShouldEqual(AvailabilityOverridePermission.None);
    [Fact] void should_bind_the_members_of_a_switching_subclass() => _unreadableSwitchingSubclass.Extra.ShouldEqual("extra");
    [Fact] void should_bind_a_named_value_of_a_switching_subclass() => _namedSwitchingSubclass.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Widen);
    [Fact] void should_not_mark_a_named_value_of_a_switching_subclass() => _namedSwitchingSubclass.HasUnreadableOverridePermission.ShouldBeFalse();
    [Fact] void should_mark_an_unreadable_value_of_an_arc_options_subclass() => _unreadableArcSubclass.Switching.HasUnreadableOverridePermission.ShouldBeTrue();
    [Fact] void should_bind_the_other_switching_members_of_an_arc_options_subclass() => _unreadableArcSubclass.Switching.AllowRehearsalSwitching.ShouldBeTrue();
    [Fact] void should_bind_the_members_of_an_arc_options_subclass() => _unreadableArcSubclass.Extra.ShouldEqual("extra");
    [Fact] void should_mark_child_keys_of_an_arc_options_subclass() => _childKeysArcSubclass.Switching.HasUnreadableOverridePermission.ShouldBeTrue();

    static SubclassedSwitchingOptions BindSwitching(string permission)
    {
        var switching = new SubclassedSwitchingOptions();
        Bind(new ArcOptions { Switching = switching }, new()
        {
            ["Cratis:Arc:Switching:OverridePermission"] = permission,
            ["Cratis:Arc:Switching:Extra"] = "extra"
        });
        return switching;
    }

    static TOptions Bind<TOptions>(TOptions options, Dictionary<string, string?> values)
        where TOptions : ArcOptions
    {
        ArcOptionsBinder.Bind(options, new ConfigurationBuilder().AddInMemoryCollection(values).Build().GetSection("Cratis:Arc"));
        return options;
    }

    class SubclassedSwitchingOptions : SwitchingOptions
    {
        public string Extra { get; set; } = string.Empty;
    }

    class SubclassedArcOptions : ArcOptions
    {
        public string Extra { get; set; } = string.Empty;
    }
}
