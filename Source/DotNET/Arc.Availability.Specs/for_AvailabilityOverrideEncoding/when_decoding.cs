// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;

namespace Cratis.Arc.Availability.for_AvailabilityOverrideEncoding;

public class when_decoding : Specification
{
    bool _decoded;
    AvailabilityOverrides _overrides;

    void Because() => _decoded = AvailabilityOverrideEncoding.TryDecode(given.the_published_vector.Encoded, given.the_published_vector.Manifest, out _overrides, out _);

    [Fact] void should_decode() => _decoded.ShouldBeTrue();
    [Fact] void should_switch_the_audience_on() => _overrides.EnabledAudiences.ShouldContainOnly("Plus");
    [Fact] void should_switch_the_feature_off() => _overrides.DisabledPaths.ShouldContainOnly("Fleet/Billing");
    [Fact] void should_switch_nothing_else() => (_overrides.DisabledAudiences.Count + _overrides.EnabledPaths.Count).ShouldEqual(0);
}
