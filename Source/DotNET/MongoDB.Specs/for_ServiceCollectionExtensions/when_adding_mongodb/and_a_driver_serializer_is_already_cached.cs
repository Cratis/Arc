// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class and_a_driver_serializer_is_already_cached : isolated_mongodb_defaults
{
    Type _driverErrorType;
    Type _initializationFailedType;
    Exception? _firstFailure;
    Exception? _secondFailure;

    void Establish()
    {
        _driverErrorType = GetIsolatedType(typeof(BsonSerializationException));
        _initializationFailedType = GetIsolatedType(typeof(MongoDBDefaultsInitializationFailed));
        GetIsolatedType(typeof(BsonSerializer))
            .GetMethod(nameof(BsonSerializer.LookupSerializer), [typeof(Type)])!
            .Invoke(null, [typeof(TimeSpan)]);
    }

    void Because()
    {
        _firstFailure = Catch.Exception(() => AddCratisMongoDB());
        _secondFailure = Catch.Exception(() => AddCratisMongoDB());
    }

    [Fact] void should_throw_the_original_driver_error_the_first_time() => (_firstFailure?.GetType()).ShouldEqual(_driverErrorType);
    [Fact] void should_report_the_same_failure_to_the_next_host() =>
        (_secondFailure?.GetType(), ReferenceEquals(_firstFailure, _secondFailure?.InnerException))
            .ShouldEqual(((Type?)_initializationFailedType, true));
}
