// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer;

public class when_deserializing_text_in_another_form : given.a_time_only_serializer
{
    Exception _empty;
    Exception _withoutFraction;
    Exception _withMilliseconds;
    Exception _hourTwentyFour;
    Exception _leadingSpace;

    void Because()
    {
        _empty = Catch.Exception(() => Deserialize(string.Empty));
        _withoutFraction = Catch.Exception(() => Deserialize("23:59:59"));
        _withMilliseconds = Catch.Exception(() => Deserialize("23:59:59.123"));
        _hourTwentyFour = Catch.Exception(() => Deserialize("24:00:00.0000000"));
        _leadingSpace = Catch.Exception(() => Deserialize(" 23:59:59.1234567"));
    }

    [Fact] void should_refuse_empty_text() => _empty.ShouldBeOfExactType<FormatException>();
    [Fact] void should_refuse_text_without_a_fraction() => _withoutFraction.ShouldBeOfExactType<FormatException>();
    [Fact] void should_refuse_text_with_only_milliseconds() => _withMilliseconds.ShouldBeOfExactType<FormatException>();
    [Fact] void should_refuse_hour_twenty_four() => _hourTwentyFour.ShouldBeOfExactType<FormatException>();
    [Fact] void should_refuse_a_leading_space() => _leadingSpace.ShouldBeOfExactType<FormatException>();
}
