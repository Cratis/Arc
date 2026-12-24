// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_serializing : given.a_time_only_serializer
{
    BsonValue _result;

    void Because() => _result = Serialize(new TimeOnly(863991234567L));

    [Fact] void should_write_a_date_with_milliseconds() => _result.ShouldEqual(new BsonDateTime(86399123L));
}
