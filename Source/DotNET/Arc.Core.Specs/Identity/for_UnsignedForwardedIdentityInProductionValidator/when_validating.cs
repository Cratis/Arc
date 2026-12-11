// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Identity.for_UnsignedForwardedIdentityInProductionValidator;

public class when_validating
{
    [Theory]
    [InlineData("Production", true, false, true)]
    [InlineData("Production", true, true, false)]
    [InlineData("Production", false, false, false)]
    [InlineData("Development", true, false, false)]
    public void should_refuse_only_a_production_host_trusting_unsigned_forwarded_identity(string environmentName, bool trust, bool proof, bool refused)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        var options = new ArcOptions { TrustForwardedIdentityHeaders = trust, ForwardedIdentity = new() { Enabled = proof } };
        new UnsignedForwardedIdentityInProductionValidator(environment).Validate(null, options).Failed.ShouldEqual(refused);
    }

    [Fact]
    public void should_refuse_nothing_without_a_host_environment() =>
        new UnsignedForwardedIdentityInProductionValidator().Validate(null, new ArcOptions { TrustForwardedIdentityHeaders = true }).Failed.ShouldBeFalse();
}
