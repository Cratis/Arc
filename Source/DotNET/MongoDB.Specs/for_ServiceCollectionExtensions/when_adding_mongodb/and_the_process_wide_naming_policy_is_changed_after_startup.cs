// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;
using MongoDB.Bson.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class and_the_process_wide_naming_policy_is_changed_after_startup : isolated_mongodb_defaults
{
    string _fieldName;

    void Establish()
    {
        AddCratisMongoDB(new DefaultNamingPolicy());
        NamingPolicy = new CamelCaseNamingPolicy();
    }

    void Because()
    {
        var classMap = GetIsolatedType(typeof(BsonClassMap))
            .GetMethod(nameof(BsonClassMap.LookupClassMap), [typeof(Type)])!
            .Invoke(null, [typeof(SampleDocument)]);
        var memberMap = GetIsolatedType(typeof(BsonClassMap))
            .GetMethod(nameof(BsonClassMap.GetMemberMap), [typeof(string)])!
            .Invoke(classMap, [nameof(SampleDocument.DisplayName)]);
        _fieldName = (string)GetIsolatedType(typeof(BsonMemberMap))
            .GetProperty(nameof(BsonMemberMap.ElementName))!
            .GetValue(memberMap)!;
    }

    [Fact] void should_map_field_names_using_the_original_policy() => _fieldName.ShouldEqual("DisplayName");

    sealed class SampleDocument
    {
        public string DisplayName { get; set; } = string.Empty;
    }
}
