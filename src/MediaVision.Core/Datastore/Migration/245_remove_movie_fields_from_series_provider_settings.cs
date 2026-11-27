using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MediaVision.Core.Datastore.Migration;

[Migration(245)]
public class remove_movie_fields_from_series_provider_settings : MediaVisionMigrationBase
{
    private static readonly string[] SeriesIndexerMovieFields =
    {
        "movieCategories"
    };

    private static readonly string[] SeriesDownloadClientMovieFields =
    {
        "movieCategory",
        "movieImportedCategory",
        "recentMoviePriority",
        "olderMoviePriority"
    };

    protected override void MainDbUpgrade()
    {
        Execute.WithConnection((connection, transaction) =>
            RemoveFields(
                connection,
                transaction,
                "Indexers",
                new[] { "NewznabSettings", "TorznabSettings" },
                SeriesIndexerMovieFields));

        Execute.WithConnection((connection, transaction) =>
            RemoveFields(
                connection,
                transaction,
                "DownloadClients",
                new[] { "SabnzbdSettings", "QBittorrentSettings" },
                SeriesDownloadClientMovieFields));
    }

    private static void RemoveFields(
        IDbConnection connection,
        IDbTransaction transaction,
        string tableName,
        IReadOnlyCollection<string> configContracts,
        IReadOnlyCollection<string> fields)
    {
        var rows = new List<(int Id, string Settings)>();

        using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText =
                $"SELECT \"Id\", \"Settings\" FROM \"{tableName}\" WHERE \"ConfigContract\" IN ({string.Join(", ", configContracts.Select((_, index) => $"@contract{index}"))})";

            var index = 0;
            foreach (var contract in configContracts)
            {
                var parameter = selectCommand.CreateParameter();
                parameter.ParameterName = $"@contract{index++}";
                parameter.Value = contract;
                selectCommand.Parameters.Add(parameter);
            }

            using var reader = selectCommand.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(1))
                {
                    rows.Add((reader.GetInt32(0), reader.GetString(1)));
                }
            }
        }

        foreach (var row in rows)
        {
            JObject settings;

            try
            {
                settings = JObject.Parse(row.Settings);
            }
            catch (JsonException)
            {
                continue;
            }

            var propertiesToRemove = settings.Properties()
                .Where(property => fields.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (propertiesToRemove.Count == 0)
            {
                continue;
            }

            foreach (var property in propertiesToRemove)
            {
                property.Remove();
            }

            using var updateCommand = connection.CreateCommand();
            updateCommand.Transaction = transaction;
            updateCommand.CommandText =
                $"UPDATE \"{tableName}\" SET \"Settings\" = @settings WHERE \"Id\" = @id";

            var settingsParameter = updateCommand.CreateParameter();
            settingsParameter.ParameterName = "@settings";
            settingsParameter.Value = settings.ToString(Formatting.None);
            updateCommand.Parameters.Add(settingsParameter);

            var idParameter = updateCommand.CreateParameter();
            idParameter.ParameterName = "@id";
            idParameter.Value = row.Id;
            updateCommand.Parameters.Add(idParameter);

            updateCommand.ExecuteNonQuery();
        }
    }
}
