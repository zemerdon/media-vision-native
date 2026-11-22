using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentValidation;
using FluentValidation.Results;
using MediaVision.Common.EnsureThat;
using MediaVision.Common.Extensions;
using MediaVision.Core.Exceptions;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Organizer;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Tv
{
    public interface IAddSeriesService
    {
        Series AddSeries(Series newSeries);
        List<Series> AddSeries(List<Series> newSeries, bool ignoreErrors = false);
    }

    public class AddSeriesService : IAddSeriesService
    {
        private readonly ISeriesService _seriesService;
        private readonly ISeriesMetadataProviderFactory _metadataProviderFactory;
        private readonly ISeriesMetadataPreferencesService _metadataPreferences;
        private readonly IBuildFileNames _fileNameBuilder;
        private readonly IAddSeriesValidator _addSeriesValidator;
        private readonly Logger _logger;

        public AddSeriesService(ISeriesService seriesService,
                                ISeriesMetadataProviderFactory metadataProviderFactory,
                                ISeriesMetadataPreferencesService metadataPreferences,
                                IBuildFileNames fileNameBuilder,
                                IAddSeriesValidator addSeriesValidator,
                                Logger logger)
        {
            _seriesService = seriesService;
            _metadataProviderFactory = metadataProviderFactory;
            _metadataPreferences = metadataPreferences;
            _fileNameBuilder = fileNameBuilder;
            _addSeriesValidator = addSeriesValidator;
            _logger = logger;
        }

        public Series AddSeries(Series newSeries)
        {
            Ensure.That(newSeries, () => newSeries).IsNotNull();

            newSeries = AddProviderData(newSeries);
            newSeries = SetPropertiesAndValidate(newSeries);

            _logger.Info("Adding Series {0} Path: [{1}]", newSeries, newSeries.Path);
            _seriesService.AddSeries(newSeries);

            return newSeries;
        }

        public List<Series> AddSeries(List<Series> newSeries, bool ignoreErrors = false)
        {
            var added = DateTime.UtcNow;
            var seriesToAdd = new List<Series>();
            var existingSeries = _seriesService.GetAllSeries();

            foreach (var s in newSeries)
            {
                if (s.Path.IsNullOrWhiteSpace())
                {
                    _logger.Info("Adding Series {0} Root Folder Path: [{1}]", s, s.RootFolderPath);
                }
                else
                {
                    _logger.Info("Adding Series {0} Path: [{1}]", s, s.Path);
                }

                try
                {
                    var series = AddProviderData(s);
                    series = SetPropertiesAndValidate(series);
                    series.Added = added;
                    if (existingSeries.Any(existing => HasSameExternalIdentity(existing, series)))
                    {
                        _logger.Debug("Series {0} was not added because an existing series has the same external identity", s);
                        continue;
                    }

                    if (seriesToAdd.Any(existing => HasSameExternalIdentity(existing, series)))
                    {
                        _logger.Trace("Series {0} was already added from another import source using the same external identity", s);
                        continue;
                    }

                    var duplicateSlug = seriesToAdd.FirstOrDefault(f => f.TitleSlug == series.TitleSlug);
                    if (duplicateSlug != null)
                    {
                        _logger.Debug("TVDB ID {0} was not added due to validation failure: Duplicate Slug {1} used by series {2}", s.TvdbId, s.TitleSlug, duplicateSlug.TvdbId);
                        continue;
                    }

                    seriesToAdd.Add(series);
                }
                catch (ValidationException ex)
                {
                    if (!ignoreErrors)
                    {
                        throw;
                    }

                    _logger.Debug("Series {0} with TVDB ID {1} was not added due to validation failures. {2}", s, s.TvdbId, ex.Message);
                }
            }

            return _seriesService.AddSeries(seriesToAdd);
        }

        private Series AddProviderData(Series newSeries)
        {
            NormalizeProviderIdentity(newSeries);

            var preferences = _metadataPreferences.Get() ?? new SeriesMetadataPreferences();
            if ((newSeries.MetadataSource == SeriesMetadataSource.Imdb && !preferences.ImdbEnabled) ||
                (newSeries.MetadataSource == SeriesMetadataSource.Tvdb && !preferences.TvdbEnabled))
            {
                throw new ValidationException(new List<ValidationFailure>
                {
                    new ValidationFailure("MetadataSource", "This Series metadata provider is disabled.")
                });
            }

            Tuple<Series, List<Episode>> tuple;

            try
            {
                tuple = _metadataProviderFactory.GetProvider(newSeries).GetSeriesInfo(newSeries);
            }
            catch (SeriesNotFoundException)
            {
                _logger.Error("Series {0} with TVDB ID {1} was not found by the TVDB metadata provider. Path: {2}", newSeries, newSeries.TvdbId, newSeries.Path);

                throw new ValidationException(new List<ValidationFailure>
                                              {
                                                  new ValidationFailure("TvdbId", $"A series with this ID was not found. Path: {newSeries.Path}", newSeries.TvdbId)
                                              });
            }

            var series = tuple.Item1;

            // Preserve explicit season monitoring choices from the add request; otherwise use provider seasons.
            newSeries.Seasons = newSeries.Seasons != null && newSeries.Seasons.Any() ? newSeries.Seasons : series.Seasons;

            series.ApplyChanges(newSeries);

            return series;
        }

        private static void NormalizeProviderIdentity(Series series)
        {
            if (series.MetadataSource != SeriesMetadataSource.Imdb)
            {
                return;
            }

            var normalized = MediaVision.Core.Parser.Parser.NormalizeImdbId(series.ImdbId?.Trim().ToLowerInvariant());
            if (normalized == null)
            {
                throw new ValidationException(new List<ValidationFailure>
                                              {
                                                  new ValidationFailure("ImdbId", "A valid IMDb ID is required", series.ImdbId)
                                              });
            }

            series.ImdbId = normalized;
        }

        private static bool HasSameExternalIdentity(Series left, Series right)
        {
            if (!string.IsNullOrWhiteSpace(left.ImdbId) &&
                !string.IsNullOrWhiteSpace(right.ImdbId) &&
                string.Equals(left.ImdbId, right.ImdbId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return (left.TvdbId > 0 && left.TvdbId == right.TvdbId) ||
                   (left.TmdbId > 0 && left.TmdbId == right.TmdbId) ||
                   (left.TvMazeId > 0 && left.TvMazeId == right.TvMazeId) ||
                   (left.TvRageId > 0 && left.TvRageId == right.TvRageId);
        }

        private Series SetPropertiesAndValidate(Series newSeries)
        {
            if (string.IsNullOrWhiteSpace(newSeries.Path))
            {
                var folderName = _fileNameBuilder.GetSeriesFolder(newSeries);
                newSeries.Path = Path.Combine(newSeries.RootFolderPath, folderName);
            }

            newSeries.CleanTitle = newSeries.Title.CleanSeriesTitle();
            newSeries.SortTitle = SeriesTitleNormalizer.Normalize(newSeries.Title, newSeries.TvdbId);
            newSeries.Added = DateTime.UtcNow;

            if (newSeries.AddOptions != null && newSeries.AddOptions.Monitor == MonitorTypes.None)
            {
                newSeries.Monitored = false;
            }

            var validationResult = _addSeriesValidator.Validate(newSeries);

            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            return newSeries;
        }
    }
}
