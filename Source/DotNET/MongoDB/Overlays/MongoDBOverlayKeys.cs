// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Concepts;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Turns the canonical keys of tombstones into the <c>_id</c> values documents store.
/// </summary>
/// <remarks>
/// Chronicle records the key of a removed instance as invariant text: a GUID in its lowercase form, a number in its
/// invariant form and a string as it is. The identifier of a document is whatever its identifier member serializes to,
/// so each key is parsed into that member's type and serialized with its serializer. The text itself is kept as well,
/// which covers string identifiers and anything that does not parse.
/// </remarks>
public static class MongoDBOverlayKeys
{
    /// <summary>
    /// Get the identifiers documents of a type store for canonical keys.
    /// </summary>
    /// <param name="documentType">The type of document.</param>
    /// <param name="keys">The canonical keys.</param>
    /// <returns>The <see cref="BsonValue"/> identifiers to match <c>_id</c> against.</returns>
    public static IReadOnlyCollection<BsonValue> ToIds(Type documentType, IEnumerable<string> keys)
    {
        var idMember = IdMemberOf(documentType);
        var ids = new HashSet<BsonValue>();
        foreach (var key in keys)
        {
            ids.Add(new BsonString(key));
            if (idMember is not null && ToId(idMember, key) is { } id)
            {
                ids.Add(id);
            }
            else if (idMember is null && Guid.TryParse(key, out var guid))
            {
                ids.Add(new BsonBinaryData(guid, GuidRepresentation.Standard));
            }
        }

        return ids;
    }

    static BsonMemberMap? IdMemberOf(Type documentType)
    {
        if (documentType == typeof(BsonDocument) || !documentType.IsClass)
        {
            return null;
        }

        return BsonClassMap.LookupClassMap(documentType).IdMemberMap;
    }

    static BsonValue? ToId(BsonMemberMap idMember, string key)
    {
        var memberType = idMember.MemberType;
        var valueType = memberType.IsConcept() ? memberType.GetConceptValueType() : memberType;
        if (Parse(key, valueType) is not { } value)
        {
            return null;
        }

        var member = memberType.IsConcept() ? ConceptFactory.CreateConceptInstance(memberType, value) : value;
        try
        {
            var document = new BsonDocument();
            using (var writer = new BsonDocumentWriter(document))
            {
                writer.WriteStartDocument();
                writer.WriteName("id");
                idMember.GetSerializer().Serialize(BsonSerializationContext.CreateRoot(writer), new BsonSerializationArgs { NominalType = memberType }, member);
                writer.WriteEndDocument();
            }

            return document["id"];
        }
        catch (Exception ex) when (ex is BsonSerializationException or InvalidCastException or FormatException)
        {
            return null;
        }
    }

    static object? Parse(string key, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string))
        {
            return key;
        }

        if (type == typeof(Guid))
        {
            return Guid.TryParse(key, out var guid) ? guid : null;
        }

        if (!typeof(IConvertible).IsAssignableFrom(type) || type.IsEnum)
        {
            return null;
        }

        try
        {
            return Convert.ChangeType(key, type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return null;
        }
    }
}
