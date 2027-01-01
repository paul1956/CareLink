// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CareLink.PdfTimeSerialization;

/// <summary>Converts PDF schedule times to minute-precision JSON strings.</summary>
public sealed class PdfTimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType != JsonTokenType.String ||
            !TimeOnly.TryParse(reader.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly value) ||
            value.Ticks % TimeSpan.TicksPerMinute != 0
            ? throw new JsonException("A PDF schedule time must have minute precision.")
            : value;
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options)
    {
        if (value.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            throw new JsonException("A PDF schedule time must have minute precision.");
        }

        writer.WriteStringValue(value.ToString("H:mm", CultureInfo.InvariantCulture));
    }
}

/// <summary>Converts PDF durations to minute-precision JSON strings.</summary>
public sealed class PdfDurationJsonConverter :
    JsonConverter<TimeSpan>
{
    public override TimeSpan Read(ref Utf8JsonReader reader,
                                  Type typeToConvert,
                                  JsonSerializerOptions options)
    {
        const string Message =
            "A PDF duration must be nonnegative and have minute precision.";
        return reader.TokenType != JsonTokenType.String ||
            !TimeSpan.TryParse(reader.GetString(),
                               CultureInfo.InvariantCulture,
                               out TimeSpan value) ||
            value < TimeSpan.Zero || value.Ticks %
            TimeSpan.TicksPerMinute != 0
            ? throw new JsonException(Message)
            : value;
    }

    public override void Write(Utf8JsonWriter writer,
                               TimeSpan value,
                               JsonSerializerOptions options)
    {
        const string Message =
            "A PDF duration must be nonnegative and have minute precision.";
        if (value < TimeSpan.Zero || value.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            throw new JsonException(Message);
        }

        var format = value.Days > 0 ? @"d\.hh\:mm" : @"h\:mm";
        writer.WriteStringValue(value.ToString(format, CultureInfo.InvariantCulture));
    }
}
