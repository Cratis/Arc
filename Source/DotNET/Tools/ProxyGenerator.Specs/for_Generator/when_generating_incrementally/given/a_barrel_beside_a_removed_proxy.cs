// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally.given;

public abstract class a_barrel_beside_a_removed_proxy : a_previous_generation
{
    protected string Barrel;

    protected abstract string BarrelContent { get; }

    void Establish()
    {
        Barrel = Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts");
        File.WriteAllText(Barrel, BarrelContent);
    }
}
