// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_AuthorizationManifestComposition.when_composing;

public class with_a_role_declared_twice_with_different_content : Specification
{
    Exception _result;

    void Because() => _result = Catch.Exception(() => AuthorizationManifestComposition.Compose(
        [
            new("Maintainer", "Runs the workspace"),
            new("Maintainer", "Runs the workspace", OperatorOnly: true)
        ],
        []));

    [Fact] void should_reject_the_configuration() => _result.ShouldBeOfExactType<InvalidAuthorizationConfiguration>();
}
