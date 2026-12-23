// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Cratis.Arc.MongoDB.for_TimeOnlySerializer.given;

public class a_time_only_serializer : Specification
{
    protected static TimeOnly Deserialize(BsonValue storedValue, bool readName = true)
    {
        using var reader = new BsonDocumentReader(new BsonDocument("value", storedValue));
        reader.ReadStartDocument();
        if (readName)
        {
            reader.ReadName();
        }

        var result = new TimeOnlySerializer().Deserialize(BsonDeserializationContext.CreateRoot(reader), default);

        reader.ReadEndDocument();
        return result;
    }

    protected static BsonValue Serialize(TimeOnly value)
    {
        var document = new BsonDocument();
        using var writer = new BsonDocumentWriter(document);
        writer.WriteStartDocument();
        writer.WriteName("value");
        new TimeOnlySerializer().Serialize(BsonSerializationContext.CreateRoot(writer), default, value);
        writer.WriteEndDocument();
        return document["value"];
    }
}
