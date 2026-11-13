using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using MediaVision.Common.Reflection;
using MediaVision.Core.Authentication;
using MediaVision.Core.AutoTagging.Specifications;
using MediaVision.Core.Blocklisting;
using MediaVision.Core.Configuration;
using MediaVision.Core.CustomFilters;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.DataAugmentation.Scene;
using MediaVision.Core.Datastore.Converters;
using MediaVision.Core.Download;
using MediaVision.Core.Download.History;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Extras.Metadata;
using MediaVision.Core.Extras.Metadata.Files;
using MediaVision.Core.Extras.Others;
using MediaVision.Core.Extras.Subtitles;
using MediaVision.Core.History;
using MediaVision.Core.ImportLists;
using MediaVision.Core.ImportLists.Exclusions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Instrumentation;
using MediaVision.Core.Jobs;
using MediaVision.Core.Languages;
#if !MEDIA_VISION_WITHOUT_PARKED_OPTIMIZER
using MediaVision.Core.LibraryOptimization;
#endif
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.AutoTagging;
using MediaVision.Core.Movies.AutoTagging.Specifications;
using MediaVision.Core.Movies.Blocklisting;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.Credits;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Download.Pending;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.ExtraFiles;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.Metadata;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Core.Movies.Notifications;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Core.Movies.Profiles.Releases;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Movies.Tags;
using MediaVision.Core.Notifications;
using MediaVision.Core.Organizer;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Profiles;
using MediaVision.Core.Profiles.Delay;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Profiles.Releases;
using MediaVision.Core.Qualities;
using MediaVision.Core.RemotePathMappings;
using MediaVision.Core.RootFolders;
using MediaVision.Core.Tags;
using MediaVision.Core.ThingiProvider;
using MediaVision.Core.Tv;
using MediaVision.Core.Update.History;
using static Dapper.SqlMapper;

namespace MediaVision.Core.Datastore
{
    public static class TableMapping
    {
        static TableMapping()
        {
            Mapper = new TableMapper();
        }

        public static TableMapper Mapper { get; private set; }

        public static void Map()
        {
            RegisterMappers();

            Mapper.Entity<Config>("Config").RegisterModel();

            Mapper.Entity<RootFolder>("RootFolders").RegisterModel()
                  .Ignore(r => r.Accessible)
                  .Ignore(r => r.IsEmpty)
                  .Ignore(r => r.FreeSpace)
                  .Ignore(r => r.TotalSpace);

            Mapper.Entity<MovieRootFolder>("MovieRootFolders").RegisterModel()
                  .Ignore(r => r.Accessible)
                  .Ignore(r => r.IsEmpty)
                  .Ignore(r => r.FreeSpace)
                  .Ignore(r => r.TotalSpace);

            Mapper.Entity<ScheduledTask>("ScheduledTasks").RegisterModel()
                  .Ignore(i => i.Priority);

            Mapper.Entity<IndexerDefinition>("Indexers").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(i => i.Enable)
                  .Ignore(i => i.Protocol)
                  .Ignore(i => i.SupportsRss)
                  .Ignore(i => i.SupportsSearch);

            Mapper.Entity<MovieIndexerDefinition>("MovieIndexers").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(i => i.Enable)
                  .Ignore(i => i.Protocol)
                  .Ignore(i => i.SupportsRss)
                  .Ignore(i => i.SupportsSearch);

            Mapper.Entity<ImportListDefinition>("ImportLists").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(i => i.ListType)
                  .Ignore(i => i.MinRefreshInterval)
                  .Ignore(i => i.Enable);

            Mapper.Entity<ImportListItemInfo>("ImportListItems").RegisterModel()
                   .Ignore(i => i.ImportList)
                   .Ignore(i => i.Seasons);

            Mapper.Entity<MovieImportListDefinition>("MovieImportLists").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(i => i.ListType)
                  .Ignore(i => i.MinRefreshInterval)
                  .Ignore(i => i.Enable);

            Mapper.Entity<MovieImportListItem>("MovieImportListItems").RegisterModel();
            Mapper.Entity<MovieImportListConfig>("MovieImportListConfig").RegisterModel();
            Mapper.Entity<MovieImportListExclusion>("MovieImportListExclusions").RegisterModel();

            Mapper.Entity<NotificationDefinition>("Notifications").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(i => i.SupportsOnGrab)
                  .Ignore(i => i.SupportsOnDownload)
                  .Ignore(i => i.SupportsOnImportComplete)
                  .Ignore(i => i.SupportsOnUpgrade)
                  .Ignore(i => i.SupportsOnRename)
                  .Ignore(i => i.SupportsOnSeriesAdd)
                  .Ignore(i => i.SupportsOnSeriesDelete)
                  .Ignore(i => i.SupportsOnEpisodeFileDelete)
                  .Ignore(i => i.SupportsOnEpisodeFileDeleteForUpgrade)
                  .Ignore(i => i.SupportsOnHealthIssue)
                  .Ignore(i => i.SupportsOnHealthRestored)
                  .Ignore(i => i.SupportsOnApplicationUpdate)
                  .Ignore(i => i.SupportsOnManualInteractionRequired);
            Mapper.Entity<MovieNotificationDefinition>("MovieNotifications").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(i => i.SupportsOnGrab)
                  .Ignore(i => i.SupportsOnDownload)
                  .Ignore(i => i.SupportsOnUpgrade)
                  .Ignore(i => i.SupportsOnRename)
                  .Ignore(i => i.SupportsOnMovieAdded)
                  .Ignore(i => i.SupportsOnMovieDelete)
                  .Ignore(i => i.SupportsOnMovieFileDelete)
                  .Ignore(i => i.SupportsOnMovieFileDeleteForUpgrade)
                  .Ignore(i => i.SupportsOnHealthIssue)
                  .Ignore(i => i.SupportsOnHealthRestored)
                  .Ignore(i => i.SupportsOnApplicationUpdate)
                  .Ignore(i => i.Enable);

            Mapper.Entity<MetadataDefinition>("Metadata").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(d => d.Tags);

            Mapper.Entity<MovieMetadataDefinition>("MovieMetadata").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(d => d.Tags);

            Mapper.Entity<MovieMetadataFile>("MovieMetadataFiles").RegisterModel();

            Mapper.Entity<DownloadClientDefinition>("DownloadClients").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(d => d.Protocol);

            Mapper.Entity<MovieDownloadClientDefinition>("MovieDownloadClients").RegisterModel()
                  .Ignore(x => x.ImplementationName)
                  .Ignore(d => d.Protocol);

            Mapper.Entity<SceneMapping>("SceneMappings").RegisterModel();

            Mapper.Entity<EpisodeHistory>("History").RegisterModel();

            Mapper.Entity<Series>("Series").RegisterModel()
                  .Ignore(s => s.RootFolderPath)
                  .HasOne(s => s.QualityProfile, s => s.QualityProfileId);

            Mapper.Entity<Movie>("Movies").RegisterModel()
                  .Ignore(m => m.RootFolderPath);

            Mapper.Entity<MovieBlocklist>("MovieBlocklist").RegisterModel();

            Mapper.Entity<MovieFile>("MovieFiles").RegisterModel()
                  .Ignore(f => f.Path);

            Mapper.Entity<MovieExtraFile>("MovieExtraFiles").RegisterModel();

            Mapper.Entity<EpisodeFile>("EpisodeFiles").RegisterModel()
                  .HasOne(f => f.Series, f => f.SeriesId)
                  .LazyLoad(x => x.Episodes,
                            (db, parent) => db.Query<Episode>(new SqlBuilder(db.DatabaseType).Where<Episode>(c => c.EpisodeFileId == parent.Id)).ToList(),
                            t => t.Id > 0)
                  .Ignore(f => f.Path);

            Mapper.Entity<Episode>("Episodes").RegisterModel()
                  .Ignore(e => e.SeriesTitle)
                  .Ignore(e => e.Series)
                  .Ignore(e => e.HasFile)
                  .Ignore(e => e.AbsoluteEpisodeNumberAdded)
                  .HasOne(s => s.EpisodeFile, s => s.EpisodeFileId);

            Mapper.Entity<QualityDefinition>("QualityDefinitions").RegisterModel()
                  .Ignore(d => d.GroupName)
                  .Ignore(d => d.Weight);

            Mapper.Entity<CustomFormat>("CustomFormats").RegisterModel();
            Mapper.Entity<MovieCustomFormat>("MovieCustomFormats").RegisterModel();
            Mapper.Entity<MovieQualityProfile>("MovieQualityProfiles").RegisterModel();
#if !MEDIA_VISION_WITHOUT_PARKED_OPTIMIZER
            Mapper.Entity<SeriesLibraryOptimizerProfile>("SeriesLibraryOptimizerProfiles").RegisterModel();
            Mapper.Entity<MovieLibraryOptimizerProfile>("MovieLibraryOptimizerProfiles").RegisterModel();
            Mapper.Entity<SeriesLibraryOptimizerJob>("SeriesLibraryOptimizerJobs").RegisterModel();
            Mapper.Entity<MovieLibraryOptimizerJob>("MovieLibraryOptimizerJobs").RegisterModel();
            Mapper.Entity<SeriesLibraryOptimizerException>("SeriesLibraryOptimizerExceptions").RegisterModel();
            Mapper.Entity<MovieLibraryOptimizerException>("MovieLibraryOptimizerExceptions").RegisterModel();
#endif
            Mapper.Entity<MovieQualityDefinition>("MovieQualityDefinitions").RegisterModel()
                  .Ignore(d => d.GroupName)
                  .Ignore(d => d.Weight);
            Mapper.Entity<MovieQualityConfig>("MovieQualityConfig").RegisterModel();
            Mapper.Entity<MovieDelayProfile>("MovieDelayProfiles").RegisterModel();
            Mapper.Entity<MovieReleaseProfile>("MovieReleaseProfiles").RegisterModel();
            Mapper.Entity<MovieCollection>("MovieCollections").RegisterModel();
            Mapper.Entity<MovieCollectionMember>("MovieCollectionMembers").RegisterModel();
            Mapper.Entity<MovieCredit>("MovieCredits").RegisterModel();
            Mapper.Entity<MovieIndexerConfig>("MovieIndexerConfig").RegisterModel();
            Mapper.Entity<MovieMediaManagementConfig>("MovieMediaManagementConfig").RegisterModel();
            Mapper.Entity<MovieMetadataConfig>("MovieMetadataConfig").RegisterModel();
            Mapper.Entity<MovieDownloadConfig>("MovieDownloadConfig").RegisterModel();
            Mapper.Entity<MoviePendingRelease>("MoviePendingReleases").RegisterModel();
            Mapper.Entity<MovieRemotePathMapping>("MovieRemotePathMappings").RegisterModel();

            Mapper.Entity<QualityProfile>("QualityProfiles").RegisterModel();
            Mapper.Entity<QualityProfileQualityRank>("QualityProfileQualityRanks").RegisterModel();
            Mapper.Entity<Log>("Logs").RegisterModel();
            Mapper.Entity<NamingConfig>("NamingConfig").RegisterModel();
            Mapper.Entity<MovieNamingConfig>("MovieNamingConfig").RegisterModel();
            Mapper.Entity<Blocklist>("Blocklist").RegisterModel();
            Mapper.Entity<MetadataFile>("MetadataFiles").RegisterModel();
            Mapper.Entity<SubtitleFile>("SubtitleFiles").RegisterModel();
            Mapper.Entity<OtherExtraFile>("ExtraFiles").RegisterModel();

            Mapper.Entity<PendingRelease>("PendingReleases").RegisterModel()
                  .Ignore(e => e.RemoteEpisode);

            Mapper.Entity<RemotePathMapping>("RemotePathMappings").RegisterModel();
            Mapper.Entity<Tag>("Tags").RegisterModel();
            Mapper.Entity<MovieTag>("MovieTags").RegisterModel();
            Mapper.Entity<ReleaseProfile>("ReleaseProfiles").RegisterModel();

            Mapper.Entity<DelayProfile>("DelayProfiles").RegisterModel();
            Mapper.Entity<User>("Users").RegisterModel();
            Mapper.Entity<CommandModel>("Commands").RegisterModel()
                .Ignore(c => c.Message);

            Mapper.Entity<IndexerStatus>("IndexerStatus").RegisterModel();
            Mapper.Entity<MovieIndexerStatus>("MovieIndexerStatus").RegisterModel();
            Mapper.Entity<DownloadClientStatus>("DownloadClientStatus").RegisterModel();
            Mapper.Entity<MovieDownloadClientStatus>("MovieDownloadClientStatus").RegisterModel();
            Mapper.Entity<ImportListStatus>("ImportListStatus").RegisterModel();
            Mapper.Entity<MovieImportListStatus>("MovieImportListStatus").RegisterModel();
            Mapper.Entity<NotificationStatus>("NotificationStatus").RegisterModel();
            Mapper.Entity<MovieNotificationStatus>("MovieNotificationStatus").RegisterModel();

            Mapper.Entity<CustomFilter>("CustomFilters").RegisterModel();

            Mapper.Entity<DownloadHistory>("DownloadHistory").RegisterModel();

            Mapper.Entity<UpdateHistory>("UpdateHistory").RegisterModel();
            Mapper.Entity<ImportListExclusion>("ImportListExclusions").RegisterModel();

            Mapper.Entity<AutoTagging.AutoTag>("AutoTagging").RegisterModel();
            Mapper.Entity<MovieAutoTag>("MovieAutoTagging").RegisterModel();
        }

        private static void RegisterMappers()
        {
            RegisterEmbeddedConverter();
            RegisterProviderSettingConverter();

            SqlMapper.RemoveTypeMap(typeof(DateTime));
            SqlMapper.AddTypeHandler(new DapperUtcConverter());
            SqlMapper.AddTypeHandler(new DapperQualityIntConverter());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<QualityProfileQualityItem>>(new QualityIntConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<ProfileFormatItem>>(new CustomFormatIntConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<ICustomFormatSpecification>>(new CustomFormatSpecificationListConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<IAutoTaggingSpecification>>(new AutoTaggingSpecificationConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<IMovieAutoTaggingSpecification>>(new MovieAutoTagSpecificationConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<QualityModel>(new QualityIntConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<Dictionary<string, string>>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<IDictionary<string, string>>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<int>>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<KeyValuePair<string, int>>>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<KeyValuePair<string, int>>());
            SqlMapper.AddTypeHandler(new DapperLanguageIntConverter());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<List<Language>>(new LanguageIntConverter()));
            SqlMapper.AddTypeHandler(new StringListConverter<List<string>>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<ParsedEpisodeInfo>(new QualityIntConverter(), new LanguageIntConverter()));
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<ReleaseInfo>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<PendingReleaseAdditionalInfo>());
            SqlMapper.AddTypeHandler(new EmbeddedDocumentConverter<HashSet<int>>());
            SqlMapper.AddTypeHandler(new OsPathConverter());
            SqlMapper.RemoveTypeMap(typeof(Guid));
            SqlMapper.RemoveTypeMap(typeof(Guid?));
            SqlMapper.AddTypeHandler(new GuidConverter());
            SqlMapper.RemoveTypeMap(typeof(TimeSpan));
            SqlMapper.RemoveTypeMap(typeof(TimeSpan?));
            SqlMapper.AddTypeHandler(new TimeSpanConverter());
            SqlMapper.AddTypeHandler(new CommandConverter());
            SqlMapper.AddTypeHandler(new SystemVersionConverter());
        }

        private static void RegisterProviderSettingConverter()
        {
            var settingTypes = typeof(IProviderConfig).Assembly.ImplementationsOf<IProviderConfig>()
                .Where(x => !x.ContainsGenericParameters);

            var providerSettingConverter = new ProviderSettingConverter();
            foreach (var embeddedType in settingTypes)
            {
                SqlMapper.AddTypeHandler(embeddedType, providerSettingConverter);
            }
        }

        private static void RegisterEmbeddedConverter()
        {
            var embeddedTypes = typeof(IEmbeddedDocument).Assembly.ImplementationsOf<IEmbeddedDocument>();

            var embeddedConverterDefinition = typeof(EmbeddedDocumentConverter<>).GetGenericTypeDefinition();
            var genericListDefinition = typeof(List<>).GetGenericTypeDefinition();

            foreach (var embeddedType in embeddedTypes)
            {
                var embeddedListType = genericListDefinition.MakeGenericType(embeddedType);

                RegisterEmbeddedConverter(embeddedType, embeddedConverterDefinition);
                RegisterEmbeddedConverter(embeddedListType, embeddedConverterDefinition);
            }
        }

        private static void RegisterEmbeddedConverter(Type embeddedType, Type embeddedConverterDefinition)
        {
            var embeddedConverterType = embeddedConverterDefinition.MakeGenericType(embeddedType);
            var converter = (ITypeHandler)Activator.CreateInstance(embeddedConverterType);

            SqlMapper.AddTypeHandler(embeddedType, converter);
        }
    }
}
