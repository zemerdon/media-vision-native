using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Backup;
using MediaVision.Core.Configuration;
using MediaVision.Core.Update;
using MediaVision.Core.Update.History;
using MediaVision.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.Update
{
    [V5ApiController]
    public class UpdateController : Controller
    {
        private readonly IRecentUpdateProvider _recentUpdateProvider;
        private readonly IUpdateHistoryService _updateHistoryService;
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IAppFolderInfo _appFolderInfo;

        public UpdateController(IRecentUpdateProvider recentUpdateProvider, IUpdateHistoryService updateHistoryService, IConfigFileProvider configFileProvider, IAppFolderInfo appFolderInfo)
        {
            _recentUpdateProvider = recentUpdateProvider;
            _updateHistoryService = updateHistoryService;
            _configFileProvider = configFileProvider;
            _appFolderInfo = appFolderInfo;
        }

        [HttpGet("progress")]
        public object GetProgress()
        {
            var progress = NativeUpdateProgress.Read(_appFolderInfo.AppDataFolder);
            return new
            {
                progress = new
                {
                    progress.State,
                    progress.Stage,
                    progress.TargetVersion,
                    progress.StartedUtc,
                    progress.UpdatedUtc,
                    progress.ProcessId,
                    progress.ProcessRunning,
                    progress.Owner,
                    progress.ProcessedBytes,
                    progress.TotalBytes,
                    progress.RequiresRecovery
                },
                observedUtc = global::System.DateTime.UtcNow,
                backup = progress.State == "running" && progress.Stage == "Creating optional pre-update backup"
                    ? BackupProgressTracker.Snapshot()
                    : null
            };
        }

        [HttpGet]
        [Produces("application/json")]
        public Ok<List<UpdateResource>> GetRecentUpdates()
        {
            var resources = _recentUpdateProvider.GetRecentUpdatePackages()
                                                 .OrderByDescending(u => u.Version)
                                                 .ToResource();

            if (resources.Any())
            {
                var first = resources.First();
                first.Latest = true;

                if (first.Version > BuildInfo.Version)
                {
                    first.Installable = true;
                }

                var installed = resources.SingleOrDefault(r => r.Version == BuildInfo.Version);

                if (installed != null)
                {
                    installed.Installed = true;
                }

                if (!_configFileProvider.LogDbEnabled)
                {
                    return TypedResults.Ok(resources);
                }

                var updateHistory = _updateHistoryService.InstalledSince(resources.Last().ReleaseDate);
                var installDates = updateHistory
                                                        .DistinctBy(v => v.Version)
                                                        .ToDictionary(v => v.Version);

                foreach (var resource in resources)
                {
                    if (installDates.TryGetValue(resource.Version, out var installDate))
                    {
                        resource.InstalledOn = installDate.Date;
                    }
                }
            }

            return TypedResults.Ok(resources);
        }
    }
}
