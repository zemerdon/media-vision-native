#pragma warning disable SA1117, SA1500, SA1501, SA1503, SA1515, SA1519
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Tv;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using SeriesModel = MediaVision.Core.Tv.Series;

namespace MediaVision.Api.V3.Series
{
    public sealed class SeriesVerifiedImdbCandidate
    {
        public int SeriesId { get; set; }
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string Token { get; set; }
    }

    public sealed class SeriesVerifiedImdbPreview
    {
        public int Eligible { get; set; }
        public int Unresolved { get; set; }
        public List<SeriesVerifiedImdbCandidate> Candidates { get; set; } = new();
    }

    public sealed class SeriesVerifiedImdbApplyRequest
    {
        public bool Confirm { get; set; }
        public List<SeriesVerifiedImdbCandidate> Candidates { get; set; } = new();
    }

    // An opt-in, manager-scoped operation. Only a trusted TVDb identity may
    // supply a secondary IMDb crosswalk. Searches by title alone NEVER link.
    [V3ApiController("series/imdb-auto-enrichment")]
    public sealed class SeriesVerifiedImdbEnrichmentController : Controller
    {
        private readonly ISeriesService _series;
        private readonly ISeriesRepository _repository;
        private readonly IProvideSeriesInfo _tvdb;
        private readonly ISeriesImdbMetadataLookup _imdb;
        private readonly ITvMazeSeriesImdbCrosswalkLookup _secondaryCrosswalk;

        public SeriesVerifiedImdbEnrichmentController(
            ISeriesService series,
            ISeriesRepository repository,
            IProvideSeriesInfo tvdb,
            ISeriesImdbMetadataLookup imdb,
            ITvMazeSeriesImdbCrosswalkLookup secondaryCrosswalk)
        {
            _series = series;
            _repository = repository;
            _tvdb = tvdb;
            _imdb = imdb;
            _secondaryCrosswalk = secondaryCrosswalk;
        }

        [HttpGet("preview")]
        public SeriesVerifiedImdbPreview Preview()
        {
            var owners = _series.GetAllSeries()
                .Where(item => item.Id > 0 && item.TvdbId > 0 &&
                    item.MetadataSource == SeriesMetadataSource.Tvdb &&
                    string.IsNullOrWhiteSpace(item.ImdbId))
                .OrderBy(item => item.Id).ToList();

            var preview = new SeriesVerifiedImdbPreview { Eligible = owners.Count };
            foreach (var owner in owners.Take(100))
            {
                var candidate = Verify(owner);
                if (candidate == null) preview.Unresolved++;
                else preview.Candidates.Add(candidate);
            }

            preview.Unresolved += Math.Max(0, owners.Count - 100);
            return preview;
        }

        [HttpPost("apply")]
        public object Apply([FromBody] SeriesVerifiedImdbApplyRequest request)
        {
            if (request == null || !request.Confirm ||
                request.Candidates == null || request.Candidates.Count is < 1 or > 100 ||
                request.Candidates.Select(candidate => candidate.SeriesId).Distinct().Count() !=
                    request.Candidates.Count)
            {
                throw new BadRequestException("Review unique, verified Series IDs and explicitly confirm.");
            }

            var linked = 0;
            var rejected = 0;
            foreach (var expected in request.Candidates)
            {
                var owner = _series.GetSeries(expected.SeriesId);
                var verified = Verify(owner);
                if (verified == null || expected.TvdbId != verified.TvdbId ||
                    !string.Equals(expected.ImdbId, verified.ImdbId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(expected.Token, verified.Token, StringComparison.Ordinal) ||
                    !_repository.TryLinkImdbIdentity(owner, verified.ImdbId))
                {
                    rejected++;
                }
                else
                {
                    linked++;
                }
            }

            return new { linked, rejected };
        }

        private SeriesVerifiedImdbCandidate Verify(SeriesModel owner)
        {
            if (owner == null || owner.Id <= 0 || owner.TvdbId <= 0 ||
                owner.Year <= 0 || owner.MetadataSource != SeriesMetadataSource.Tvdb ||
                !string.IsNullOrWhiteSpace(owner.ImdbId))
            {
                return null;
            }

            SeriesModel remote;
            try
            {
                remote = _tvdb.GetSeriesInfo(owner.TvdbId)?.Item1;
            }
            catch (Exception)
            {
                return null;
            }

            if (remote == null || remote.TvdbId != owner.TvdbId ||
                remote.Year != owner.Year ||
                SeriesTitleFolderIdentity.YearContradicts(owner, owner.Year))
            {
                return null;
            }

            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(remote.ImdbId);
            if (!string.IsNullOrWhiteSpace(remote.ImdbId) && imdbId == null)
            {
                return null; // malformed primary crosswalk: never override it.
            }

            if (imdbId == null)
            {
                // Optional independent primary-ID crosswalk, not title search.
                imdbId = _secondaryCrosswalk.GetImdbIdByExactTvdbId(owner.TvdbId);
            }

            if (imdbId == null)
            {
                return null;
            }

            ImdbTitleEntry imdb;
            try { imdb = _imdb.GetSeries(imdbId); }
            catch (Exception) { return null; }

            var title = !string.IsNullOrWhiteSpace(imdb?.PrimaryTitle) ?
                imdb.PrimaryTitle : imdb?.OriginalTitle;
            if (imdb == null || imdb.Tconst <= 0 ||
                ImdbTsvReader.FormatTconst(imdb.Tconst) != imdbId ||
                imdb.TitleType is not ("tvSeries" or "tvMiniSeries") ||
                imdb.StartYear != owner.Year ||
                !SeriesTitleFolderIdentity.TitleAgrees(owner, title) ||
                (_series.FindByImdbId(imdbId) is SeriesModel other && other.Id != owner.Id))
            {
                return null;
            }

            var snapshot = JsonConvert.SerializeObject(new
            {
                owner.Id, owner.TvdbId, owner.Title, owner.Year, owner.Path,
                owner.Monitored, owner.QualityProfileId, owner.MetadataSource,
                RemoteImdbId = remote.ImdbId, RemoteTvdbId = remote.TvdbId, RemoteYear = remote.Year,
                ImdbId = imdbId, ImdbTitle = title, imdb.StartYear, imdb.TitleType
            });

            return new SeriesVerifiedImdbCandidate
            {
                SeriesId = owner.Id, TvdbId = owner.TvdbId,
                ImdbId = imdbId, Title = title, Year = owner.Year,
                Token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)))
            };
        }
    }
}
