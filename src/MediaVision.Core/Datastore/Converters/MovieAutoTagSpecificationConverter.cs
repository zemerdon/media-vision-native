using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaVision.Core.Movies.AutoTagging.Specifications;

namespace MediaVision.Core.Datastore.Converters;

public class MovieAutoTagSpecificationConverter :
    JsonConverter<List<IMovieAutoTaggingSpecification>>
{
    public override void Write(
        Utf8JsonWriter writer,
        List<IMovieAutoTaggingSpecification> value,
        JsonSerializerOptions options)
    {
        var wrapped = value.Select(specification => new SpecificationWrapper
        {
            Type = specification.GetType().Name,
            Body = specification
        });

        JsonSerializer.Serialize(writer, wrapped, options);
    }

    public override List<IMovieAutoTaggingSpecification> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        ValidateToken(reader, JsonTokenType.StartArray);
        var results = new List<IMovieAutoTaggingSpecification>();

        reader.Read();
        while (reader.TokenType == JsonTokenType.StartObject)
        {
            reader.Read();
            ValidateToken(reader, JsonTokenType.PropertyName);
            reader.Read();
            ValidateToken(reader, JsonTokenType.String);
            var typeName = reader.GetString();

            reader.Read();
            ValidateToken(reader, JsonTokenType.PropertyName);
            reader.Read();
            ValidateToken(reader, JsonTokenType.StartObject);

            var type = Type.GetType(
                $"MediaVision.Core.Movies.AutoTagging.Specifications.{typeName}, MediaVision.Core",
                true);
            var item =
                (IMovieAutoTaggingSpecification)JsonSerializer.Deserialize(
                    ref reader,
                    type,
                    options);
            results.Add(item);

            reader.Read();
            reader.Read();
        }

        ValidateToken(reader, JsonTokenType.EndArray);
        return results;
    }

    private static void ValidateToken(
        Utf8JsonReader reader,
        JsonTokenType tokenType)
    {
        if (reader.TokenType != tokenType)
        {
            throw new JsonException(
                $"Invalid token: expected '{tokenType}' but received '{reader.TokenType}'");
        }
    }

    private class SpecificationWrapper
    {
        public string Type { get; set; }
        public object Body { get; set; }
    }
}
