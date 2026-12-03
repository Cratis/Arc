// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_digesting_an_assembly;

public class and_only_the_build_stamp_and_symbols_changed : given_an_emitted_assembly
{
    void Because() => Result = ManagedAssemblyDigest.TryCompute(Write(Emit(symbols: "other")));

    [Fact] void should_compute_a_digest() => Original.ShouldNotBeNull();
    [Fact] void should_keep_the_digest() => Result.ShouldEqual(Original);
}
