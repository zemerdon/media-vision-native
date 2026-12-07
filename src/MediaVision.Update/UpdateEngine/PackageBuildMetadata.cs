#pragma warning disable SA1503, SA1117, SA1513, SA1515
using System;
using System.Globalization;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace MediaVision.Update.UpdateEngine
{
    // Read only metadata from the verified extracted NEW package. The update
    // process running now may be an older version: its own BuildInfo is not
    // proof of the version that will be installed.
    public sealed record PackageBuildMetadata(Version Version, DateTime BuildUtc)
    {
        public static PackageBuildMetadata ReadFrom(string updatePackageFolder)
        {
            if (string.IsNullOrWhiteSpace(updatePackageFolder))
                throw new InvalidDataException("New Media Vision package location is missing.");

            var assemblyFile = Path.Combine(updatePackageFolder, "MediaVision.Common.dll");
            if (!File.Exists(assemblyFile))
                throw new FileNotFoundException("Verified new package Common assembly missing.", assemblyFile);

            using var stream = File.OpenRead(assemblyFile);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata)
                throw new InvalidDataException("New Media Vision package contains no .NET metadata.");

            var reader = pe.GetMetadataReader();
            if (!reader.IsAssembly)
                throw new InvalidDataException("New Media Vision package is not an assembly.");

            var assembly = reader.GetAssemblyDefinition();
            string embeddedBuildUtc = null;
            foreach (var attributeHandle in assembly.GetCustomAttributes())
            {
                var attribute = reader.GetCustomAttribute(attributeHandle);
                if (attribute.Constructor.Kind != HandleKind.MemberReference)
                    continue;

                var member = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
                if (member.Parent.Kind != HandleKind.TypeReference)
                    continue;

                var type = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
                if (reader.GetString(type.Name) != "AssemblyMetadataAttribute" ||
                    reader.GetString(type.Namespace) != "System.Reflection")
                    continue;

                var blob = reader.GetBlobReader(attribute.Value);
                if (blob.ReadUInt16() != 1)
                    throw new InvalidDataException("Invalid assembly build-metadata attribute.");

                var key = blob.ReadSerializedString();
                var value = blob.ReadSerializedString();
                if (key != "MediaVisionBuildUtc")
                    continue;

                if (embeddedBuildUtc != null)
                    throw new InvalidDataException("Duplicate packaged build timestamp.");

                embeddedBuildUtc = value;
            }

            if (!DateTime.TryParseExact(embeddedBuildUtc, "yyyy-MM-ddTHH:mm:ss'Z'",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsedUtc) || parsedUtc.Year < 2020)
                throw new InvalidDataException("New package is missing a valid UTC build timestamp.");

            return new PackageBuildMetadata(assembly.Version, parsedUtc);
        }
    }
}
