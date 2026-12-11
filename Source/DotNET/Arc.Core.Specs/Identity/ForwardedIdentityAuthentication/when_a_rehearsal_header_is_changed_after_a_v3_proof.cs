// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Identity.for_ForwardedIdentityAuthentication;

public class when_a_rehearsal_header_is_changed_after_a_v3_proof : given.a_v3_signed_request
{
    readonly Dictionary<string, ForwardedIdentityAuthenticationResult> _results = [];

    void Because()
    {
        Record("changed rehearsal", () => SetHeader(RehearsalHeaders.Rehearsal, "Demo"));
        Record("added rehearsal", () => SetHeader(RehearsalHeaders.Rehearsal, "Staging"), signedRehearsal: false);
        Record("widened permission", () => SetHeader(RehearsalHeaders.AvailabilityOverridePermission, "widen"));
        Record("changed overrides", () => SetHeader(RehearsalHeaders.AvailabilityOverrides, "v1.0123456789abcdef.Ag"));
    }

    [Fact] void should_reject_every_change() => _results.Where(pair => pair.Value.Principal is not null).Select(pair => pair.Key).ShouldBeEmpty();
    [Fact] void should_prove_nothing_about_the_rehearsal() => ForwardedRehearsalProof.From(_context).ShouldBeNull();

    void Record(string name, Action tamper, bool signedRehearsal = true)
    {
        ResetRequest();
        if (signedRehearsal)
        {
            InRehearsal("Staging", "v1.0123456789abcdef.AQ", "narrow");
        }

        SignWith("v3");
        tamper();
        _results[name] = Authenticate();
    }
}
