using System.Collections.Generic;
using MediaVision.Common.Extensions;
using MediaVision.Common.Http;

namespace MediaVision.Core.ImportLists.Trakt.List
{
    public class TraktListRequestGenerator : TraktRequestGeneratorBase<TraktListSettings>
    {
        public TraktListRequestGenerator(TraktListSettings settings, string clientId, int pageSize, int maxNumResults)
            : base(settings, clientId, pageSize, maxNumResults)
        {
        }

        protected override void SetResource(HttpRequestBuilder requestBuilder)
        {
            requestBuilder
                .Resource("/users/{userName}/lists/{listName}/items/show,season,episode")
                .SetSegment("userName", Settings.Username.Trim())
                .SetSegment("listName", Settings.Listname.ToUrlSlug());
        }

        protected override Dictionary<string, string> GetFilterParameters()
        {
            return TraktQueryHelper.BuildFilterParameters(Settings.Rating, Settings.Genres, Settings.Years, _pageSize, Settings.TraktAdditionalParameters);
        }
    }
}
