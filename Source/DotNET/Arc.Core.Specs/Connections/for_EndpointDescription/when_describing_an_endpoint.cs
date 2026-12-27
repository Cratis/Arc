// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_EndpointDescription;

public class when_describing_an_endpoint : Specification
{
    static readonly UriCreationOptions _withoutCanonicalization = new() { DangerousDisablePathAndQueryCanonicalization = true };

    [Theory]
    [InlineData("https://platform.example/connections", "https://platform.example/connections")]
    [InlineData("https://the-user@[::1]:8443/a%20b?code=the-code", "https://[::1]:8443/a%20b")]
    [InlineData("connections?code=the-code#the-fragment", "connections")]
    [InlineData("//the-user@platform.example/connections", "(relative endpoint)")]
    void should_only_include_the_address(string endpoint, string expected) =>
        EndpointDescription.For(new Uri(endpoint, UriKind.RelativeOrAbsolute)).ShouldEqual(expected);

    [Fact] void should_only_include_the_address_without_canonicalization() =>
        EndpointDescription.For(new Uri("https://the-user@platform.example/connections?code=the-code#the-fragment", _withoutCanonicalization)).ShouldEqual("https://platform.example/connections");

    [Fact] void should_be_empty_without_an_endpoint() => EndpointDescription.For(null).ShouldEqual(string.Empty);
}
