// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.PersonalAccessTokens.for_PatFormat;

public class when_parsing_locked_vectors : Specification
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    void should_parse_the_exact_locked_checksum(int index)
    {
        var vector = FormatVectors.Vector(index);
        var resourceKey = vector.GetProperty("given").GetProperty("resourceKey").GetString()!;
        var token = FormatVectors.Token(resourceKey);
        PatFormat.TryParse(token, out var parsed).ShouldEqual(vector.GetProperty("then").GetProperty("checksumValid").GetBoolean());
        parsed!.ResourceKey.Value.ShouldEqual(resourceKey);
        parsed.Secret.Length.ShouldEqual(32);
        parsed.Secret.ToArray().All(value => value == 0).ShouldBeTrue();
        parsed.Reveal().ShouldEqual(token);
    }

    [Fact]
    void should_refuse_the_locked_bad_checksum()
    {
        var vector = FormatVectors.Vector(3);
        var token = FormatVectors.Token(vector.GetProperty("given").GetProperty("resourceKey").GetString()!);
        var checksum = vector.GetProperty("when").GetProperty("replaceChecksumWith").GetString();
        PatFormat.TryParse(token[..^8] + checksum, out var parsed).ShouldEqual(vector.GetProperty("then").GetProperty("accepted").GetBoolean());
        parsed.ShouldBeNull();
    }
}
