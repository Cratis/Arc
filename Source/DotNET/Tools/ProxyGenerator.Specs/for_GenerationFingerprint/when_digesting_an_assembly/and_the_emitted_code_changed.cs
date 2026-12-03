// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_digesting_an_assembly;

public class and_the_emitted_code_changed : given_an_emitted_assembly
{
    [Theory]
    [InlineData(20, "Rule", "rules", true)]
    [InlineData(21, "Rule", "rules", false)]
    [InlineData(20, "Renamed", "rules", false)]
    [InlineData(20, "Rule", "changed", false)]
    public void should_change_the_digest(int constant, string method, string resource, bool emptyBody)
    {
        var digest = ManagedAssemblyDigest.TryCompute(Write(Emit(constant, method, resource, emptyBody: emptyBody)));
        digest.ShouldNotBeNull();
        digest.ShouldNotEqual(Original);
    }
}
