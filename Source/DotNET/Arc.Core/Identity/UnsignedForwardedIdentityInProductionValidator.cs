// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Identity;

/// <summary>
/// Refuses to start a production host that trusts forwarded identity headers without verifying a signed proof.
/// </summary>
/// <remarks>
/// Trusting unsigned <c>x-ms-client-principal</c> headers lets anyone who reaches the host directly choose the user they are,
/// which is how tooling switches users in Development. User switching must never be possible in production, so a production
/// host must verify the AuthProxy proof (<see cref="ArcOptions.ForwardedIdentity"/>) when it trusts forwarded identity.
/// </remarks>
/// <param name="environment">The host environment, if any. Without one nothing is refused.</param>
public class UnsignedForwardedIdentityInProductionValidator(IHostEnvironment? environment = null) : IValidateOptions<ArcOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, ArcOptions options)
    {
        if (environment?.IsProduction() != true || !options.TrustForwardedIdentityHeaders || options.ForwardedIdentity?.Enabled == true)
        {
            return ValidateOptionsResult.Success;
        }

        return ValidateOptionsResult.Fail(
            "Cratis:Arc:TrustForwardedIdentityHeaders is on in a production host without a verified forwarded identity proof. " +
            "Anyone reaching the host directly could choose who they are. Put the host behind AuthProxy and enable " +
            "Cratis:Arc:ForwardedIdentity, or turn TrustForwardedIdentityHeaders off.");
    }
}
