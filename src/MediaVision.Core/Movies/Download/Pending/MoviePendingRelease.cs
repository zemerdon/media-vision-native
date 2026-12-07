using System;
using MediaVision.Core.Datastore;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Download.Pending;

public class MoviePendingRelease : ModelBase
{
    public int MovieId { get; set; }
    public DateTime Added { get; set; }
    public ReleaseInfo Release { get; set; }
    public PendingReleaseReason Reason { get; set; }
}
