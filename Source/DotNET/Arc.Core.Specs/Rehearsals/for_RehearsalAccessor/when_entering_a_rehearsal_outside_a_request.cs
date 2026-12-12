// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals.for_RehearsalAccessor;

public class when_entering_a_rehearsal_outside_a_request : Specification
{
    RehearsalAccessor _accessor;
    RehearsalContext _inside;
    RehearsalContext _after;

    void Establish() => _accessor = new(Substitute.For<IHttpRequestContextAccessor>());

    void Because()
    {
        using (_accessor.Enter(new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default)))
        {
            _inside = _accessor.Current;
        }

        _after = _accessor.Current;
    }

    [Fact] void should_run_in_the_rehearsal_inside_the_scope() => _inside.Name.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_mark_the_context_as_set_in_code() => _inside.Trust.ShouldEqual(RehearsalTrust.Scope);
    [Fact] void should_return_to_production_after_the_scope() => _after.IsProduction.ShouldBeTrue();
}
