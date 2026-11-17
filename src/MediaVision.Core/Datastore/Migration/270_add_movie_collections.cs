using System;
using System.Data;
using System.Linq;
using Dapper;
using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;
using MediaVision.Core.Parser;

namespace MediaVision.Core.Datastore.Migration;

[Migration(270)]
public class add_movie_collections : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieCollections")
            .WithColumn("TmdbId").AsInt32().Nullable()
            .WithColumn("Title").AsString().NotNullable()
            .WithColumn("CleanTitle").AsString().NotNullable()
            .WithColumn("SortTitle").AsString().NotNullable()
            .WithColumn("Overview").AsString().Nullable()
            .WithColumn("Monitored").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("QualityProfileId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("RootFolderId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("SearchOnAdd").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("MinimumAvailability").AsInt32().NotNullable().WithDefaultValue(3)
            .WithColumn("LastInfoSync").AsDateTime().Nullable()
            .WithColumn("Images").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("Added").AsDateTime().Nullable()
            .WithColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");

        Create.TableForModel("MovieCollectionMembers")
            .WithColumn("MovieCollectionId").AsInt32().NotNullable()
            .WithColumn("ImdbId").AsString().Nullable()
            .WithColumn("TmdbId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Title").AsString().NotNullable()
            .WithColumn("Year").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Status").AsInt32().NotNullable().WithDefaultValue(1)
            .WithColumn("InCinemas").AsDateTime().Nullable()
            .WithColumn("PhysicalRelease").AsDateTime().Nullable()
            .WithColumn("DigitalRelease").AsDateTime().Nullable()
            .WithColumn("Overview").AsString().Nullable()
            .WithColumn("Runtime").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Genres").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("Images").AsString().NotNullable().WithDefaultValue("[]");

        Alter.Table("Movies")
            .AddColumn("CollectionId")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);

        Execute.WithConnection(SeedCollections);
    }

    private static void SeedCollections(
        IDbConnection connection,
        IDbTransaction transaction)
    {
        var movies = connection.Query<Movie270>(
            @"SELECT ""Id"", ""ImdbId"", ""TmdbId"", ""Title"", ""Year"",
                     ""Status"", ""InCinemas"", ""PhysicalRelease"",
                     ""DigitalRelease"", ""Overview"", ""Runtime"", ""Genres"",
                     ""Images"", ""CollectionTitle"", ""CollectionTmdbId"",
                     ""QualityProfileId"", ""RootFolderId"",
                     ""MinimumAvailability"", ""Tags""
              FROM ""Movies""
              WHERE COALESCE(""CollectionTmdbId"", 0) > 0
                 OR TRIM(COALESCE(""CollectionTitle"", '')) <> ''",
            transaction: transaction).ToList();

        var groups = movies
            .GroupBy(movie =>
                movie.CollectionTmdbId > 0
                    ? $"tmdb:{movie.CollectionTmdbId}"
                    : $"title:{movie.CollectionTitle?.Trim().ToLowerInvariant()}")
            .ToList();

        foreach (var group in groups)
        {
            var first = group.First();
            var title = string.IsNullOrWhiteSpace(first.CollectionTitle)
                ? $"Collection {first.CollectionTmdbId}"
                : first.CollectionTitle.Trim();

            connection.Execute(
                @"INSERT INTO ""MovieCollections""
                    (""TmdbId"", ""Title"", ""CleanTitle"", ""SortTitle"",
                     ""Overview"", ""Monitored"", ""QualityProfileId"",
                     ""RootFolderId"", ""SearchOnAdd"",
                     ""MinimumAvailability"", ""LastInfoSync"", ""Images"",
                     ""Added"", ""Tags"")
                  VALUES
                    (@TmdbId, @Title, @CleanTitle, @SortTitle,
                     NULL, 0, @QualityProfileId, @RootFolderId, 0,
                     @MinimumAvailability, NULL, '[]',
                     @Added, @Tags)",
                new
                {
                    TmdbId = first.CollectionTmdbId > 0
                        ? first.CollectionTmdbId
                        : (int?)null,
                    Title = title,
                    CleanTitle = title.CleanMovieTitle(),
                    SortTitle = Parser.Parser.NormalizeTitle(title),
                    first.QualityProfileId,
                    first.RootFolderId,
                    first.MinimumAvailability,
                    Added = DateTime.UtcNow,
                    Tags = string.IsNullOrWhiteSpace(first.Tags)
                        ? "[]"
                        : first.Tags
                },
                transaction);

            var collectionId = connection.ExecuteScalar<int>(
                "SELECT last_insert_rowid()",
                transaction: transaction);

            foreach (var movie in group)
            {
                connection.Execute(
                    @"UPDATE ""Movies""
                      SET ""CollectionId"" = @CollectionId
                      WHERE ""Id"" = @Id",
                    new { CollectionId = collectionId, movie.Id },
                    transaction);

                connection.Execute(
                    @"INSERT INTO ""MovieCollectionMembers""
                        (""MovieCollectionId"", ""ImdbId"", ""TmdbId"",
                         ""Title"", ""Year"", ""Status"", ""InCinemas"",
                         ""PhysicalRelease"", ""DigitalRelease"", ""Overview"",
                         ""Runtime"", ""Genres"", ""Images"")
                      VALUES
                        (@MovieCollectionId, @ImdbId, @TmdbId,
                         @Title, @Year, @Status, @InCinemas,
                         @PhysicalRelease, @DigitalRelease, @Overview,
                         @Runtime, @Genres, @Images)",
                    new
                    {
                        MovieCollectionId = collectionId,
                        movie.ImdbId,
                        movie.TmdbId,
                        movie.Title,
                        movie.Year,
                        movie.Status,
                        movie.InCinemas,
                        movie.PhysicalRelease,
                        movie.DigitalRelease,
                        movie.Overview,
                        movie.Runtime,
                        Genres = string.IsNullOrWhiteSpace(movie.Genres)
                            ? "[]"
                            : movie.Genres,
                        Images = string.IsNullOrWhiteSpace(movie.Images)
                            ? "[]"
                            : movie.Images
                    },
                    transaction);
            }
        }
    }

    private sealed class Movie270
    {
        public int Id { get; set; }
        public string ImdbId { get; set; }
        public int TmdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public int Status { get; set; }
        public DateTime? InCinemas { get; set; }
        public DateTime? PhysicalRelease { get; set; }
        public DateTime? DigitalRelease { get; set; }
        public string Overview { get; set; }
        public int Runtime { get; set; }
        public string Genres { get; set; }
        public string Images { get; set; }
        public string CollectionTitle { get; set; }
        public int CollectionTmdbId { get; set; }
        public int QualityProfileId { get; set; }
        public int RootFolderId { get; set; }
        public int MinimumAvailability { get; set; }
        public string Tags { get; set; }
    }
}
