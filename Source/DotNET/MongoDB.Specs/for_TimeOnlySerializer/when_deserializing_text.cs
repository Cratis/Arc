// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_text : given.a_time_only_serializer
{
    TimeOnly _midnight;
    TimeOnly _lateInTheDay;
    TimeOnly _beforeReadingTheName;

    void Because()
    {
        _midnight = Deserialize("00:00:00.0000000");
        _lateInTheDay = Deserialize("23:59:59.1234567");
        _beforeReadingTheName = Deserialize("23:59:59.1234567", readName: false);
    }

    [Fact] void should_read_midnight() => _midnight.ShouldEqual(TimeOnly.MinValue);
    [Fact] void should_read_every_digit() => _lateInTheDay.ShouldEqual(new TimeOnly(863991234567L));
    [Fact] void should_read_a_value_whose_name_has_not_been_read() => _beforeReadingTheName.ShouldEqual(new TimeOnly(863991234567L));
}
