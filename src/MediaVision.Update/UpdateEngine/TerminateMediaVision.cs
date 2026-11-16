using System;
using MediaVision.Common;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Processes;
using NLog;
using IServiceProvider = MediaVision.Common.IServiceProvider;

namespace MediaVision.Update.UpdateEngine
{
    public interface ITerminateMediaVision
    {
        void Terminate(int processId);
    }

    public class TerminateMediaVision : ITerminateMediaVision
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IProcessProvider _processProvider;
        private readonly Logger _logger;

        public TerminateMediaVision(IServiceProvider serviceProvider, IProcessProvider processProvider, Logger logger)
        {
            _serviceProvider = serviceProvider;
            _processProvider = processProvider;
            _logger = logger;
        }

        public void Terminate(int processId)
        {
            if (OsInfo.IsWindows)
            {
                _logger.Info("Stopping all running services");

                if (_serviceProvider.ServiceExist(ServiceProvider.SERVICE_NAME)
                    && _serviceProvider.IsServiceRunning(ServiceProvider.SERVICE_NAME))
                {
                    try
                    {
                        _logger.Info("MediaVision Service is installed and running");
                        _serviceProvider.Stop(ServiceProvider.SERVICE_NAME);
                    }
                    catch (Exception e)
                    {
                        _logger.Error(e, "couldn't stop service");
                    }
                }

                _logger.Info("Killing all running processes");

                _processProvider.KillAll(ProcessProvider.MEDIA_VISION_CONSOLE_PROCESS_NAME);
                _processProvider.KillAll(ProcessProvider.MEDIA_VISION_PROCESS_NAME);
            }
            else
            {
                _logger.Info("Killing all running processes");

                _processProvider.KillAll(ProcessProvider.MEDIA_VISION_CONSOLE_PROCESS_NAME);
                _processProvider.KillAll(ProcessProvider.MEDIA_VISION_PROCESS_NAME);

                _processProvider.Kill(processId);
            }
        }
    }
}
