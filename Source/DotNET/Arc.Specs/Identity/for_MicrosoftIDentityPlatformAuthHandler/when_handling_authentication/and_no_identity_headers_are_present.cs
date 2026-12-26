// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authentication;

namespace Cratis.Arc.Identity.for_MicrosoftIDentityPlatformAuthHandler.when_handling_authentication;

public class and_no_identity_headers_are_present : given.a_handler
{
    AuthenticateResult _result;

    async Task Because() => _result = await Authenticate(new Dictionary<string, string>());

    [Fact] void should_report_no_credential() => _result.None.ShouldBeTrue();
}
