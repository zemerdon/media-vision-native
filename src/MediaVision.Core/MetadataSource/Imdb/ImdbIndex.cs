using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface IImdbIndex
    {
        bool Exists();
        DateTime? LastBuilt();
        ImdbTitleEntry GetTitle(string imdbId);
        ImdbTitleEntry GetSeries(string imdbId);
        List<ImdbTitleEntry> SearchTitles(string term, int? year, IReadOnlyCollection<string> titleTypes, int limit = 20);
        List<ImdbEpisodeEntry> GetEpisodes(string imdbId);
        void Rebuild(Action<IImdbIndexWriter> build, DateTime builtAt);
    }

    public interface IImdbIndexWriter
    {
        void AddTitle(ImdbTitleEntry title);
        void AddEpisode(ImdbEpisodeEntry episode);
    }

    public class ImdbIndex : IImdbIndex
    {
        private const string MetaTable = "IndexMeta";
        private const string TitleTable = "Titles";
        private const string EpisodeTable = "Episodes";

        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;
        private readonly object _lock = new object();

        public ImdbIndex(IAppFolderInfo appFolderInfo, IDiskProvider diskProvider, Logger logger)
        {
            _appFolderInfo = appFolderInfo;
            _diskProvider = diskProvider;
            _logger = logger;
        }

        private string DatabasePath => Path.Combine(_appFolderInfo.AppDataFolder, "imdb.db");

        public bool Exists()
        {
            return _diskProvider.FileExists(DatabasePath);
        }

        public DateTime? LastBuilt()
        {
            if (!Exists())
            {
                return null;
            }

            try
            {
                using var connection = Open(DatabasePath, true);
                using var command = connection.CreateCommand();

                command.CommandText = $"SELECT \"Value\" FROM \"{MetaTable}\" WHERE \"Key\" = 'BuiltAt'";

                var value = command.ExecuteScalar() as string;

                return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ? parsed : null;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to read the IMDb index timestamp");
                return null;
            }
        }

        public ImdbTitleEntry GetTitle(string imdbId)
        {
            var tconst = ImdbTsvReader.ParseTconst(imdbId);

            if (!Exists() || tconst <= 0)
            {
                return null;
            }

            try
            {
                using var connection = Open(DatabasePath, true);
                using var command = connection.CreateCommand();

                command.CommandText =
                    $"SELECT \"Tconst\", \"TitleType\", \"PrimaryTitle\", \"OriginalTitle\", \"StartYear\", \"EndYear\", \"RuntimeMinutes\", \"Genres\" " +
                    $"FROM \"{TitleTable}\" WHERE \"Tconst\" = @tconst";
                command.Parameters.AddWithValue("@tconst", tconst);

                using var reader = command.ExecuteReader();

                return reader.Read() ? ReadTitle(reader) : null;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to read IMDb title {0}", imdbId);
                return null;
            }
        }

        public List<ImdbTitleEntry> SearchTitles(
            string term,
            int? year,
            IReadOnlyCollection<string> titleTypes,
            int limit = 20)
        {
            if (!Exists() || string.IsNullOrWhiteSpace(term))
            {
                return new List<ImdbTitleEntry>();
            }

            limit = Math.Clamp(limit, 1, 100);

            // Explicit identity lookup is never a title-prefix search.
            var identity = term.Trim().ToLowerInvariant();
            if (Regex.IsMatch(identity, @"^tt\d{7,}$"))
            {
                var known = GetTitle(identity);
                return known != null &&
                       (!year.HasValue || known.StartYear == year.Value) &&
                       (titleTypes == null || titleTypes.Count == 0 ||
                        titleTypes.Contains(known.TitleType, StringComparer.OrdinalIgnoreCase))
                    ? new List<ImdbTitleEntry> { known }
                    : new List<ImdbTitleEntry>();
            }

            try
            {
                using var connection = Open(DatabasePath, true);
                using var command = connection.CreateCommand();

                var types = titleTypes?
                    .Where(type => !string.IsNullOrWhiteSpace(type))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? new List<string>();

                var typeClause = string.Empty;
                if (types.Count > 0)
                {
                    var typeParameters = new List<string>();
                    for (var i = 0; i < types.Count; i++)
                    {
                        var parameter = $"@type{i}";
                        typeParameters.Add(parameter);
                        command.Parameters.AddWithValue(parameter, types[i]);
                    }

                    typeClause = $" AND \"TitleType\" IN ({string.Join(", ", typeParameters)})";
                }

                command.CommandText =
                    $"SELECT \"Tconst\", \"TitleType\", \"PrimaryTitle\", \"OriginalTitle\", \"StartYear\", \"EndYear\", \"RuntimeMinutes\", \"Genres\" " +
                    $"FROM \"{TitleTable}\" " +
                    "WHERE (\"PrimaryTitle\" = @term COLLATE NOCASE OR \"OriginalTitle\" = @term COLLATE NOCASE " +
                    "OR \"PrimaryTitle\" LIKE @prefix COLLATE NOCASE OR \"OriginalTitle\" LIKE @prefix COLLATE NOCASE)" +
                    typeClause +
                    " ORDER BY CASE WHEN @year IS NOT NULL AND \"StartYear\" = @year THEN 0 ELSE 1 END, " +
                    "CASE WHEN \"PrimaryTitle\" = @term COLLATE NOCASE OR \"OriginalTitle\" = @term COLLATE NOCASE THEN 0 ELSE 1 END, " +
                    "\"StartYear\" DESC, \"PrimaryTitle\" COLLATE NOCASE LIMIT @limit";

                command.Parameters.AddWithValue("@term", term.Trim());
                command.Parameters.AddWithValue("@prefix", term.Trim() + "%");
                command.Parameters.AddWithValue("@year", year.HasValue ? year.Value : DBNull.Value);
                command.Parameters.AddWithValue("@limit", limit);

                var results = new List<ImdbTitleEntry>();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        results.Add(ReadTitle(reader));
                    }
                }

                // A legacy local index stores literal IMDb punctuation. Use
                // bounded indexed prefix reads and compare the complete
                // normalized title, not fuzzy similarity or a guessed ID.
                // Keep original candidates and all recovered identities up
                // to the requested limit (a saturated page stays saturated).
                return RecoverNormalizedTitles(connection, term, year, types, results, limit);
            }
            catch (Exception ex)
            {
                throw new ImdbMetadataServiceException($"Unable to search local IMDb titles for {term}", ex);
            }
        }

        private static string SearchTitleKey(string value)
        {
            return TitleSearchNormalizer.NormalizeQuery(value).ToLowerInvariant();
        }

        private static List<ImdbTitleEntry> RecoverNormalizedTitles(
            SQLiteConnection connection,
            string term,
            int? year,
            IReadOnlyList<string> types,
            List<ImdbTitleEntry> original,
            int limit)
        {
            var key = SearchTitleKey(term);
            var words = key.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0 || key.Length < 2)
            {
                return original;
            }

            var found = original.ToDictionary(title => title.Tconst);
            var first = words[0];

            // Avoid scanning every title beginning with a common article.
            var stem = words.Length > 1 && first is ("the" or "an" or "a")
                ? first + " " + words[1]
                : first;
            var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                stem,
                key
            };

            // Contractions and possessives can interrupt the first word.
            // This is retrieval only; the complete normalized name is
            // compared below and unrelated rows are never treated as matches.
            if (stem.Length >= 4 && (stem.EndsWith('s') || stem.EndsWith('t')))
            {
                prefixes.Add(stem[..^1]);
            }

            if (words.Length > 1)
            {
                prefixes.Add(first + ".");
                prefixes.Add(first + ":");
                prefixes.Add(first + "-");
            }

            const int maxRows = 1600;
            var saturated = false;
            var overflow = new Dictionary<long, ImdbTitleEntry>();
            foreach (var prefix in prefixes.Where(value => value.Length >= 2 &&
                         !value.Contains('%') && !value.Contains('_')))
            {
                foreach (var column in new[] { "PrimaryTitle", "OriginalTitle" })
                {
                    using var command = connection.CreateCommand();
                    var parameters = types.Select((type, index) =>
                    {
                        var parameter = $"@type{index}";
                        command.Parameters.AddWithValue(parameter, type);
                        return parameter;
                    }).ToList();
                    var typeClause = parameters.Count == 0 ? string.Empty :
                        $" AND \"TitleType\" IN ({string.Join(", ", parameters)})";
                    command.CommandText =
                        $"SELECT \"Tconst\", \"TitleType\", \"PrimaryTitle\", \"OriginalTitle\", \"StartYear\", \"EndYear\", \"RuntimeMinutes\", \"Genres\" " +
                        $"FROM \"{TitleTable}\" INDEXED BY \"IX_Titles_{column}\" WHERE \"{column}\" LIKE @prefix COLLATE NOCASE" +
                        typeClause + " LIMIT @bound";
                    command.Parameters.AddWithValue("@prefix", prefix + "%");
                    command.Parameters.AddWithValue("@bound", maxRows + 1);
                    using var reader = command.ExecuteReader();
                    var count = 0;
                    while (reader.Read())
                    {
                        var title = ReadTitle(reader);
                        count++;
                        if (SearchTitleKey(title.PrimaryTitle) == key ||
                            SearchTitleKey(title.OriginalTitle) == key)
                        {
                            found.TryAdd(title.Tconst, title);
                        }
                        else if (overflow.Count < limit)
                        {
                            overflow.TryAdd(title.Tconst, title);
                        }
                    }

                    saturated |= count > maxRows;
                }
            }

            // If the bounded recovery scan could have omitted a rival,
            // preserve a full result page as an explicit ambiguity signal.
            // These are actual provider rows, not invented sentinel titles.
            if (saturated && found.Count < limit)
            {
                foreach (var title in overflow.Values)
                {
                    found.TryAdd(title.Tconst, title);
                    if (found.Count >= limit)
                    {
                        break;
                    }
                }
            }

            return found.Values
                .OrderByDescending(title => year.HasValue && title.StartYear == year.Value)
                .ThenByDescending(title => SearchTitleKey(title.PrimaryTitle) == key ||
                                           SearchTitleKey(title.OriginalTitle) == key)
                .ThenByDescending(title => title.StartYear)
                .ThenBy(title => title.Tconst)
                .Take(limit)
                .ToList();
        }

        public ImdbTitleEntry GetSeries(string imdbId)
        {
            var tconst = ImdbTsvReader.ParseTconst(imdbId);

            if (!Exists() || tconst <= 0)
            {
                return null;
            }

            try
            {
                using var connection = Open(DatabasePath, true);
                using var command = connection.CreateCommand();

                command.CommandText =
                    $"SELECT \"Tconst\", \"TitleType\", \"PrimaryTitle\", \"OriginalTitle\", \"StartYear\", \"EndYear\", \"RuntimeMinutes\", \"Genres\" " +
                    $"FROM \"{TitleTable}\" WHERE \"Tconst\" = @tconst AND \"TitleType\" <> 'tvEpisode'";
                command.Parameters.AddWithValue("@tconst", tconst);

                using var reader = command.ExecuteReader();

                return reader.Read() ? ReadTitle(reader) : null;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to read IMDb title {0}", imdbId);
                return null;
            }
        }

        public List<ImdbEpisodeEntry> GetEpisodes(string imdbId)
        {
            var parentTconst = ImdbTsvReader.ParseTconst(imdbId);

            if (!Exists() || parentTconst <= 0)
            {
                return new List<ImdbEpisodeEntry>();
            }

            try
            {
                using var connection = Open(DatabasePath, true);
                using var command = connection.CreateCommand();

                command.CommandText =
                    $"SELECT e.\"Tconst\", e.\"ParentTconst\", e.\"SeasonNumber\", e.\"EpisodeNumber\", " +
                    $"t.\"PrimaryTitle\", t.\"OriginalTitle\", COALESCE(t.\"RuntimeMinutes\", 0) " +
                    $"FROM \"{EpisodeTable}\" e LEFT JOIN \"{TitleTable}\" t ON t.\"Tconst\" = e.\"Tconst\" " +
                    "WHERE e.\"ParentTconst\" = @parent " +
                    "ORDER BY e.\"SeasonNumber\", e.\"EpisodeNumber\", e.\"Tconst\"";
                command.Parameters.AddWithValue("@parent", parentTconst);

                var result = new List<ImdbEpisodeEntry>();

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    result.Add(new ImdbEpisodeEntry
                    {
                        Tconst = reader.GetInt64(0),
                        ParentTconst = reader.GetInt64(1),
                        SeasonNumber = reader.GetInt32(2),
                        EpisodeNumber = reader.GetInt32(3),
                        PrimaryTitle = reader.IsDBNull(4) ? null : reader.GetString(4),
                        OriginalTitle = reader.IsDBNull(5) ? null : reader.GetString(5),
                        RuntimeMinutes = reader.GetInt32(6)
                    });
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to read IMDb episodes for {0}", imdbId);
                return new List<ImdbEpisodeEntry>();
            }
        }

        public void Rebuild(Action<IImdbIndexWriter> build, DateTime builtAt)
        {
            lock (_lock)
            {
                var temporaryPath = DatabasePath + ".building";

                if (_diskProvider.FileExists(temporaryPath))
                {
                    _diskProvider.DeleteFile(temporaryPath);
                }

                try
                {
                    using (var connection = Open(temporaryPath, false))
                    {
                        CreateSchema(connection);

                        using var transaction = connection.BeginTransaction();
                        using var writer = new Writer(connection, transaction);

                        build(writer);

                        using (var meta = connection.CreateCommand())
                        {
                            meta.Transaction = transaction;
                            meta.CommandText = $"INSERT INTO \"{MetaTable}\" (\"Key\", \"Value\") VALUES ('BuiltAt', @value)";
                            meta.Parameters.AddWithValue("@value", builtAt.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
                            meta.ExecuteNonQuery();
                        }

                        transaction.Commit();
                    }

                    SQLiteConnection.ClearAllPools();

                    if (_diskProvider.FileExists(DatabasePath))
                    {
                        _diskProvider.DeleteFile(DatabasePath);
                    }

                    _diskProvider.MoveFile(temporaryPath, DatabasePath, true);
                    _logger.Info("IMDb index rebuilt at {0}", DatabasePath);
                }
                catch
                {
                    SQLiteConnection.ClearAllPools();

                    if (_diskProvider.FileExists(temporaryPath))
                    {
                        _diskProvider.DeleteFile(temporaryPath);
                    }

                    throw;
                }
            }
        }

        private static SQLiteConnection Open(string path, bool readOnly)
        {
            var builder = new SQLiteConnectionStringBuilder
            {
                DataSource = path,
                ReadOnly = readOnly
            };

            if (!readOnly)
            {
                builder.JournalMode = SQLiteJournalModeEnum.Off;
                builder.SyncMode = SynchronizationModes.Off;
            }

            var connection = new SQLiteConnection(builder.ConnectionString);
            connection.Open();
            return connection;
        }

        private static void CreateSchema(SQLiteConnection connection)
        {
            using var command = connection.CreateCommand();

            command.CommandText =
                $"CREATE TABLE \"{MetaTable}\" (\"Key\" TEXT PRIMARY KEY, \"Value\" TEXT NOT NULL);" +
                $"CREATE TABLE \"{TitleTable}\" (" +
                "\"Tconst\" INTEGER PRIMARY KEY," +
                "\"TitleType\" TEXT NOT NULL," +
                "\"PrimaryTitle\" TEXT," +
                "\"OriginalTitle\" TEXT," +
                "\"StartYear\" INTEGER NOT NULL," +
                "\"EndYear\" INTEGER NOT NULL," +
                "\"RuntimeMinutes\" INTEGER NOT NULL," +
                "\"Genres\" TEXT NOT NULL);" +
                $"CREATE TABLE \"{EpisodeTable}\" (" +
                "\"Tconst\" INTEGER PRIMARY KEY," +
                "\"ParentTconst\" INTEGER NOT NULL," +
                "\"SeasonNumber\" INTEGER NOT NULL," +
                "\"EpisodeNumber\" INTEGER NOT NULL);" +
                $"CREATE INDEX \"IX_Titles_PrimaryTitle\" ON \"{TitleTable}\" (\"PrimaryTitle\" COLLATE NOCASE, \"StartYear\", \"TitleType\");" +
                $"CREATE INDEX \"IX_Titles_OriginalTitle\" ON \"{TitleTable}\" (\"OriginalTitle\" COLLATE NOCASE, \"StartYear\", \"TitleType\");" +
                $"CREATE INDEX \"IX_Episodes_ParentTconst\" ON \"{EpisodeTable}\" (\"ParentTconst\", \"SeasonNumber\", \"EpisodeNumber\");";

            command.ExecuteNonQuery();
        }

        private static ImdbTitleEntry ReadTitle(IDataRecord reader)
        {
            var genres = reader.IsDBNull(7) || string.IsNullOrWhiteSpace(reader.GetString(7))
                ? new List<string>()
                : reader.GetString(7).Split(',').ToList();

            return new ImdbTitleEntry
            {
                Tconst = reader.GetInt64(0),
                TitleType = reader.GetString(1),
                PrimaryTitle = reader.IsDBNull(2) ? null : reader.GetString(2),
                OriginalTitle = reader.IsDBNull(3) ? null : reader.GetString(3),
                StartYear = reader.GetInt32(4),
                EndYear = reader.GetInt32(5),
                RuntimeMinutes = reader.GetInt32(6),
                Genres = genres
            };
        }

        private sealed class Writer : IImdbIndexWriter, IDisposable
        {
            private readonly SQLiteCommand _titleCommand;
            private readonly SQLiteCommand _episodeCommand;

            public Writer(SQLiteConnection connection, SQLiteTransaction transaction)
            {
                _titleCommand = connection.CreateCommand();
                _titleCommand.Transaction = transaction;
                _titleCommand.CommandText =
                    $"INSERT OR REPLACE INTO \"{TitleTable}\" " +
                    "(\"Tconst\", \"TitleType\", \"PrimaryTitle\", \"OriginalTitle\", \"StartYear\", \"EndYear\", \"RuntimeMinutes\", \"Genres\") " +
                    "VALUES (@tconst, @type, @primary, @original, @start, @end, @runtime, @genres)";
                _titleCommand.Parameters.Add("@tconst", DbType.Int64);
                _titleCommand.Parameters.Add("@type", DbType.String);
                _titleCommand.Parameters.Add("@primary", DbType.String);
                _titleCommand.Parameters.Add("@original", DbType.String);
                _titleCommand.Parameters.Add("@start", DbType.Int32);
                _titleCommand.Parameters.Add("@end", DbType.Int32);
                _titleCommand.Parameters.Add("@runtime", DbType.Int32);
                _titleCommand.Parameters.Add("@genres", DbType.String);

                _episodeCommand = connection.CreateCommand();
                _episodeCommand.Transaction = transaction;
                _episodeCommand.CommandText =
                    $"INSERT OR REPLACE INTO \"{EpisodeTable}\" " +
                    "(\"Tconst\", \"ParentTconst\", \"SeasonNumber\", \"EpisodeNumber\") " +
                    "VALUES (@tconst, @parent, @season, @episode)";
                _episodeCommand.Parameters.Add("@tconst", DbType.Int64);
                _episodeCommand.Parameters.Add("@parent", DbType.Int64);
                _episodeCommand.Parameters.Add("@season", DbType.Int32);
                _episodeCommand.Parameters.Add("@episode", DbType.Int32);
            }

            public void AddTitle(ImdbTitleEntry title)
            {
                _titleCommand.Parameters["@tconst"].Value = title.Tconst;
                _titleCommand.Parameters["@type"].Value = title.TitleType;
                _titleCommand.Parameters["@primary"].Value = (object)title.PrimaryTitle ?? DBNull.Value;
                _titleCommand.Parameters["@original"].Value = (object)title.OriginalTitle ?? DBNull.Value;
                _titleCommand.Parameters["@start"].Value = title.StartYear;
                _titleCommand.Parameters["@end"].Value = title.EndYear;
                _titleCommand.Parameters["@runtime"].Value = title.RuntimeMinutes;
                _titleCommand.Parameters["@genres"].Value = string.Join(",", title.Genres ?? new List<string>());
                _titleCommand.ExecuteNonQuery();
            }

            public void AddEpisode(ImdbEpisodeEntry episode)
            {
                _episodeCommand.Parameters["@tconst"].Value = episode.Tconst;
                _episodeCommand.Parameters["@parent"].Value = episode.ParentTconst;
                _episodeCommand.Parameters["@season"].Value = episode.SeasonNumber;
                _episodeCommand.Parameters["@episode"].Value = episode.EpisodeNumber;
                _episodeCommand.ExecuteNonQuery();
            }

            public void Dispose()
            {
                _titleCommand.Dispose();
                _episodeCommand.Dispose();
            }
        }
    }
}
