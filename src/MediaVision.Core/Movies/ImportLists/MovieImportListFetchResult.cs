using System.Collections.Generic;
using System.Linq;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListFetchResult
    {
        public MovieImportListFetchResult()
        {
            Movies = new List<MovieImportListItem>();
        }

        public MovieImportListFetchResult(
            IEnumerable<MovieImportListItem> movies,
            bool anyFailure)
        {
            Movies = movies.ToList();
            AnyFailure = anyFailure;
        }

        public List<MovieImportListItem> Movies { get; set; }
        public bool AnyFailure { get; set; }
    }
}
