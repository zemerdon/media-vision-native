using System;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Tv
{
    public class MonitoringOptions : IEmbeddedDocument
    {
        public bool IgnoreEpisodesWithFiles { get; set; }
        public bool IgnoreEpisodesWithoutFiles { get; set; }
        public MonitorTypes Monitor { get; set; }
    }

    public enum MonitorTypes
    {
        Unknown,
        All,
        Future,
        Missing,
        Existing,
        FirstSeason,
        LastSeason,

        [Obsolete]
        LatestSeason,

        Pilot,
        Recent,
        MonitorSpecials,
        UnmonitorSpecials,
        None,
        Skip
    }

    public static class MonitorTypesExtensions
    {
        public static bool? GetSeriesMonitoredOverride(this MonitorTypes monitor)
        {
            switch (monitor)
            {
                case MonitorTypes.All:
                case MonitorTypes.Future:
                case MonitorTypes.Missing:
                case MonitorTypes.Existing:
                case MonitorTypes.FirstSeason:
                case MonitorTypes.LastSeason:
                case MonitorTypes.Pilot:
                case MonitorTypes.Recent:
                    return true;

                case MonitorTypes.None:
                    return false;

                case MonitorTypes.Unknown:
                case MonitorTypes.MonitorSpecials:
                case MonitorTypes.UnmonitorSpecials:
                case MonitorTypes.Skip:
                default:
                    return null;
            }
        }
    }

    public enum NewItemMonitorTypes
    {
        All,
        None
    }
}
