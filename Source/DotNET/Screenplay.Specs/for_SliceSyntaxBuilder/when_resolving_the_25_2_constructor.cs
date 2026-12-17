// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Screenplay.Emission.Commands;
using Cratis.Arc.Screenplay.Emission.Constraints;
using Cratis.Arc.Screenplay.Emission.Events;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Emission.Projections;
using Cratis.Arc.Screenplay.Emission.Queries;
using Cratis.Arc.Screenplay.Emission.Reactors;
using Cratis.Arc.Screenplay.Emission.Screens;
using Cratis.Arc.Screenplay.Emission.Slices;
using Cratis.Arc.Screenplay.Emission.Specifications;
using Cratis.Arc.Screenplay.Emission.Types;

namespace Cratis.Arc.Screenplay.for_SliceSyntaxBuilder;

/// <summary>
/// Callers compiled against 25.2.x bind to the constructor without a capture builder. Removing it breaks them at
/// compile time and, for already compiled callers, when the runtime resolves the constructor.
/// </summary>
public class when_resolving_the_25_2_constructor : Specification
{
    static readonly Type[] _signature =
    [
        typeof(IScreenplayNaming),
        typeof(TypeReferenceConverter),
        typeof(CommandSyntaxBuilder),
        typeof(EventSyntaxBuilder),
        typeof(QuerySyntaxBuilder),
        typeof(ConstraintSyntaxBuilder),
        typeof(ReactorSyntaxBuilder),
        typeof(ProjectionSyntaxBuilder),
        typeof(ScreenSyntaxBuilder),
        typeof(SpecificationSyntaxBuilder)
    ];

    ConstructorInfo? _constructor;

    void Because() => _constructor = typeof(SliceSyntaxBuilder).GetConstructor(BindingFlags.Public | BindingFlags.Instance, _signature);

    [Fact] void should_keep_the_public_constructor() => _constructor.ShouldNotBeNull();
}
