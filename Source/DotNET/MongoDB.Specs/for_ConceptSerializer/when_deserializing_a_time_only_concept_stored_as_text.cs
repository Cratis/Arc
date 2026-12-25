// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ConceptSerializer.given;

namespace Cratis.Arc.MongoDB.for_ConceptSerializer;

public class when_deserializing_a_time_only_concept_stored_as_text : a_concept_serializer
{
    TimeOnlyConcept _result;

    void Because() => _result = Deserialize<TimeOnlyConcept>("23:59:59.1234567");

    [Fact] void should_read_every_digit() => _result.Value.ShouldEqual(new TimeOnly(863991234567L));
}
