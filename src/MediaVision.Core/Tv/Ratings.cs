using MediaVision.Core.Datastore;

namespace MediaVision.Core.Tv
{
    public class Ratings : IEmbeddedDocument
    {
        public int Votes { get; set; }
        public decimal Value { get; set; }
    }
}
