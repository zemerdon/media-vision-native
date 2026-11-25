namespace MediaVision.Core.CustomFormats
{
    public class EditionSpecification :
        RegexSpecificationBase,
        IMovieOnlyCustomFormatSpecification
    {
        public override int Order => 2;
        public override string ImplementationName => "Edition";
        public override string InfoLink =>
            "https://github.com/zemerdon/media-vision/issues";

        protected override bool IsSatisfiedByWithoutNegate(
            CustomFormatInput input)
        {
            return MatchString(input.MovieInfo?.Edition);
        }
    }
}
