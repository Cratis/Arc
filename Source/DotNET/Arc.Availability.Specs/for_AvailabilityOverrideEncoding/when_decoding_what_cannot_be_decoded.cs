// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;

namespace Cratis.Arc.Availability.for_AvailabilityOverrideEncoding;

public class when_decoding_what_cannot_be_decoded
{
    [Theory]
    [InlineData("v2.69cd5d8b63aa83f5.gQ", OverrideDecodeFailure.UnsupportedEncoding)]
    [InlineData("v1.0000000000000000.gQ", OverrideDecodeFailure.ManifestVersionMismatch)]
    [InlineData("v1.69cd5d8b63aa83f5.Aw", OverrideDecodeFailure.UnassignedSwitchValue)]
    [InlineData("v1.69cd5d8b63aa83f5.gQE", OverrideDecodeFailure.Malformed)]
    [InlineData("v1.69cd5d8b63aa83f5.gR", OverrideDecodeFailure.Malformed)]
    [InlineData("v1.69cd5d8b63aa83f5.g+", OverrideDecodeFailure.Malformed)]
    [InlineData("v1.69CD5D8B63AA83F5.gQ", OverrideDecodeFailure.Malformed)]
    [InlineData("v1.69cd5d8b63aa83f5", OverrideDecodeFailure.Malformed)]
    [InlineData("", OverrideDecodeFailure.Malformed)]
    public void should_refuse_it_and_say_why(string text, OverrideDecodeFailure expected)
    {
        AvailabilityOverrideEncoding.TryDecode(text, given.the_published_vector.Manifest, out _, out var failure).ShouldBeFalse();
        failure.ShouldEqual(expected);
    }
}
