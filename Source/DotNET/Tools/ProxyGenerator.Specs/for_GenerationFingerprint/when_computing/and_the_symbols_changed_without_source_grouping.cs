// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_computing;

public class and_the_symbols_changed_without_source_grouping : given_an_input
{
    void Establish() => File.AppendAllText(Path.ChangeExtension(AssemblyFile, ".pdb"), "changed");
    void Because() => Result = GenerationFingerprint.Compute(AssemblyFile, Arguments, Header, Identity);
    [Fact] void should_keep_the_fingerprint() => Result.ShouldEqual(Original);
}
