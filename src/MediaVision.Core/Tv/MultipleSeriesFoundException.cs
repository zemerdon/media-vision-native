using System.Collections.Generic;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Tv
{
    public class MultipleSeriesFoundException : MediaVisionException
    {
        public List<Series> Series { get; set; }

        public MultipleSeriesFoundException(List<Series> series, string message, params object[] args)
            : base(message, args)
        {
            Series = series;
        }
    }
}
