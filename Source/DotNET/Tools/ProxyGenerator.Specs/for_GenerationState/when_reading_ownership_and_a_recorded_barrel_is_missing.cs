// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_GenerationState;

public class when_reading_ownership_and_a_recorded_barrel_is_missing : given_a_saved_state
{
    HashSet<string> _recordedBarrels;

    void Establish()
    {
        var barrel = Path.Combine(Folder, "index.ts");
        File.WriteAllText(barrel, "// A generated barrel.");
        GenerationState.Save(StateFile, Fingerprint, [Output, barrel], createdBarrels: [barrel]);
        File.Delete(barrel);
    }

    void Because() => _recordedBarrels = GenerationStateReader.ReadOwnership(StateFile).Barrels;

    [Fact] void should_drop_ownership_of_the_missing_barrel() => _recordedBarrels.ShouldBeEmpty();
}
