using System;
using System.Collections.Generic;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    public interface IProvideSeriesInfo
    {
        Tuple<Series, List<Episode>> GetSeriesInfo(int tvdbSeriesId);
    }
}
