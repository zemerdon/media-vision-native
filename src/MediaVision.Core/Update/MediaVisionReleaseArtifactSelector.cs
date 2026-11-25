using System;
using System.Linq;
using System.Runtime.InteropServices;
using MediaVision.Common.EnvironmentInfo;

namespace MediaVision.Core.Update
{
    public interface IMediaVisionReleaseArtifactSelector
    {
        MediaVisionReleaseArtifact SelectApplicationArtifact(MediaVisionReleaseManifest manifest);
        MediaVisionReleaseArtifact SelectArtifact(MediaVisionReleaseManifest manifest, string component, Os os, Architecture architecture);
        string GetRuntime(Os os, Architecture architecture);
    }

    public class MediaVisionReleaseArtifactSelector : IMediaVisionReleaseArtifactSelector
    {
        public MediaVisionReleaseArtifact SelectApplicationArtifact(MediaVisionReleaseManifest manifest)
        {
            return SelectArtifact(
                manifest,
                "app",
                OsInfo.Os,
                RuntimeInformation.OSArchitecture);
        }

        public MediaVisionReleaseArtifact SelectArtifact(
            MediaVisionReleaseManifest manifest,
            string component,
            Os os,
            Architecture architecture)
        {
            if (manifest?.Artifacts == null)
            {
                return null;
            }

            var runtime = GetRuntime(os, architecture);

            return manifest.Artifacts.SingleOrDefault(artifact =>
                string.Equals(artifact.Component, component, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(artifact.Runtime, runtime, StringComparison.OrdinalIgnoreCase));
        }

        public string GetRuntime(Os os, Architecture architecture)
        {
            var architectureName = architecture switch
            {
                Architecture.X64 => "x64",
                Architecture.X86 => "x86",
                Architecture.Arm => "arm",
                Architecture.Arm64 => "arm64",
                _ => throw new NotSupportedException($"Unsupported update architecture: {architecture}")
            };

            return os switch
            {
                Os.Windows => $"win-{architectureName}",
                Os.Linux => $"linux-{architectureName}",
                Os.LinuxMusl => $"linux-musl-{architectureName}",
                Os.Osx => $"osx-{architectureName}",
                Os.Bsd => $"freebsd-{architectureName}",
                _ => throw new NotSupportedException($"Unsupported update operating system: {os}")
            };
        }
    }
}
