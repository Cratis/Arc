// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Identity.for_IdentityProvider.when_getting_typed_details;

public class and_identity_details_grant_roles : given.an_authenticated_user
{
    IdentityProviderResult<object> _result;

    void Establish() => _identityProvider.Provide(Arg.Any<IdentityProviderContext>())
        .Returns(new IdentityDetails(true, new { }) { Roles = ["Reader", "Admin"] });

    async Task Because() => _result = await _handler.Get<object>();

    [Fact] void should_union_the_principal_roles_with_the_granted_roles() => _result.Roles.ShouldEqual<string>(["Admin", "Reader"]);
}
