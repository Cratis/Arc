// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;

namespace Cratis.Arc.Availability.for_AvailabilityOverrideEncoding;

public class when_encoding : Specification
{
    string _encoded;
    string _nothing;

    void Because()
    {
        var manifest = given.the_published_vector.Manifest;
        _encoded = AvailabilityOverrideEncoding.Encode(manifest, new Dictionary<string, AvailabilitySwitch>
        {
            ["audience:Plus"] = AvailabilitySwitch.On,
            ["part:Fleet/Billing"] = AvailabilitySwitch.Off,
            ["part:Unknown"] = AvailabilitySwitch.On
        });
        _nothing = AvailabilityOverrideEncoding.Encode(manifest, new Dictionary<string, AvailabilitySwitch>());
    }

    [Fact] void should_produce_the_published_vector() => _encoded.ShouldEqual(given.the_published_vector.Encoded);
    [Fact] void should_omit_trailing_zero_bytes() => _nothing.ShouldEqual($"v1.{given.the_published_vector.ManifestVersion}.");
}
