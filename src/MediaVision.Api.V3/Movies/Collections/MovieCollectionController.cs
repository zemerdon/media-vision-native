using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Movies.Tags;
using MediaVision.Core.Parser;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Collections;

[V3ApiController("movie/collection")]
public class MovieCollectionController :
    RestController<MovieCollectionResource>
{
    private readonly IMovieCollectionService _collectionService;
    private readonly IMovieCollectionRefreshService _refreshService;
    private readonly IMovieService _movieService;
    private readonly IMovieImportListExclusionService _exclusionService;
    private readonly IMovieRootFolderService _rootFolderService;
    private readonly IMovieQualityProfileService _qualityProfileService;
    private readonly IMovieTagService _tagService;
    private readonly IManageCommandQueue _commandQueue;

    public MovieCollectionController(
        IMovieCollectionService collectionService,
        IMovieCollectionRefreshService refreshService,
        IMovieService movieService,
        IMovieImportListExclusionService exclusionService,
        IMovieRootFolderService rootFolderService,
        IMovieQualityProfileService qualityProfileService,
        IMovieTagService tagService,
        IManageCommandQueue commandQueue)
    {
        _collectionService = collectionService;
        _refreshService = refreshService;
        _movieService = movieService;
        _exclusionService = exclusionService;
        _rootFolderService = rootFolderService;
        _qualityProfileService = qualityProfileService;
        _tagService = tagService;
        _commandQueue = commandQueue;

        SharedValidator.RuleFor(resource => resource)
            .Custom((resource, context) =>
            {
                if (resource.RootFolderId > 0 &&
                    !_rootFolderService.Exists(resource.RootFolderId))
                {
                    context.AddFailure(
                        nameof(MovieCollectionResource.RootFolderId),
                        "Movie root folder does not exist");
                }

                if (resource.QualityProfileId > 0 &&
                    !_qualityProfileService.Exists(
                        resource.QualityProfileId))
                {
                    context.AddFailure(
                        nameof(MovieCollectionResource.QualityProfileId),
                        "Movie quality profile does not exist");
                }

                var validTags = _tagService.All()
                    .Select(tag => tag.Id)
                    .ToHashSet();

                var invalidTag = (resource.Tags ?? new HashSet<int>())
                    .FirstOrDefault(tagId => !validTags.Contains(tagId));

                if (invalidTag != 0)
                {
                    context.AddFailure(
                        nameof(MovieCollectionResource.Tags),
                        $"Movie tag {invalidTag} does not exist");
                }
            });
    }

    protected override MovieCollectionResource GetResourceById(int id)
    {
        return MapToResource(_collectionService.Get(id));
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieCollectionResource> GetCollections(int? tmdbId = null)
    {
        if (tmdbId.HasValue)
        {
            var collection =
                _collectionService.FindByTmdbId(tmdbId.Value);

            return collection == null
                ? new List<MovieCollectionResource>()
                : new List<MovieCollectionResource>
                {
                    MapToResource(collection)
                };
        }

        return _collectionService.All()
            .Select(MapToResource)
            .ToList();
    }

    [RestPutById]
    [Consumes("application/json")]
    public ActionResult<MovieCollectionResource> UpdateCollection(
        [FromBody] MovieCollectionResource resource)
    {
        var collection = _collectionService.Get(resource.Id);
        resource.ApplyToModel(collection);
        _collectionService.Update(collection);

        _commandQueue.Push(
            new MovieCollectionRefreshCommand(
                new List<int> { collection.Id }));

        return Accepted(collection.Id);
    }

    [HttpPut]
    [Consumes("application/json")]
    public List<MovieCollectionResource> UpdateCollections(
        [FromBody] MovieCollectionUpdateResource resource)
    {
        ValidateBulkResource(resource);

        var ids = resource.CollectionIds.Distinct().ToHashSet();
        var collections = _collectionService.All()
            .Where(collection => ids.Contains(collection.Id))
            .ToList();

        foreach (var collection in collections)
        {
            if (resource.Monitored.HasValue)
            {
                collection.Monitored = resource.Monitored.Value;
            }

            if (resource.SearchOnAdd.HasValue)
            {
                collection.SearchOnAdd =
                    resource.SearchOnAdd.Value;
            }

            if (resource.QualityProfileId.HasValue)
            {
                collection.QualityProfileId =
                    resource.QualityProfileId.Value;
            }

            if (resource.RootFolderId.HasValue)
            {
                collection.RootFolderId =
                    resource.RootFolderId.Value;
            }

            if (resource.MinimumAvailability.HasValue)
            {
                collection.MinimumAvailability =
                    resource.MinimumAvailability.Value;
            }

            if (resource.Tags != null)
            {
                ApplyTags(
                    collection,
                    resource.Tags,
                    resource.ApplyTags);
            }
        }

        _collectionService.UpdateMany(collections);

        if (resource.MonitorMovies.HasValue)
        {
            foreach (var movie in _movieService.GetAllMovies()
                         .Where(movie =>
                             ids.Contains(movie.CollectionId)))
            {
                movie.Monitored = resource.MonitorMovies.Value;
                _movieService.UpdateMovie(movie);
            }
        }

        if (collections.Count > 0)
        {
            _commandQueue.Push(
                new MovieCollectionRefreshCommand(
                    collections.Select(collection => collection.Id)
                        .ToList()));
        }

        return collections.Select(MapToResource).ToList();
    }

    [HttpPost("refresh")]
    public void RefreshAll()
    {
        _commandQueue.Push(
            new MovieCollectionRefreshCommand());
    }

    [HttpPost("{id:int}/refresh")]
    public MovieCollectionResource Refresh(
        int id,
        bool syncMissing = true)
    {
        return MapToResource(
            _refreshService.Refresh(id, syncMissing));
    }

    [HttpPost("{id:int}/missing")]
    public List<MovieResource> AddMissing(int id)
    {
        return _refreshService.AddMissing(id)
            .Select(movie => movie.ToResource())
            .ToList();
    }

    [HttpPost("{id:int}/member/{memberId:int}/add")]
    public MovieResource AddMember(int id, int memberId)
    {
        return _refreshService.AddMember(id, memberId)
            ?.ToResource();
    }

    private MovieCollectionResource MapToResource(
        MovieCollection collection)
    {
        var resource = collection.ToResource();

        if (collection.RootFolderId > 0 &&
            _rootFolderService.Exists(collection.RootFolderId))
        {
            resource.RootFolderPath =
                _rootFolderService.Get(
                    collection.RootFolderId).Path;
        }

        var existingMovies = _movieService.GetAllMovies();
        var exclusions = _exclusionService.All();

        foreach (var member in _collectionService
                     .Members(collection.Id))
        {
            var imdbId =
                Parser.NormalizeImdbId(member.ImdbId);

            var existing = imdbId != null
                ? existingMovies.FirstOrDefault(movie =>
                    Parser.NormalizeImdbId(movie.ImdbId) ==
                    imdbId)
                : null;

            existing ??= member.TmdbId > 0
                ? existingMovies.FirstOrDefault(movie =>
                    movie.TmdbId == member.TmdbId)
                : null;

            var excluded = imdbId != null &&
                           exclusions.Any(exclusion =>
                               Parser.NormalizeImdbId(
                                   exclusion.ImdbId) == imdbId);

            var canAdd =
                existing == null &&
                !excluded &&
                imdbId != null;

            if (canAdd)
            {
                resource.MissingMovies++;
            }

            resource.Movies.Add(new MovieCollectionMemberResource
            {
                Id = member.Id,
                ImdbId = imdbId,
                TmdbId = member.TmdbId,
                Title = member.Title,
                Year = member.Year,
                Status = member.Status,
                InCinemas = member.InCinemas,
                PhysicalRelease = member.PhysicalRelease,
                DigitalRelease = member.DigitalRelease,
                Overview = member.Overview,
                Runtime = member.Runtime,
                Genres = member.Genres ?? new List<string>(),
                Images = member.Images ?? new List<MediaVision.Core.MediaCover.MediaCover>(),
                ExistingMovieId = existing?.Id,
                IsExisting = existing != null,
                IsExcluded = excluded,
                CanAdd = canAdd
            });
        }

        return resource;
    }

    private void ValidateBulkResource(
        MovieCollectionUpdateResource resource)
    {
        if (resource.RootFolderId.HasValue &&
            resource.RootFolderId.Value > 0 &&
            !_rootFolderService.Exists(resource.RootFolderId.Value))
        {
            throw new ValidationException(
                "Movie root folder does not exist");
        }

        if (resource.QualityProfileId.HasValue &&
            resource.QualityProfileId.Value > 0 &&
            !_qualityProfileService.Exists(
                resource.QualityProfileId.Value))
        {
            throw new ValidationException(
                "Movie quality profile does not exist");
        }

        if (resource.Tags == null)
        {
            return;
        }

        var validTags = _tagService.All()
            .Select(tag => tag.Id)
            .ToHashSet();

        var invalidTag = resource.Tags
            .FirstOrDefault(tagId => !validTags.Contains(tagId));

        if (invalidTag != 0)
        {
            throw new ValidationException(
                $"Movie tag {invalidTag} does not exist");
        }
    }

    private static void ApplyTags(
        MovieCollection collection,
        HashSet<int> tags,
        string applyTags)
    {
        collection.Tags ??= new HashSet<int>();

        switch (applyTags?.ToLowerInvariant())
        {
            case "add":
                collection.Tags.UnionWith(tags);
                break;

            case "remove":
                collection.Tags.ExceptWith(tags);
                break;

            case "replace":
            case null:
            case "":
                collection.Tags = new HashSet<int>(tags);
                break;

            default:
                throw new ArgumentException(
                    $"Unsupported Movie collection tag operation: {applyTags}");
        }
    }
}
