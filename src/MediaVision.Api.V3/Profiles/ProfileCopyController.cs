using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Core.Movies.Profiles.Releases;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.Tags;
using MediaVision.Core.Profiles;
using MediaVision.Core.Profiles.Delay;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Profiles.Releases;
using MediaVision.Core.Tags;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Profiles
{
    // Deliberate, one-time copy across two otherwise independent managers.
    // Never share mutable records, source IDs, custom-format IDs or tag IDs.
    [V3ApiController("profile-copy")]
    public class ProfileCopyController : Controller
    {
        private readonly IQualityProfileService _seriesQuality;
        private readonly IMovieQualityProfileService _movieQuality;
        private readonly IReleaseProfileService _seriesRelease;
        private readonly IMovieReleaseProfileService _movieRelease;
        private readonly IDelayProfileService _seriesDelay;
        private readonly IMovieDelayProfileService _movieDelay;
        private readonly ICustomFormatService _seriesFormats;
        private readonly IMovieCustomFormatService _movieFormats;
        private readonly ITagService _seriesTags;
        private readonly IMovieTagService _movieTags;

        public ProfileCopyController(
            IQualityProfileService seriesQuality,
            IMovieQualityProfileService movieQuality,
            IReleaseProfileService seriesRelease,
            IMovieReleaseProfileService movieRelease,
            IDelayProfileService seriesDelay,
            IMovieDelayProfileService movieDelay,
            ICustomFormatService seriesFormats,
            IMovieCustomFormatService movieFormats,
            ITagService seriesTags,
            IMovieTagService movieTags)
        {
            _seriesQuality = seriesQuality;
            _movieQuality = movieQuality;
            _seriesRelease = seriesRelease;
            _movieRelease = movieRelease;
            _seriesDelay = seriesDelay;
            _movieDelay = movieDelay;
            _seriesFormats = seriesFormats;
            _movieFormats = movieFormats;
            _seriesTags = seriesTags;
            _movieTags = movieTags;
        }

        public sealed class CopyRequest
        {
            public string Source { get; set; }
            public string Kind { get; set; }
            public int Id { get; set; }
            public string NewName { get; set; }
            public bool Confirmed { get; set; }
        }

        public sealed class CopyPreview
        {
            public string Source { get; set; }
            public string Destination { get; set; }
            public string Kind { get; set; }
            public string SourceName { get; set; }
            public string NewName { get; set; }
            public bool CanCopy { get; set; }
            public List<string> Warnings { get; set; } = new List<string>();
            public List<string> BlockingReasons { get; set; } = new List<string>();
        }

        [HttpGet]
        public ActionResult<CopyPreview> Preview(string source, string kind, int id, string newName = null)
        {
            return Ok(BuildPreview(source, kind, id, newName));
        }

        [HttpPost]
        public ActionResult<object> Copy([FromBody] CopyRequest request)
        {
            if (request == null || !request.Confirmed)
            {
                return BadRequest("Preview and explicitly confirm the one-time profile copy.");
            }

            var preview = BuildPreview(request.Source, request.Kind, request.Id, request.NewName);
            if (!preview.CanCopy)
            {
                return Conflict(new { errors = preview.BlockingReasons });
            }

            var seriesSource = request.Source == "series";
            var name = preview.NewName;
            int resultId;

            switch (request.Kind)
            {
                case "release":
                    if (seriesSource)
                    {
                        var original = _seriesRelease.Get(request.Id);
                        resultId = _movieRelease.Add(new MovieReleaseProfile
                        {
                            Name = name,
                            Enabled = false,
                            Required = original.Required.ToList(),
                            Ignored = original.Ignored.ToList(),
                            IndexerId = 0,
                            Tags = new HashSet<int>()
                        }).Id;
                    }
                    else
                    {
                        var original = _movieRelease.Get(request.Id);
                        resultId = _seriesRelease.Add(new ReleaseProfile
                        {
                            Name = name,
                            Enabled = false,
                            Required = original.Required.ToList(),
                            Ignored = original.Ignored.ToList(),
                            IndexerIds = new List<int>(),
                            Tags = new HashSet<int>(),
                            ExcludedTags = new HashSet<int>()
                        }).Id;
                    }

                    break;

                case "delay":
                    // New delay rules MUST NOT become active globally just
                    // because a user copies their configuration. Use a new,
                    // target-owned quarantine tag not attached to any media.
                    var reviewTagLabel = "Copied delay - review " +
                        Guid.NewGuid().ToString("N")[..10];
                    var reviewTag = seriesSource
                        ? _movieTags.Add(new MovieTag { Label = reviewTagLabel }).Id
                        : _seriesTags.Add(new Tag { Label = reviewTagLabel }).Id;

                    try
                    {
                    if (seriesSource)
                    {
                        var sourceDelay = _seriesDelay.Get(request.Id);
                        resultId = _movieDelay.Add(new MovieDelayProfile
                        {
                            EnableUsenet = sourceDelay.EnableUsenet,
                            EnableTorrent = sourceDelay.EnableTorrent,
                            PreferredProtocol = sourceDelay.PreferredProtocol,
                            UsenetDelay = sourceDelay.UsenetDelay,
                            TorrentDelay = sourceDelay.TorrentDelay,
                            BypassIfHighestQuality = sourceDelay.BypassIfHighestQuality,
                            BypassIfAboveCustomFormatScore = sourceDelay.BypassIfAboveCustomFormatScore,
                            MinimumCustomFormatScore = sourceDelay.MinimumCustomFormatScore,
                            Tags = new HashSet<int> { reviewTag }
                        }).Id;
                    }
                    else
                    {
                        var sourceDelay = _movieDelay.Get(request.Id);
                        resultId = _seriesDelay.Add(new DelayProfile
                        {
                            EnableUsenet = sourceDelay.EnableUsenet,
                            EnableTorrent = sourceDelay.EnableTorrent,
                            PreferredProtocol = sourceDelay.PreferredProtocol,
                            UsenetDelay = sourceDelay.UsenetDelay,
                            TorrentDelay = sourceDelay.TorrentDelay,
                            BypassIfHighestQuality = sourceDelay.BypassIfHighestQuality,
                            BypassIfAboveCustomFormatScore = sourceDelay.BypassIfAboveCustomFormatScore,
                            MinimumCustomFormatScore = sourceDelay.MinimumCustomFormatScore,
                            Tags = new HashSet<int> { reviewTag }
                        }).Id;
                    }
                    }
                    catch (Exception)
                    {
                        // Compensate for service failure: the tag was newly
                        // created solely for this copy and has no media links.
                        if (seriesSource)
                        {
                            _movieTags.Delete(reviewTag);
                        }
                        else
                        {
                            _seriesTags.Delete(reviewTag);
                        }

                        throw;
                    }

                    break;

                case "quality":
                    var source = seriesSource
                        ? _seriesQuality.Get(request.Id)
                        : _movieQuality.Get(request.Id);

                    var translatedFormats = MapFormats(source, seriesSource);
                    var items = source.Items.Select(CloneItem).ToList();

                    if (seriesSource)
                    {
                        resultId = _movieQuality.Add(new MovieQualityProfile
                        {
                            Name = name,
                            LanguageId = -1,
                            UpgradeAllowed = source.UpgradeAllowed,
                            Cutoff = source.Cutoff,
                            Items = items,
                            FormatItems = translatedFormats,
                            MinFormatScore = source.MinFormatScore,
                            CutoffFormatScore = source.CutoffFormatScore,
                            MinUpgradeFormatScore = source.MinUpgradeFormatScore
                        }).Id;
                    }
                    else
                    {
                        resultId = _seriesQuality.Add(new QualityProfile
                        {
                            Name = name,
                            UpgradeAllowed = source.UpgradeAllowed,
                            Cutoff = source.Cutoff,
                            Items = items,
                            FormatItems = translatedFormats,
                            MinFormatScore = source.MinFormatScore,
                            CutoffFormatScore = source.CutoffFormatScore,
                            MinUpgradeFormatScore = source.MinUpgradeFormatScore
                        }).Id;
                    }

                    break;

                default:
                    return BadRequest("Unsupported copy type.");
            }

            return Ok(new
            {
                destination = preview.Destination,
                kind = request.Kind,
                id = resultId,
                warnings = preview.Warnings
            });
        }

        private CopyPreview BuildPreview(string source, string kind, int id, string requestedName)
        {
            var preview = new CopyPreview
            {
                Source = source,
                Destination = source == "series" ? "movie" : "series",
                Kind = kind
            };

            if (source != "series" && source != "movie")
            {
                preview.BlockingReasons.Add("Select Series or Movies as the source.");
                return preview;
            }

            if ((kind != "release" && kind != "delay" && kind != "quality") || id <= 0)
            {
                preview.BlockingReasons.Add("Select one existing supported profile.");
                return preview;
            }

            var seriesSource = source == "series";
            try
            {
                switch (kind)
                {
                    case "release":
                        var releaseName = seriesSource
                            ? _seriesRelease.Get(id)?.Name
                            : _movieRelease.Get(id)?.Name;
                        preview.SourceName = releaseName;
                        preview.NewName = string.IsNullOrWhiteSpace(requestedName)
                            ? releaseName + " (copy)"
                            : requestedName.Trim();
                        var names = seriesSource
                            ? _movieRelease.All().Select(profile => profile.Name)
                            : _seriesRelease.All().Select(profile => profile.Name);
                        if (names.Any(name => string.Equals(name, preview.NewName, StringComparison.OrdinalIgnoreCase)))
                        {
                            preview.BlockingReasons.Add("The destination already has a profile with that name. Choose a new name; no existing profile will be replaced.");
                        }

                        preview.Warnings.Add("The copied Release Profile starts DISABLED; enable it only after reviewing. Source indexer and tag IDs are cleared. Series-only air-date settings are omitted when copying into Movies.");
                        break;

                    case "delay":
                        preview.SourceName = "Delay profile #" + id;
                        preview.Warnings.Add("A fresh destination-only review tag is attached to the copied delay profile. It cannot affect existing media until you deliberately assign that tag to titles. Source tag IDs are never copied.");
                        if (seriesSource ? _seriesDelay.Get(id) == null : _movieDelay.Get(id) == null)
                        {
                            preview.BlockingReasons.Add("Source delay profile no longer exists.");
                        }

                        break;

                    case "quality":
                        var quality = seriesSource
                            ? _seriesQuality.Get(id)
                            : _movieQuality.Get(id);
                        preview.SourceName = quality?.Name;
                        preview.NewName = string.IsNullOrWhiteSpace(requestedName)
                            ? quality?.Name + " (copy)"
                            : requestedName.Trim();
                        var qualityNames = seriesSource
                            ? _movieQuality.All().Select(profile => profile.Name)
                            : _seriesQuality.All().Select(profile => profile.Name);
                        if (qualityNames.Any(name => string.Equals(name, preview.NewName, StringComparison.OrdinalIgnoreCase)))
                        {
                            preview.BlockingReasons.Add("Destination quality profile name exists. Choose a unique name; existing profiles are preserved.");
                        }

                        if (quality?.Items == null || quality.Items.Count == 0 ||
                            quality.Items.SelectMany(LeafQualities).Any(item => !global::MediaVision.Core.Qualities.Quality.AllLookup.ContainsKey(item.Id)))
                        {
                            preview.BlockingReasons.Add("Some source qualities are not supported by the destination.");
                        }
                        else
                        {
                            try
                            {
                                MapFormats(quality, seriesSource);
                            }
                            catch (InvalidOperationException exception)
                            {
                                preview.BlockingReasons.Add(exception.Message);
                            }
                        }

                        if (!seriesSource && quality is MovieQualityProfile movie && movie.LanguageId != -1)
                        {
                            preview.Warnings.Add("Movie-only language preference is unavailable in Series and will not be transferred.");
                        }

                        preview.Warnings.Add("Custom Formats are mapped by unique names AND matching definitions; missing, ambiguous or incompatible formats block the copy. The destination profile receives its own ID.");
                        break;
                }
            }
            catch (Exception)
            {
                preview.BlockingReasons.Add("Source profile is unavailable or cannot be safely reviewed.");
            }

            if (kind != "delay" &&
                (string.IsNullOrWhiteSpace(preview.NewName) || preview.NewName.Length > 200))
            {
                preview.BlockingReasons.Add("Enter a destination profile name (1–200 characters).");
            }

            preview.CanCopy = preview.BlockingReasons.Count == 0;
            return preview;
        }

        private List<ProfileFormatItem> MapFormats(QualityProfile source, bool seriesSource)
        {
            var originalFormats = (seriesSource
                ? _seriesFormats.All().Cast<CustomFormat>()
                : _movieFormats.All().Cast<CustomFormat>()).ToList();
            var destinationFormats = (seriesSource
                ? _movieFormats.All().Cast<CustomFormat>()
                : _seriesFormats.All().Cast<CustomFormat>()).ToList();

            var scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var score in source.FormatItems ?? new List<ProfileFormatItem>())
            {
                var format = originalFormats.SingleOrDefault(item => item.Id == score.Format.Id);
                if (format == null || string.IsNullOrWhiteSpace(format.Name) ||
                    !scores.TryAdd(format.Name, score.Score))
                {
                    throw new InvalidOperationException("Source Custom Format IDs or names are inconsistent.");
                }
            }

            foreach (var pair in scores)
            {
                if (destinationFormats.Count(item =>
                    string.Equals(item.Name, pair.Key, StringComparison.OrdinalIgnoreCase)) != 1)
                {
                    throw new InvalidOperationException(
                        "Custom Format '" + pair.Key + "' has no unique destination match. Copy that format first.");
                }

                var original = originalFormats.Single(item =>
                    string.Equals(item.Name, pair.Key, StringComparison.OrdinalIgnoreCase));
                var destination = destinationFormats.Single(item =>
                    string.Equals(item.Name, pair.Key, StringComparison.OrdinalIgnoreCase));
                var sourceDefinition = Newtonsoft.Json.JsonConvert.SerializeObject(
                    original.Specifications);
                var destinationDefinition = Newtonsoft.Json.JsonConvert.SerializeObject(
                    destination.Specifications);
                if (!string.Equals(sourceDefinition, destinationDefinition, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "Custom Format '" + pair.Key +
                        "' has different specifications in the destination. " +
                        "Resolve its definition before copying the profile.");
                }
            }

            return destinationFormats.Select(item => new ProfileFormatItem
            {
                Format = new CustomFormat { Id = item.Id, Name = item.Name },
                Score = scores.TryGetValue(item.Name, out var score) ? score : 0
            }).ToList();
        }

        private static IEnumerable<global::MediaVision.Core.Qualities.Quality> LeafQualities(QualityProfileQualityItem item)
        {
            if (item.Quality != null)
            {
                yield return item.Quality;
            }

            foreach (var child in item.Items ?? new List<QualityProfileQualityItem>())
            {
                foreach (var quality in LeafQualities(child))
                {
                    yield return quality;
                }
            }
        }

        private static QualityProfileQualityItem CloneItem(QualityProfileQualityItem item)
        {
            return new QualityProfileQualityItem
            {
                Id = item.Id,
                Name = item.Name,
                Quality = item.Quality == null ? null : (global::MediaVision.Core.Qualities.Quality)item.Quality.Id,
                Allowed = item.Allowed,
                MinSize = item.MinSize,
                MaxSize = item.MaxSize,
                PreferredSize = item.PreferredSize,
                Items = item.Items?.Select(CloneItem).ToList() ??
                    new List<QualityProfileQualityItem>()
            };
        }
    }
}
