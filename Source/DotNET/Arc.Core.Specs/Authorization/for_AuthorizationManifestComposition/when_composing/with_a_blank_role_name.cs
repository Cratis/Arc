// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_AuthorizationManifestComposition.when_composing;

public class with_a_blank_role_name : Specification
{
    Exception _result;

    void Because() => _result = Catch.Exception(() => AuthorizationManifestComposition.Compose([new(" ", "Nobody")], []));

    [Fact] void should_reject_the_configuration() => _result.ShouldBeOfExactType<InvalidAuthorizationConfiguration>();
}
