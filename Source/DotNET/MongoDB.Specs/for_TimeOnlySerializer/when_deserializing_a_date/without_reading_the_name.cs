// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer.when_deserializing_a_date;

public class without_reading_the_name : given.a_time_only_serializer
{
    TimeOnly _result;

    void Because() => _result = Deserialize(new BsonDateTime(86399123L), readName: false);

    [Fact] void should_read_the_milliseconds() => _result.ShouldEqual(new TimeOnly(863991230000L));
}
