using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Lifecycle;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Profiles;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieQualityProfileService
    {
        MovieQualityProfile Add(MovieQualityProfile profile);
        void Update(MovieQualityProfile profile);
        void Delete(int id);
        List<MovieQualityProfile> All();
        MovieQualityProfile Get(int id);
        bool Exists(int id);
        MovieQualityProfile GetDefault();
        MovieQualityProfile GetForMovie(Movie movie);
        MovieQualityProfile GetDefaultProfile(string name, Quality cutoff = null, params Quality[] allowed);
        void UpdateAllSizeLimits(params QualityProfileSizeLimit[] sizeLimits);
    }

    public class MovieQualityProfileService :
        IMovieQualityProfileService,
        IHandle<ApplicationStartedEvent>,
        IHandle<MovieCustomFormatAddedEvent>,
        IHandle<MovieCustomFormatDeletedEvent>
    {
        private readonly IMovieQualityProfileRepository _repository;
        private readonly IMovieCustomFormatService _formatService;
        private readonly IMovieService _movieService;
        private readonly IMovieCollectionRepository _collectionRepository;
        private readonly Logger _logger;

        public MovieQualityProfileService(
            IMovieQualityProfileRepository repository,
            IMovieCustomFormatService formatService,
            IMovieService movieService,
            IMovieCollectionRepository collectionRepository,
            Logger logger)
        {
            _repository = repository;
            _formatService = formatService;
            _movieService = movieService;
            _collectionRepository = collectionRepository;
            _logger = logger;
        }

        public MovieQualityProfile Add(MovieQualityProfile profile)
        {
            return _repository.Insert(profile);
        }

        public void Update(MovieQualityProfile profile)
        {
            _repository.Update(profile);
        }

        public void Delete(int id)
        {
            if (_movieService.GetAllMovies().Any(movie => movie.QualityProfileId == id) ||
                _collectionRepository.All().Any(collection => collection.QualityProfileId == id))
            {
                throw new QualityProfileInUseException(Get(id).Name);
            }

            _repository.Delete(id);
        }

        public List<MovieQualityProfile> All()
        {
            return _repository.All().ToList();
        }

        public MovieQualityProfile Get(int id)
        {
            return _repository.Get(id);
        }

        public bool Exists(int id)
        {
            return _repository.Exists(id);
        }

        public MovieQualityProfile GetDefault()
        {
            var profiles = All();

            if (profiles.Empty())
            {
                SeedDefaults();
                profiles = All();
            }

            return profiles.FirstOrDefault(profile => profile.Name == "Any") ?? profiles.First();
        }

        public MovieQualityProfile GetForMovie(Movie movie)
        {
            if (movie.QualityProfileId > 0 && Exists(movie.QualityProfileId))
            {
                return Get(movie.QualityProfileId);
            }

            return GetDefault();
        }

        public void Handle(ApplicationStartedEvent message)
        {
            if (All().Empty())
            {
                SeedDefaults();
            }

            var defaultProfile = All()
                .FirstOrDefault(profile => profile.Name == "Any") ??
                All().FirstOrDefault();

            if (defaultProfile == null)
            {
                return;
            }

            foreach (var movie in _movieService.GetAllMovies()
                                               .Where(movie => movie.QualityProfileId <= 0))
            {
                movie.QualityProfileId = defaultProfile.Id;
                _movieService.UpdateMovie(movie);
            }
        }

        public void Handle(MovieCustomFormatAddedEvent message)
        {
            foreach (var profile in All())
            {
                profile.FormatItems.Insert(0, new ProfileFormatItem
                {
                    Score = 0,
                    Format = message.CustomFormat
                });

                Update(profile);
            }
        }

        public void Handle(MovieCustomFormatDeletedEvent message)
        {
            foreach (var profile in All())
            {
                profile.FormatItems = profile.FormatItems
                    .Where(item => item.Format.Id != message.CustomFormat.Id)
                    .ToList();

                if (profile.FormatItems.Empty())
                {
                    profile.MinFormatScore = 0;
                    profile.CutoffFormatScore = 0;
                    profile.MinUpgradeFormatScore = 1;
                }

                Update(profile);
            }
        }

        public MovieQualityProfile GetDefaultProfile(
            string name,
            Quality cutoff = null,
            params Quality[] allowed)
        {
            var groupedQualities = MovieQualityCatalog.DefaultQualityDefinitions
                .GroupBy(definition => definition.Weight);
            var items = new List<QualityProfileQualityItem>();
            var groupId = 1000;
            var profileCutoff = cutoff == null ? Quality.Unknown.Id : cutoff.Id;

            foreach (var group in groupedQualities)
            {
                if (group.Count() == 1)
                {
                    var definition = group.First();
                    items.Add(new QualityProfileQualityItem
                    {
                        Quality = definition.Quality,
                        Allowed = allowed.Contains(definition.Quality),
                        MinSize = definition.MinSize,
                        MaxSize = definition.MaxSize,
                        PreferredSize = definition.PreferredSize
                    });
                    continue;
                }

                var groupAllowed = group.Any(definition => allowed.Contains(definition.Quality));

                items.Add(new QualityProfileQualityItem
                {
                    Id = groupId,
                    Name = group.First().GroupName,
                    Items = group.Select(definition => new QualityProfileQualityItem
                    {
                        Quality = definition.Quality,
                        Allowed = groupAllowed,
                        MinSize = definition.MinSize,
                        MaxSize = definition.MaxSize,
                        PreferredSize = definition.PreferredSize
                    }).ToList(),
                    Allowed = groupAllowed
                });

                if (group.Any(definition => definition.Quality.Id == profileCutoff))
                {
                    profileCutoff = groupId;
                }

                groupId++;
            }

            return new MovieQualityProfile
            {
                Name = name,
                Cutoff = profileCutoff,
                Items = items,
                UpgradeAllowed = false,
                MinFormatScore = 0,
                CutoffFormatScore = 0,
                MinUpgradeFormatScore = 1,
                FormatItems = _formatService.All()
                    .Select(format => new ProfileFormatItem
                    {
                        Score = 0,
                        Format = format
                    })
                    .ToList()
            };
        }

        public void UpdateAllSizeLimits(params QualityProfileSizeLimit[] sizeLimits)
        {
            var profiles = All();

            foreach (var profile in profiles)
            {
                foreach (var sizeLimit in sizeLimits)
                {
                    var qualityIndex = profile.GetIndex(sizeLimit.Quality, true);
                    var qualityOrGroup = profile.Items[qualityIndex.Index];
                    var item = qualityOrGroup.Quality == null
                        ? qualityOrGroup.Items[qualityIndex.GroupIndex]
                        : qualityOrGroup;

                    item.MinSize = sizeLimit.MinSize;
                    item.MaxSize = sizeLimit.MaxSize;
                    item.PreferredSize = sizeLimit.PreferredSize;
                }
            }

            _repository.UpdateMany(profiles);
        }

        private void SeedDefaults()
        {
            if (All().Any())
            {
                return;
            }

            _logger.Info("Setting up independent default Movie quality profiles");

            AddDefaultProfile(
                "Any",
                Quality.SDTV,
                Quality.SDTV,
                Quality.WEBRip480p,
                Quality.WEBDL480p,
                Quality.DVD,
                Quality.Bluray480p,
                Quality.Bluray576p,
                Quality.HDTV720p,
                Quality.HDTV1080p,
                Quality.WEBRip720p,
                Quality.WEBDL720p,
                Quality.WEBRip1080p,
                Quality.WEBDL1080p,
                Quality.Bluray720p,
                Quality.Bluray1080p,
                Quality.HDTV2160p,
                Quality.WEBRip2160p,
                Quality.WEBDL2160p,
                Quality.Bluray2160p,
                Quality.Bluray1080pRemux,
                Quality.Bluray2160pRemux);

            AddDefaultProfile(
                "HD-1080p",
                Quality.HDTV1080p,
                Quality.HDTV1080p,
                Quality.WEBRip1080p,
                Quality.WEBDL1080p,
                Quality.Bluray1080p,
                Quality.Bluray1080pRemux);

            AddDefaultProfile(
                "Ultra-HD",
                Quality.HDTV2160p,
                Quality.HDTV2160p,
                Quality.WEBRip2160p,
                Quality.WEBDL2160p,
                Quality.Bluray2160p,
                Quality.Bluray2160pRemux);
        }

        private MovieQualityProfile AddDefaultProfile(
            string name,
            Quality cutoff,
            params Quality[] allowed)
        {
            return Add(GetDefaultProfile(name, cutoff, allowed));
        }
    }
}
