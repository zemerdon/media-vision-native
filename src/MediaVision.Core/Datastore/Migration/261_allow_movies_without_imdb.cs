using System;
using System.Collections.Generic;
using System.Data;
using System.Text.RegularExpressions;
using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(261)]
public class allow_movies_without_imdb : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        IfDatabase(ProcessorIdConstants.SQLite)
            .Execute
            .WithConnection(RebuildSqliteMoviesTable);

        IfDatabase(ProcessorIdConstants.PostgreSQL)
            .Execute
            .Sql("""
                ALTER TABLE "Movies"
                ALTER COLUMN "ImdbId" DROP NOT NULL;
                """);
    }

    private static void RebuildSqliteMoviesTable(
        IDbConnection connection,
        IDbTransaction transaction)
    {
        var tableSql = ExecuteScalarString(
            connection,
            transaction,
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'Movies';");

        if (string.IsNullOrWhiteSpace(tableSql))
        {
            throw new InvalidOperationException(
                "Movies table schema could not be read before migration 261.");
        }

        var withoutNotNull = Regex.Replace(
            tableSql,
            "(\\\"ImdbId\\\"\\s+TEXT)\\s+NOT\\s+NULL",
            "$1",
            RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1));

        if (string.Equals(
                tableSql,
                withoutNotNull,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Movies.ImdbId NOT NULL constraint was not found; refusing an unsafe schema rewrite.");
        }

        var createTemporarySql = Regex.Replace(
            withoutNotNull,
            "^CREATE\\s+TABLE\\s+\\\"Movies\\\"",
            "CREATE TABLE \"Movies_261\"",
            RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1));

        if (string.Equals(
                withoutNotNull,
                createTemporarySql,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Movies table CREATE statement could not be rewritten for migration 261.");
        }

        var schemaObjects =
            ReadSchemaObjects(connection, transaction);

        ExecuteNonQuery(
            connection,
            transaction,
            createTemporarySql);
        ExecuteNonQuery(
            connection,
            transaction,
            "INSERT INTO \"Movies_261\" SELECT * FROM \"Movies\";");
        ExecuteNonQuery(
            connection,
            transaction,
            "DROP TABLE \"Movies\";");
        ExecuteNonQuery(
            connection,
            transaction,
            "ALTER TABLE \"Movies_261\" RENAME TO \"Movies\";");

        foreach (var schemaObject in schemaObjects)
        {
            ExecuteNonQuery(
                connection,
                transaction,
                schemaObject.Sql);
        }
    }

    private static List<SchemaObject261> ReadSchemaObjects(
        IDbConnection connection,
        IDbTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT name, sql
            FROM sqlite_master
            WHERE tbl_name = 'Movies'
              AND type IN ('index', 'trigger')
              AND sql IS NOT NULL
            ORDER BY type, name;
            """;

        using var reader = command.ExecuteReader();
        var result = new List<SchemaObject261>();

        while (reader.Read())
        {
            result.Add(
                new SchemaObject261(
                    reader.GetString(0),
                    reader.GetString(1)));
        }

        return result;
    }

    private static string ExecuteScalarString(
        IDbConnection connection,
        IDbTransaction transaction,
        string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }

    private static void ExecuteNonQuery(
        IDbConnection connection,
        IDbTransaction transaction,
        string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed record SchemaObject261(
        string Name,
        string Sql);
}
