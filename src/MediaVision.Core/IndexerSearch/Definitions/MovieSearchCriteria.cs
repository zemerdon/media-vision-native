using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies;

namespace MediaVision.Core.IndexerSearch.Definitions
{
    public class MovieSearchCriteria
    {
        public Movie Movie { get; set; }
        public List<string> SceneTitles { get; set; } = new List<string>();
        public bool UserInvokedSearch { get; set; }
        public bool InteractiveSearch { get; set; }

        public List<string> QueryTitles => SceneTitles
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Distinct()
            .ToList();

        public override string ToString()
        {
            return $"[{Movie?.Title}]";
        }
    }
}
