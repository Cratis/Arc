// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Identity.for_ForwardedIdentityAuthentication.given;

public class a_v3_signed_request : a_signed_request
{
    protected void SignWith(string version)
    {
        _headers.Remove(ForwardedIdentityForSpecs.SignatureHeader);
        _headers[ForwardedIdentityForSpecs.SignatureHeader] = ForwardedIdentityForSpecs.Sign(_headers, timestamp: 1700000000, version: version);
        Sync();
    }

    protected void SetHeader(string name, string value)
    {
        _headers[name] = value;
        Sync();
    }

    protected void InRehearsal(string rehearsal, string overrides, string permission)
    {
        _headers[RehearsalHeaders.Rehearsal] = rehearsal;
        _headers[RehearsalHeaders.AvailabilityOverrides] = overrides;
        _headers[RehearsalHeaders.AvailabilityOverridePermission] = permission;
    }

    void Sync()
    {
        foreach (var pair in _headers)
        {
            _rawHeaders[pair.Key] = [pair.Value];
        }
    }
}
