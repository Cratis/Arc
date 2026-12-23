// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Represents a serializer for handling serialization of <see cref="TimeOnly"/>.
/// </summary>
/// <remarks>
/// Values are written as a BSON date, which holds milliseconds. Reading accepts that date and also text in exactly the
/// form <c>HH:mm:ss.fffffff</c>, which holds every digit of a <see cref="TimeOnly"/>.
/// </remarks>
public class TimeOnlySerializer : StructSerializerBase<TimeOnly>
{
    const string TextFormat = @"hh\:mm\:ss\.fffffff";

    /// <inheritdoc/>
    public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, TimeOnly value)
    {
        var dateTime = DateTime.UnixEpoch;
        dateTime += value.ToTimeSpan();
        var ticks = BsonUtils.ToMillisecondsSinceEpoch(dateTime);
        context.Writer.WriteDateTime(ticks);
    }

    /// <inheritdoc/>
    public override TimeOnly Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
    {
        // GetCurrentBsonType() fails when the name has not been read yet; the typed read methods skip the name themselves.
        if (context.Reader.State is BsonReaderState.Initial or BsonReaderState.ScopeDocument or BsonReaderState.Type)
        {
            context.Reader.ReadBsonType();
        }

        if (context.Reader.CurrentBsonType == BsonType.String)
        {
            // TimeOnly.ParseExact reads 24:00:00.0000000 on .NET 11. TimeSpan refuses any hour above 23.
            return TimeSpan.TryParseExact(context.Reader.ReadString(), TextFormat, CultureInfo.InvariantCulture, out var time)
                ? TimeOnly.FromTimeSpan(time)
                : throw new FormatException("A TimeOnly stored as text must have the form HH:mm:ss.fffffff.");
        }

        var ticks = context.Reader.ReadDateTime();
        var dateTime = BsonUtils.ToDateTimeFromMillisecondsSinceEpoch(ticks);
        return new TimeOnly(dateTime.Hour, dateTime.Minute, dateTime.Second, dateTime.Millisecond);
    }
}
