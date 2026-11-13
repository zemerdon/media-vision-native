using System;
using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Datastore.Converters
{
    internal static class PersistedQualityCompatibility
    {
        internal static Quality ParsePersistedId(int id)
        {
            // Quality.FindById remains Series-only. Movies may persist
            // higher Radarr IDs, and Movie repositories normalize collisions.
            if (Quality.AllLookup.TryGetValue(id, out var quality))
            {
                return quality;
            }

            if (MovieQualityCatalog.TryFindById(id, out quality))
            {
                return quality;
            }

            return Quality.FindById(id);
        }
    }

    public class QualityIntConverter : JsonConverter<Quality>
    {
        public override Quality Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var item = reader.GetInt32();
            return PersistedQualityCompatibility.ParsePersistedId(item);
        }

        public override void Write(Utf8JsonWriter writer, Quality value, JsonSerializerOptions options)
        {
            writer.WriteNumberValue((int)value);
        }
    }

    public class DapperQualityIntConverter : SqlMapper.TypeHandler<Quality>
    {
        public override void SetValue(IDbDataParameter parameter, Quality value)
        {
            parameter.Value = value == null ? 0 : (int)value;
        }

        public override Quality Parse(object value)
        {
            return PersistedQualityCompatibility.ParsePersistedId(Convert.ToInt32(value));
        }
    }
}
