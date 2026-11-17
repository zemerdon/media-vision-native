using System;
using System.Collections.Generic;
using System.Data;
using System.Text.RegularExpressions;
using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(236)]
public class allow_imdb_only_series : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        IfDatabase(ProcessorIdConstants.SQLite).Execute.WithConnection(RebuildSqliteSeriesTable);

        IfDatabase(ProcessorIdConstants.PostgreSQL).Execute.Sql("""
            DO $$
            DECLARE
                constraint_name text;
            BEGIN
                SELECT con.conname
                INTO constraint_name
                FROM pg_constraint con
                JOIN pg_class rel ON rel.oid = con.conrelid
                JOIN pg_namespace nsp ON nsp.oid = rel.relnamespace
                JOIN pg_attribute att ON att.attrelid = rel.oid AND att.attnum = ANY(con.conkey)
                WHERE rel.relname = 'Series'
                  AND con.contype = 'u'
                  AND array_length(con.conkey, 1) = 1
                  AND att.attname = 'TvdbId'
                LIMIT 1;

                IF constraint_name IS NOT NULL THEN
                    EXECUTE format('ALTER TABLE "Series" DROP CONSTRAINT %I', constraint_name);
                END IF;

                DROP INDEX IF EXISTS "IX_Series_TvdbId";
                CREATE UNIQUE INDEX "IX_Series_TvdbId" ON "Series" ("TvdbId") WHERE "TvdbId" > 0;
            END $$;
            """);
    }

    private static void RebuildSqliteSeriesTable(IDbConnection connection, IDbTransaction transaction)
    {
        var tableSql = ExecuteScalarString(
            connection,
            transaction,
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'Series';");

        if (string.IsNullOrWhiteSpace(tableSql))
        {
            throw new InvalidOperationException("Series table schema could not be read before migration 236.");
        }

        var tvdbUniquePattern = "(\\\"TvdbId\\\"\\s+INTEGER\\s+NOT\\s+NULL)\\s+UNIQUE";
        var withoutTvdbUnique = Regex.Replace(
            tableSql,
            tvdbUniquePattern,
            "$1",
            RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1));

        if (string.Equals(tableSql, withoutTvdbUnique, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Series.TvdbId inline UNIQUE constraint was not found; refusing an unsafe schema rewrite.");
        }

        var createTemporarySql = Regex.Replace(
            withoutTvdbUnique,
            "^CREATE\\s+TABLE\\s+\\\"Series\\\"",
            "CREATE TABLE \"Series_236\"",
            RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1));

        if (string.Equals(withoutTvdbUnique, createTemporarySql, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Series table CREATE statement could not be rewritten for migration 236.");
        }

        var schemaObjects = ReadSchemaObjects(connection, transaction);

        ExecuteNonQuery(connection, transaction, createTemporarySql);
        ExecuteNonQuery(connection, transaction, "INSERT INTO \"Series_236\" SELECT * FROM \"Series\";");
        ExecuteNonQuery(connection, transaction, "DROP TABLE \"Series\";");
        ExecuteNonQuery(connection, transaction, "ALTER TABLE \"Series_236\" RENAME TO \"Series\";");

        foreach (var schemaObject in schemaObjects)
        {
            if (string.Equals(schemaObject.Name, "IX_Series_TvdbId", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ExecuteNonQuery(connection, transaction, schemaObject.Sql);
        }

        ExecuteNonQuery(
            connection,
            transaction,
            "CREATE UNIQUE INDEX \"IX_Series_TvdbId\" ON \"Series\" (\"TvdbId\") WHERE \"TvdbId\" > 0;");
    }

    private static List<SchemaObject236> ReadSchemaObjects(IDbConnection connection, IDbTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT name, sql
            FROM sqlite_master
            WHERE tbl_name = 'Series'
              AND type IN ('index', 'trigger')
              AND sql IS NOT NULL
            ORDER BY type, name;
            """;

        using var reader = command.ExecuteReader();
        var result = new List<SchemaObject236>();
        while (reader.Read())
        {
            result.Add(new SchemaObject236(reader.GetString(0), reader.GetString(1)));
        }

        return result;
    }

    private static string ExecuteScalarString(IDbConnection connection, IDbTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }

    private static void ExecuteNonQuery(IDbConnection connection, IDbTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed record SchemaObject236(string Name, string Sql);
}
