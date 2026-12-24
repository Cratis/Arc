// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer.when_deserializing_text_in_another_form;

public class with_a_leading_space : given.a_time_only_serializer
{
    Exception _exception;

    void Because() => _exception = Catch.Exception(() => Deserialize(" 23:59:59.1234567"));

    [Fact] void should_refuse_it() => _exception.ShouldBeOfExactType<FormatException>();
}
