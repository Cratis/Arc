// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_digesting_an_assembly;

public class and_the_file_is_not_a_managed_assembly : given_an_emitted_assembly
{
    void Because() => Result = ManagedAssemblyDigest.TryCompute(Write([1, 2, 3]));

    [Fact] void should_not_produce_a_digest() => Result.ShouldBeNull();
}
