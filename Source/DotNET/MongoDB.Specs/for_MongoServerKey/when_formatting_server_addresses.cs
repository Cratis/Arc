// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoServerKey;

public class when_formatting_server_addresses : Specification
{
    readonly MongoServerAddress _first = new("first.example", 27017);
    readonly MongoServerAddress _second = new("second.example", 27017);
    string _key;

    void Because() => _key = MongoServerKey.Format([_first, _second]);

    [Fact] void should_use_the_same_key_regardless_of_server_order() =>
        _key.ShouldEqual(MongoServerKey.Format([_second, _first]));

    [Fact] void should_use_a_different_key_when_a_port_differs() =>
        _key.ShouldNotEqual(MongoServerKey.Format([_first, new MongoServerAddress(_second.Host, 27018)]));
}
