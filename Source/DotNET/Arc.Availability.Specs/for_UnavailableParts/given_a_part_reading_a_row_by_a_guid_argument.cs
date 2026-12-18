// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Context;
using Cratis.Arc.Availability.Context.Providers;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Availability.for_UnavailableParts;

public class given_a_part_reading_a_row_by_a_guid_argument : given.an_availability_host
{
    protected static readonly Guid VesselId = Guid.Parse("6f1c2a4e-1b7d-4c39-9a0e-2d5b8f3e7a10");
    protected InMemoryReadModelQuery _query;

    protected override IEnumerable<Type> Types => [typeof(VesselCommand)];

    protected override ContextValueCatalog ValueCatalog
    {
        get
        {
            _query = new();
            _query.Add("VesselById", VesselId, new Dictionary<string, object?> { ["name"] = "Aurora" });
            return new ContextValueCatalog().Declare(new ContextValueDeclaration(
                "vessel", new ReadModelContextValueProvider(_query, "VesselById", "arguments.vesselId"), ContextScope.Application, Required: false));
        }
    }

    protected override void Configure(ArcAvailabilityOptions options) =>
        options.Gate<VesselCommand>(AvailabilityExpression.When(new ContextComparison("$context.vessel.name", ComparisonOperator.Equal, "Aurora")));

    protected Task<IReadOnlyList<UnavailablePart>> Ask(string arguments) =>
        _scope.ServiceProvider.GetRequiredService<IUnavailableParts>().Get(PartQuestion.From(typeof(VesselCommand).FullName!, arguments));

    public record VesselCommand(Guid? VesselId);
}
