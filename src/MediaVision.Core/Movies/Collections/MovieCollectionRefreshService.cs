using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.IndexerSearch;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Parser;
using NLog;
namespace MediaVision.Core.Movies.Collections;

public interface IMovieCollectionRefreshService
{
    MovieCollection Refresh(int collectionId, bool syncMissing = true);
    List<MovieCollection> RefreshAll(bool syncMissing = true);
    List<Movie> AddMissing(int collectionId);
    Movie AddMember(int collectionId, int memberId);
}

public class MovieCollectionRefreshService :
    IMovieCollectionRefreshService,
    IExecute<MovieCollectionRefreshCommand>
{
    private readonly IMovieCollectionService _collectionService;
    private readonly IMovieCollectionMemberRepository _memberRepository;
    private readonly IMovieCollectionMetadataLookup _metadataLookup;
    private readonly IMovieService _movieService;
    private readonly IAddMovieService _addMovieService;
    private readonly IMovieImportListExclusionService _exclusionService;
    private readonly IMovieRootFolderService _rootFolderService;
    private readonly IMovieQualityProfileService _qualityProfileService;
    private readonly IManageCommandQueue _commandQueue;
    private readonly Logger _logger;

    public MovieCollectionRefreshService(
        IMovieCollectionService collectionService,
        IMovieCollectionMemberRepository memberRepository,
        IMovieCollectionMetadataLookup metadataLookup,
        IMovieService movieService,
        IAddMovieService addMovieService,
        IMovieImportListExclusionService exclusionService,
        IMovieRootFolderService rootFolderService,
        IMovieQualityProfileService qualityProfileService,
        IManageCommandQueue commandQueue,
        Logger logger)
    {
        _collectionService = collectionService;
        _memberRepository = memberRepository;
        _metadataLookup = metadataLookup;
        _movieService = movieService;
        _addMovieService = addMovieService;
        _exclusionService = exclusionService;
        _rootFolderService = rootFolderService;
        _qualityProfileService = qualityProfileService;
        _commandQueue = commandQueue;
        _logger = logger;
    }

    public MovieCollection Refresh(
        int collectionId,
        bool syncMissing = true)
    {
        var collection = _collectionService.Get(collectionId);

        if (collection.TmdbId.GetValueOrDefault() > 0)
        {
            try
            {
                var result =
                    _metadataLookup.Get(collection.TmdbId.Value);

                if (result != null)
                {
                    ApplyRemoteMetadata(collection, result);
                    SyncMembers(collection, result.Members);
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Optional Movie collection refresh failed for {0}; preserving local collection and prior members",
                    collection.Title);
            }
        }

        collection.LastInfoSync = DateTime.UtcNow;
        _collectionService.Update(collection);

        if (syncMissing && collection.Monitored)
        {
            AddMissing(collection.Id);
        }

        return collection;
    }

    public List<MovieCollection> RefreshAll(
        bool syncMissing = true)
    {
        return _collectionService.All()
            .Select(collection =>
                Refresh(collection.Id, syncMissing))
            .ToList();
    }

    public List<Movie> AddMissing(int collectionId)
    {
        var collection = _collectionService.Get(collectionId);

        if (!collection.Monitored)
        {
            return new List<Movie>();
        }

        var added = new List<Movie>();

        foreach (var member in _memberRepository
                     .AllForCollection(collectionId)
                     .Where(IsEligibleForAutomaticAdd))
        {
            var movie = AddMemberInternal(
                collection,
                member,
                false);

            if (movie != null)
            {
                added.Add(movie);
            }
        }

        return added;
    }

    public Movie AddMember(
        int collectionId,
        int memberId)
    {
        var collection = _collectionService.Get(collectionId);
        var member = _memberRepository.Get(memberId);

        if (member.MovieCollectionId != collectionId)
        {
            throw new ValidationException(
                "Movie collection member does not belong to collection");
        }

        return AddMemberInternal(collection, member, true);
    }

    public void Execute(MovieCollectionRefreshCommand message)
    {
        if (message.CollectionIds.Empty())
        {
            RefreshAll();
            return;
        }

        foreach (var id in message.CollectionIds.Distinct())
        {
            Refresh(id);
        }
    }

    private Movie AddMemberInternal(
        MovieCollection collection,
        MovieCollectionMember member,
        bool explicitAdd)
    {
        var imdbId =
            Parser.Parser.NormalizeImdbId(member.ImdbId);
        var tmdbOwned = member.TmdbId > 0;
        if (!tmdbOwned && imdbId == null)
        {
            return null;
        }

        var existing = tmdbOwned
            ? _movieService.FindByTmdbId(member.TmdbId)
            : _movieService.FindByImdbId(imdbId);
        if (tmdbOwned && existing == null && imdbId != null &&
            _movieService.FindByImdbId(imdbId) != null)
        {
            // Never attach a TMDb collection member to another Movie by
            // matching a secondary IMDb ID that conflicts with its TMDb ID.
            _logger.Warn(
                "Collection member {0} has a conflicting TMDb identity; skipping automatic add.",
                member.Title);
            return null;
        }

        existing ??= imdbId != null ? _movieService.FindByImdbId(imdbId) : null;
        if (existing != null)
        {
            return existing;
        }

        if ((imdbId != null && _exclusionService.IsExcluded(imdbId)) ||
            (tmdbOwned && (_exclusionService.All()?.Any(exclusion =>
                exclusion.TmdbId == member.TmdbId) ?? false)))
        {
            return null;
        }

        if (!_rootFolderService.Exists(collection.RootFolderId) ||
            !_qualityProfileService.Exists(
                collection.QualityProfileId))
        {
            _logger.Warn(
                "Movie collection {0} cannot add {1}: root folder/profile is no longer valid",
                collection.Title,
                member.Title);
            return null;
        }

        var rootFolder =
            _rootFolderService.Get(collection.RootFolderId);

        try
        {
            var added = _addMovieService.AddMovie(new Movie
            {
                ImdbId = imdbId,
                TmdbId = member.TmdbId,
                MetadataSource = tmdbOwned
                    ? MovieMetadataSource.Tmdb
                    : MovieMetadataSource.Imdb,
                Title = member.Title,
                Year = member.Year,
                Monitored = true,
                MinimumAvailability =
                    collection.MinimumAvailability,
                RootFolderId = collection.RootFolderId,
                RootFolderPath = rootFolder.Path,
                QualityProfileId =
                    collection.QualityProfileId,
                Tags = new HashSet<int>(collection.Tags)
            });

            if (collection.SearchOnAdd ||
                explicitAdd)
            {
                _commandQueue.Push(
                    new MovieSearchCommand(added.Id));
            }

            return added;
        }
        catch (ValidationException ex)
        {
            _logger.Warn(
                ex,
                "Movie collection member {0} could not be added",
                member.Title);
            return null;
        }
    }

    private static bool IsEligibleForAutomaticAdd(
        MovieCollectionMember member)
    {
        return member.Status is
            MovieStatusType.InCinemas or
            MovieStatusType.Released;
    }

    private static void ApplyRemoteMetadata(
        MovieCollection collection,
        MovieCollectionLookupResult result)
    {
        if (result.Title.IsNotNullOrWhiteSpace())
        {
            collection.Title = result.Title.Trim();
            collection.CleanTitle =
                collection.Title.CleanMovieTitle();
            collection.SortTitle =
                Parser.Parser.NormalizeTitle(
                    collection.Title);
        }

        if (result.Overview.IsNotNullOrWhiteSpace())
        {
            collection.Overview = result.Overview;
        }

        if (result.Images?.Count > 0)
        {
            collection.Images = result.Images;
        }

        if (!collection.TmdbId.HasValue &&
            result.TmdbId > 0)
        {
            collection.TmdbId = result.TmdbId;
        }
    }

    private void SyncMembers(
        MovieCollection collection,
        List<MovieCollectionMember> remote)
    {
        var existing =
            _memberRepository.AllForCollection(collection.Id);
        var seenIds = new HashSet<int>();

        foreach (var candidate in remote ??
                 new List<MovieCollectionMember>())
        {
            candidate.MovieCollectionId = collection.Id;
            candidate.ImdbId =
                Parser.Parser.NormalizeImdbId(candidate.ImdbId);

            var current = existing.FirstOrDefault(item =>
                candidate.ImdbId != null &&
                Parser.Parser.NormalizeImdbId(item.ImdbId) ==
                candidate.ImdbId);

            current ??= existing.FirstOrDefault(item =>
                candidate.TmdbId > 0 &&
                item.TmdbId == candidate.TmdbId);

            if (current == null)
            {
                current = _memberRepository.Insert(candidate);
            }
            else
            {
                candidate.Id = current.Id;
                current = _memberRepository.Update(candidate);
            }

            seenIds.Add(current.Id);
        }

        var stale = existing
            .Where(member => !seenIds.Contains(member.Id))
            .ToList();

        if (stale.Any())
        {
            _memberRepository.DeleteMany(stale);
        }
    }
}
