using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using FluentValidation.Results;

namespace MediaVision.Core.Validation
{
    public static class MediaVisionValidationExtensions
    {
        public static MediaVisionValidationResult Filter(this MediaVisionValidationResult result, params string[] fields)
        {
            var failures = result.Failures.Where(v => fields.Contains(v.PropertyName)).ToArray();

            return new MediaVisionValidationResult(failures);
        }

        public static void ThrowOnError(this MediaVisionValidationResult result)
        {
            if (!result.IsValid)
            {
                throw new ValidationException(result.Errors);
            }
        }

        public static bool HasErrors(this List<ValidationFailure> list)
        {
            return list.Any(item => item is not MediaVisionValidationFailure { IsWarning: true });
        }
    }
}
