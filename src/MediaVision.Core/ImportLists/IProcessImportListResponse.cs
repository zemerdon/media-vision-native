using System.Collections.Generic;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.ImportLists
{
    public interface IParseImportListResponse
    {
        IList<ImportListItemInfo> ParseResponse(ImportListResponse importListResponse);
    }
}
