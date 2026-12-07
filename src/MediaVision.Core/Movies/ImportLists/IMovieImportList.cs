using System;
using MediaVision.Core.ImportLists;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportList : IProvider
    {
        ImportListType ListType { get; }
        TimeSpan MinRefreshInterval { get; }
        MovieImportListFetchResult Fetch();
    }
}
