using System.Collections.Generic;
using MediaVision.Common.Extensions;
using MediaVision.Core.Configuration;
using MediaVision.Core.Lifecycle;
using MediaVision.Core.Messaging.Events;
using NLog;

namespace MediaVision.Core.Update
{
    public interface IUpdaterConfigProvider
    {
    }

    public class UpdaterConfigProvider : IUpdaterConfigProvider, IHandle<ApplicationStartedEvent>
    {
        private readonly Logger _logger;
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IDeploymentInfoProvider _deploymentInfoProvider;

        public UpdaterConfigProvider(IDeploymentInfoProvider deploymentInfoProvider, IConfigFileProvider configFileProvider, Logger logger)
        {
            _deploymentInfoProvider = deploymentInfoProvider;
            _configFileProvider = configFileProvider;
            _logger = logger;
        }

        public void Handle(ApplicationStartedEvent message)
        {
            // The user-facing mechanism is now fixed to BuiltIn.
            // Still let externally managed deployments enforce their
            // package-controlled release channel and installation safety.

            if (_deploymentInfoProvider.IsExternalUpdateMechanism)
            {
                var currentBranch = _configFileProvider.Branch;
                var packageBranch = _deploymentInfoProvider.PackageBranch;
                if (packageBranch.IsNotNullOrWhiteSpace() && packageBranch != currentBranch)
                {
                    _logger.Info("External updater uses branch {0} instead of the currently selected {1}, changing to {0}.", packageBranch, currentBranch);
                    ChangeBranch(packageBranch);
                }
            }
        }

        private void ChangeBranch(string branch)
        {
            var config = new Dictionary<string, object>
            {
                [nameof(_configFileProvider.Branch)] = branch
            };
            _configFileProvider.SaveConfigDictionary(config);
        }
    }
}
