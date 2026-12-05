using System;
using Equ;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Indexers
{
    public abstract class IndexerDefinitionBase : ProviderDefinition
    {
        public const int DefaultIndexerPriority = 25;

        protected IndexerDefinitionBase()
        {
            Priority = DefaultIndexerPriority;
        }

        [MemberwiseEqualityIgnore]
        public DownloadProtocol Protocol { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsRss { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsSearch { get; set; }

        public bool EnableRss { get; set; }
        public bool EnableAutomaticSearch { get; set; }
        public bool EnableInteractiveSearch { get; set; }
        public int DownloadClientId { get; set; }
        public int Priority { get; set; }

        [MemberwiseEqualityIgnore]
        public override bool Enable => EnableRss || EnableAutomaticSearch || EnableInteractiveSearch;
    }

    public class IndexerDefinition : IndexerDefinitionBase, IEquatable<IndexerDefinition>
    {
        private static readonly MemberwiseEqualityComparer<IndexerDefinition> Comparer = MemberwiseEqualityComparer<IndexerDefinition>.ByProperties;

        public const int DefaultPriority = DefaultIndexerPriority;

        public int SeasonSearchMaximumSingleEpisodeAge { get; set; }

        [MemberwiseEqualityIgnore]
        public IndexerStatus Status { get; set; }

        public bool Equals(IndexerDefinition other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as IndexerDefinition);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
