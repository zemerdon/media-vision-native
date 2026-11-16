namespace MediaVision.Core.Validation
{
    public class MediaVisionValidationState
    {
        public static MediaVisionValidationState Warning = new MediaVisionValidationState { IsWarning = true };

        public bool IsWarning { get; set; }
    }
}
