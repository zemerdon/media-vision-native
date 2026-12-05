using System.Collections.Generic;
using MediaVision.Core.Extras.Files;
using MediaVision.Core.Tv;

namespace MediaVision.Core.Extras
{
    public interface IImportExistingExtraFiles
    {
        int Order { get; }
        IEnumerable<ExtraFile> ProcessFiles(Series series, List<string> filesOnDisk, List<string> importedFiles, string fileNameBeforeRename);
    }
}
