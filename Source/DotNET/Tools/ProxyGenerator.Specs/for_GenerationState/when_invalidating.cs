// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_GenerationState;

public class when_invalidating : given_a_saved_state
{
    void Because() => GenerationState.Invalidate(StateFile, [Output, Path.Combine(Folder, "missing.ts")]);

    [Fact] void should_not_be_up_to_date() => GenerationState.IsUpToDate(StateFile, Fingerprint).ShouldBeFalse();
    [Fact] void should_keep_the_existing_output() => GenerationStateReader.ReadProducedFiles(StateFile).ShouldContain(Path.GetFullPath(Output));
    [Fact] void should_not_claim_the_missing_output() => GenerationStateReader.ReadProducedFiles(StateFile).ShouldNotContain(Path.GetFullPath(Path.Combine(Folder, "missing.ts")));
}
