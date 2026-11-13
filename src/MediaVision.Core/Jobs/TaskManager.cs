using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Core.Backup;
using MediaVision.Core.Configuration;
using MediaVision.Core.Configuration.Events;
using MediaVision.Core.DataAugmentation.Scene;
using MediaVision.Core.Download;
using MediaVision.Core.HealthCheck;
using MediaVision.Core.Housekeeping;
using MediaVision.Core.ImportLists;
using MediaVision.Core.Indexers;
using MediaVision.Core.Lifecycle;
using MediaVision.Core.MediaFiles.Commands;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.MetadataSource.Imdb.Commands;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Tv.Commands;

using NLog;

namespace MediaVision.Core.Jobs
{
    public interface ITaskManager
    {
        IList<ScheduledTask> GetPending();
        List<ScheduledTask> GetAll();
        DateTime GetNextExecution(Type type);
    }

    public class TaskManager : ITaskManager, IHandle<ApplicationStartedEvent>, IHandle<CommandExecutedEvent>, IHandleAsync<ConfigSavedEvent>, IHandleAsync<MovieIndexerConfigSavedEvent>
    {
        private readonly IScheduledTaskRepository _scheduledTaskRepository;
        private readonly IConfigService _configService;
        private readonly IMovieIndexerConfigService _movieIndexerConfigService;
        private readonly Logger _logger;
        private readonly ICached<ScheduledTask> _cache;

        public TaskManager(
            IScheduledTaskRepository scheduledTaskRepository,
            IConfigService configService,
            IMovieIndexerConfigService movieIndexerConfigService,
            ICacheManager cacheManager,
            Logger logger)
        {
            _scheduledTaskRepository = scheduledTaskRepository;
            _configService = configService;
            _movieIndexerConfigService = movieIndexerConfigService;
            _cache = cacheManager.GetCache<ScheduledTask>(GetType());
            _logger = logger;
        }

        public IList<ScheduledTask> GetPending()
        {
            return _cache.Values
                         .Where(c => c.Interval > 0 && c.LastExecution.AddMinutes(c.Interval) < DateTime.UtcNow)
                         .ToList();
        }

        public List<ScheduledTask> GetAll()
        {
            return _cache.Values.ToList();
        }

        public DateTime GetNextExecution(Type type)
        {
            var scheduledTask = _cache.Find(type.FullName);

            return scheduledTask.LastExecution.AddMinutes(scheduledTask.Interval);
        }

        public void Handle(ApplicationStartedEvent message)
        {
            var defaultTasks = new List<ScheduledTask>
                {
                    new ScheduledTask
                    {
                        Interval = 1,
                        TypeName = typeof(RefreshMonitoredDownloadsCommand).FullName,
                        Priority = CommandPriority.High
                    },

                    new ScheduledTask
                    {
                        Interval = 5,
                        TypeName = typeof(MessagingCleanupCommand).FullName
                    },

                    // User-triggered software release feed checks only.
                    // Startup reconciliation removes older persisted tasks.

                    new ScheduledTask
                    {
                        Interval = 3 * 60,
                        TypeName = typeof(UpdateSceneMappingCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 6 * 60,
                        TypeName = typeof(CheckHealthCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 12 * 60,
                        TypeName = typeof(RefreshSeriesCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 24 * 60,
                        TypeName = typeof(RefreshImdbDatasetCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 24 * 60,
                        TypeName = typeof(HousekeepingCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 24 * 60,
                        TypeName = typeof(CleanUpRecycleBinCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 24 * 60,
                        TypeName = typeof(CleanUpMovieRecycleBinCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 5,
                        TypeName = typeof(ImportListSyncCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 5,
                        TypeName = typeof(MovieImportListSyncCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = 24 * 60,
                        TypeName = typeof(MovieCollectionRefreshCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = GetBackupInterval(),
                        TypeName = typeof(BackupCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = GetRssSyncInterval(),
                        TypeName = typeof(RssSyncCommand).FullName
                    },

                    new ScheduledTask
                    {
                        Interval = GetMovieRssSyncInterval(),
                        TypeName = typeof(MovieRssSyncCommand).FullName
                    }
                };

            var currentTasks = _scheduledTaskRepository.All().ToList();

            _logger.Trace("Initializing jobs. Available: {0} Existing: {1}", defaultTasks.Count, currentTasks.Count);

            foreach (var job in currentTasks)
            {
                if (!defaultTasks.Any(c => c.TypeName == job.TypeName))
                {
                    _logger.Trace("Removing job from database '{0}'", job.TypeName);
                    _scheduledTaskRepository.Delete(job.Id);
                }
            }

            foreach (var defaultTask in defaultTasks)
            {
                var currentDefinition = currentTasks.SingleOrDefault(c => c.TypeName == defaultTask.TypeName) ?? defaultTask;

                currentDefinition.Interval = defaultTask.Interval;

                if (currentDefinition.Id == 0)
                {
                    currentDefinition.LastExecution = DateTime.UtcNow;
                }

                currentDefinition.Priority = defaultTask.Priority;

                _cache.Set(currentDefinition.TypeName, currentDefinition);
                _scheduledTaskRepository.Upsert(currentDefinition);
            }
        }

        private int GetBackupInterval()
        {
            var intervalMinutes = _configService.BackupInterval;

            if (intervalMinutes < 1)
            {
                intervalMinutes = 1;
            }

            if (intervalMinutes > 7)
            {
                intervalMinutes = 7;
            }

            return intervalMinutes * 60 * 24;
        }

        private int GetRssSyncInterval()
        {
            var interval = _configService.RssSyncInterval;

            if (interval > 0 && interval < 10)
            {
                return 10;
            }

            if (interval < 0)
            {
                return 0;
            }

            return interval;
        }

        private int GetMovieRssSyncInterval()
        {
            var interval = _movieIndexerConfigService.GetConfig().RssSyncInterval;

            if (interval > 0 && interval < 10)
            {
                return 10;
            }

            if (interval < 0)
            {
                return 0;
            }

            return interval;
        }

        public void Handle(CommandExecutedEvent message)
        {
            // The scheduler may have been reconfigured while an older
            // command was still executing. This event is also emitted for
            // commands that fail before Start() records a time.
            var command = message?.Command;
            if (command?.Body == null ||
                !command.Body.UpdateScheduledTask ||
                !command.StartedAt.HasValue)
            {
                return;
            }

            var scheduledTask = _scheduledTaskRepository.All()
                .SingleOrDefault(task => task.TypeName == command.Body.GetType().FullName);

            if (scheduledTask == null)
            {
                return;
            }

            _logger.Trace("Updating last run time for: {0}", scheduledTask.TypeName);

            var lastExecution = DateTime.UtcNow;
            var startTime = command.StartedAt.Value;
            _scheduledTaskRepository.SetLastExecutionTime(
                scheduledTask.Id,
                lastExecution,
                startTime);

            var cached = _cache.Find(scheduledTask.TypeName);
            if (cached != null)
            {
                cached.LastExecution = lastExecution;
                cached.LastStartTime = startTime;
            }
        }

        public void HandleAsync(ConfigSavedEvent message)
        {
            var rss = _scheduledTaskRepository.GetDefinition(typeof(RssSyncCommand));
            rss.Interval = GetRssSyncInterval();

            var backup = _scheduledTaskRepository.GetDefinition(typeof(BackupCommand));
            backup.Interval = GetBackupInterval();

            _scheduledTaskRepository.UpdateMany(new List<ScheduledTask> { rss, backup });

            _cache.Find(rss.TypeName).Interval = rss.Interval;
            _cache.Find(backup.TypeName).Interval = backup.Interval;
        }

        public void HandleAsync(MovieIndexerConfigSavedEvent message)
        {
            var rss = _scheduledTaskRepository.GetDefinition(typeof(MovieRssSyncCommand));
            rss.Interval = GetMovieRssSyncInterval();

            _scheduledTaskRepository.Update(rss);
            _cache.Find(rss.TypeName).Interval = rss.Interval;
        }
    }
}
