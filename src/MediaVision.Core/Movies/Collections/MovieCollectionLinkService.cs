using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Parser;

namespace MediaVision.Core.Movies.Collections;

public interface IMovieCollectionLinkService
{
    Movie Apply(Movie movie);
}

public class MovieCollectionLinkService :
    IMovieCollectionLinkService
{
    private readonly IMovieCollectionRepository _collectionRepository;
    private readonly IMovieCollectionMemberRepository _memberRepository;

    public MovieCollectionLinkService(
        IMovieCollectionRepository collectionRepository,
        IMovieCollectionMemberRepository memberRepository)
    {
        _collectionRepository = collectionRepository;
        _memberRepository = memberRepository;
    }

    public Movie Apply(Movie movie)
    {
        if (movie == null)
        {
            return null;
        }

        var hasTmdbMapping = movie.CollectionTmdbId > 0;
        var hasTitle = movie.CollectionTitle.IsNotNullOrWhiteSpace();

        if (!hasTmdbMapping && !hasTitle)
        {
            return movie;
        }

        var cleanTitle = (movie.CollectionTitle ??
                          $"Collection {movie.CollectionTmdbId}")
            .CleanMovieTitle();

        var collection = hasTmdbMapping
            ? _collectionRepository.FindByTmdbId(movie.CollectionTmdbId)
            : null;

        collection ??=
            _collectionRepository.FindByCleanTitle(cleanTitle);

        if (collection == null)
        {
            var title = movie.CollectionTitle.IsNotNullOrWhiteSpace()
                ? movie.CollectionTitle.Trim()
                : $"Collection {movie.CollectionTmdbId}";

            collection = _collectionRepository.Insert(
                new MovieCollection
                {
                    TmdbId = hasTmdbMapping
                        ? movie.CollectionTmdbId
                        : null,
                    Title = title,
                    CleanTitle = title.CleanMovieTitle(),
                    SortTitle = Parser.Parser.NormalizeTitle(title),
                    Monitored = false,
                    SearchOnAdd = false,
                    QualityProfileId = movie.QualityProfileId,
                    RootFolderId = movie.RootFolderId,
                    MinimumAvailability = movie.MinimumAvailability,
                    Added = DateTime.UtcNow,
                    Tags = new HashSet<int>(
                        movie.Tags ?? new HashSet<int>())
                });
        }
        else if (!collection.TmdbId.HasValue &&
                 hasTmdbMapping)
        {
            collection.TmdbId = movie.CollectionTmdbId;
            _collectionRepository.Update(collection);
        }

        movie.CollectionId = collection.Id;
        UpsertMember(collection.Id, movie);

        return movie;
    }

    private void UpsertMember(int collectionId, Movie movie)
    {
        var imdbId = Parser.Parser.NormalizeImdbId(movie.ImdbId);
        var members = _memberRepository.AllForCollection(collectionId);

        var member = members.FirstOrDefault(candidate =>
            imdbId != null &&
            Parser.Parser.NormalizeImdbId(candidate.ImdbId) == imdbId);

        member ??= members.FirstOrDefault(candidate =>
            movie.TmdbId > 0 &&
            candidate.TmdbId == movie.TmdbId);

        if (member == null)
        {
            member = new MovieCollectionMember
            {
                MovieCollectionId = collectionId
            };
        }

        member.ImdbId = imdbId;
        member.TmdbId = movie.TmdbId;
        member.Title = movie.Title;
        member.Year = movie.Year;
        member.Status = movie.Status;
        member.InCinemas = movie.InCinemas;
        member.PhysicalRelease = movie.PhysicalRelease;
        member.DigitalRelease = movie.DigitalRelease;
        member.Overview = movie.Overview;
        member.Runtime = movie.Runtime;
        member.Genres = movie.Genres ?? new List<string>();
        member.Images = movie.Images ?? new List<MediaCover.MediaCover>();

        if (member.Id > 0)
        {
            _memberRepository.Update(member);
        }
        else
        {
            _memberRepository.Insert(member);
        }
    }
}
