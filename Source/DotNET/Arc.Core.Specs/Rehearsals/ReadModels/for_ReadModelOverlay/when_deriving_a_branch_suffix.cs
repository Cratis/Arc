// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels.for_ReadModelOverlay;

/// <summary>
/// Pins the vectors of Chronicle's BranchSuffix.For(BranchId), which this repeats because Chronicle's client does not expose it.
/// </summary>
public class when_deriving_a_branch_suffix : Specification
{
    /// <summary>
    /// Chronicle's own vector: SHA-256 of "a" starts with ca978112ca1bbdca; its first 50 bits in lowercase base32 are "zklycewkdo".
    /// </summary>
    [Fact] void should_derive_chronicles_suffix_for_a() => ReadModelOverlay.BranchSuffixFor("a").ShouldEqual("zklycewkdo");

    [Fact] void should_derive_chronicles_suffix_for_a_named_branch() => ReadModelOverlay.BranchSuffixFor("simulation-1").ShouldEqual("hrjj3msa7y");
}
