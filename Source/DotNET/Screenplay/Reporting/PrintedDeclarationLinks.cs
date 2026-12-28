// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Emission.Projections;
using Cratis.Arc.Screenplay.Emission.Slices;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Links facts to the declarations representing them in the document that was handed out.
/// </summary>
/// <param name="facts">The <see cref="ScreenplayFacts"/> the facts came from.</param>
/// <remarks>
/// A link is only made when it is certain: the document declares the address once, and one source declaration claims
/// it. Anything else stays without a link, and the report lists the fact as unresolved.
/// </remarks>
internal sealed class PrintedDeclarationLinks(ScreenplayFacts facts)
{
    readonly ScreenplayNaming _naming = new();

    /// <summary>
    /// Links the facts of a run.
    /// </summary>
    /// <param name="run">The run that printed the document.</param>
    /// <param name="known">The identities of the facts reported on.</param>
    /// <returns>The links.</returns>
    public IEnumerable<PrintedDeclarationLink> From(ScreenplayGenerationRun run, IEnumerable<FactId> known)
    {
        if (run.IsRefused)
        {
            return [];
        }

        var printed = PrintedAddress.In(run.Emission.Application).ToLookup(address => address);
        var reported = known.ToHashSet();
        var claims = Claims(run.EmittedModel, run.Emission.Containers ?? new Dictionary<string, string[]>())
            .Where(claim => reported.Contains(claim.Fact) && printed[claim.Address].Count() == 1)
            .Distinct()
            .ToArray();
        var byAddress = claims.ToLookup(claim => claim.Address);
        var byFact = claims.ToLookup(claim => claim.Fact);

        return claims
            .Where(claim => byAddress[claim.Address].Count() == 1 && byFact[claim.Fact].Count() == 1)
            .Select(claim => claim.Address.LinkTo(claim.Fact));
    }

    static IEnumerable<Claim> ClaimsOf(FactId? fact, PrintedAddress address) => fact is null ? [] : [new(fact, address)];

    IEnumerable<Claim> Claims(ApplicationModel model, IReadOnlyDictionary<string, string[]> containers) =>
        ModelDeclarations.SharedArtifactsOf(model).SelectMany(artifact => ClaimsOf(artifact, []))
            .Concat(model.Slices
                .Where(slice => containers.ContainsKey(slice.Namespace))
                .SelectMany(slice => ClaimsOf(slice, [.. containers[slice.Namespace], SliceSyntaxBuilder.NameOf(slice, _naming)])));

    IEnumerable<Claim> ClaimsOf(SliceModel slice, string[] container) =>
        ModelDeclarations.ArtifactsOf(slice with { Projections = [] }).SelectMany(artifact => ClaimsOf(artifact, container))
            .Concat(slice.Projections.SelectMany(projection => ClaimsOf(
                facts.ArtifactId(ArtifactKind.Projection, projection.DeclaredAt),
                PrintedAddress.Of(ArtifactKind.Projection, container, ProjectionSyntaxBuilder.GetName(projection, _naming.ToDeclarationName(projection.ReadModel), _naming)))))
            .Concat(slice.Specifications.SelectMany(specification => ClaimsOf(
                facts.ScenarioId(specification),
                PrintedAddress.OfSpecification(container, _naming.ToDeclarationName(specification.Name)))));

    IEnumerable<Claim> ClaimsOf(ModelDeclaration artifact, string[] container) =>
        ClaimsOf(
            facts.ArtifactId(artifact.Kind, artifact.DeclaredAt),
            PrintedAddress.Of(artifact.Kind, container, _naming.ToDeclarationName(artifact.Name)));

    sealed record Claim(FactId Fact, PrintedAddress Address);
}
