// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_a_date : given.a_time_only_serializer
{
    TimeOnly _epoch;
    TimeOnly _lateInTheDay;
    TimeOnly _beforeReadingTheName;

    void Because()
    {
        _epoch = Deserialize(new BsonDateTime(0L));
        _lateInTheDay = Deserialize(new BsonDateTime(86399123L));
        _beforeReadingTheName = Deserialize(new BsonDateTime(86399123L), readName: false);
    }

    [Fact] void should_read_the_epoch_as_midnight() => _epoch.ShouldEqual(TimeOnly.MinValue);
    [Fact] void should_read_the_milliseconds() => _lateInTheDay.ShouldEqual(new TimeOnly(863991230000L));
    [Fact] void should_read_a_value_whose_name_has_not_been_read() => _beforeReadingTheName.ShouldEqual(new TimeOnly(863991230000L));
}
