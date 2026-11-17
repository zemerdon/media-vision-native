using FluentValidation.Results;

namespace MediaVision.Core.Validation
{
    public class MediaVisionValidationFailure : ValidationFailure
    {
        public bool IsWarning { get; set; }
        public string DetailedDescription { get; set; }
        public string InfoLink { get; set; }

        public MediaVisionValidationFailure(string propertyName, string error)
            : base(propertyName, error)
        {
        }

        public MediaVisionValidationFailure(string propertyName, string error, object attemptedValue)
            : base(propertyName, error, attemptedValue)
        {
        }

        public MediaVisionValidationFailure(ValidationFailure validationFailure)
            : base(validationFailure.PropertyName, validationFailure.ErrorMessage, validationFailure.AttemptedValue)
        {
            CustomState = validationFailure.CustomState;
            var state = validationFailure.CustomState as MediaVisionValidationState;

            IsWarning = state is { IsWarning: true };
        }
    }
}
