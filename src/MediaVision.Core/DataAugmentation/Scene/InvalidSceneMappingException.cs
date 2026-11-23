using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.DataAugmentation.Scene
{
    public class InvalidSceneMappingException : MediaVisionException
    {
        public InvalidSceneMappingException(IEnumerable<SceneMapping> mappings, string releaseTitle)
            : base(FormatMessage(mappings, releaseTitle))
        {
        }

        private static string FormatMessage(IEnumerable<SceneMapping> mappings, string releaseTitle)
        {
            return string.Format("Scene Mappings contains a conflict for tvdbids {0}. Please notify Media Vision developers. ({1})", string.Join(",", mappings.Select(v => v.TvdbId.ToString())), releaseTitle);
        }
    }
}
