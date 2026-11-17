using System;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace MediaVision.Common.EnvironmentInfo
{
    public static class BuildInfo
    {
        static BuildInfo()
        {
            var assembly = Assembly.GetExecutingAssembly();

            Version = assembly.GetName().Version;

            var attributes = assembly.GetCustomAttributes(true);

            Branch = "unknown";

            var config = attributes.OfType<AssemblyConfigurationAttribute>().FirstOrDefault();
            if (config != null)
            {
                Branch = config.Configuration;
            }

            Release = $"{Version}-{Branch}";

            // Tar packages normalize binary file times to 1970 for reproducibility.
            // Build UTC must therefore come from explicit embedded source metadata.
            var stamp = attributes.OfType<AssemblyMetadataAttribute>()
                                  .FirstOrDefault(a => a.Key == "MediaVisionBuildUtc")?.Value;
            if (!DateTime.TryParseExact(
                    stamp,
                    "yyyy-MM-ddTHH:mm:ss'Z'",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var recordedBuildDate) || recordedBuildDate.Year < 2020)
            {
                throw new InvalidOperationException("Media Vision build UTC metadata is missing or invalid.");
            }

            BuildDateTime = recordedBuildDate;
        }

        public static string AppName { get; } = "Media Vision";

        public static Version Version { get; }
        public static string Branch { get; }
        public static string Release { get; }

        public static DateTime BuildDateTime { get; }

        public static bool IsDebug
        {
            get
            {
#if DEBUG
                return true;
#else
                return false;
#endif
            }
        }
    }
}
