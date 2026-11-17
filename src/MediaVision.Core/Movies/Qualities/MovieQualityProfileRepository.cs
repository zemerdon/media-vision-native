using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Profiles;

namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieQualityProfileRepository : IBasicRepository<MovieQualityProfile>
    {
        bool Exists(int id);
    }

    public class MovieQualityProfileRepository : BasicRepository<MovieQualityProfile>, IMovieQualityProfileRepository
    {
        private readonly IMovieCustomFormatService _customFormatService;

        public MovieQualityProfileRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator,
            IMovieCustomFormatService customFormatService)
            : base(database, eventAggregator)
        {
            _customFormatService = customFormatService;
        }

        protected override List<MovieQualityProfile> Query(SqlBuilder builder)
        {
            var formats = _customFormatService.All().ToDictionary(format => format.Id);
            var profiles = base.Query(builder);

            foreach (var profile in profiles)
            {
                foreach (var item in profile.Items ?? new List<MediaVision.Core.Profiles.Qualities.QualityProfileQualityItem>())
                {
                    MovieQualityCatalog.Normalize(item);
                }
            }

            foreach (var profile in profiles)
            {
                var resolved = new List<ProfileFormatItem>();

                foreach (var formatItem in profile.FormatItems)
                {
                    if (formats.TryGetValue(formatItem.Format.Id, out var format))
                    {
                        formatItem.Format = format;
                        resolved.Add(formatItem);
                    }
                }

                profile.FormatItems = resolved;
            }

            return profiles;
        }

        public bool Exists(int id)
        {
            return Query(profile => profile.Id == id).Count == 1;
        }
    }
}
