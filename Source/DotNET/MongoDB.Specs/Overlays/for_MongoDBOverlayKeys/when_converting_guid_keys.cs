// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayKeys;

public class when_converting_guid_keys : Specification
{
    static readonly Guid _key = Guid.NewGuid();
    IReadOnlyCollection<BsonValue> _ids;

    void Because() => _ids = MongoDBOverlayKeys.ToIds(typeof(BsonDocument), [_key.ToString()]);

    [Fact] void should_match_the_key_stored_as_a_guid() => _ids.ShouldContain(new BsonBinaryData(_key, GuidRepresentation.Standard));
    [Fact] void should_match_the_key_stored_as_text() => _ids.ShouldContain(new BsonString(_key.ToString()));
}
