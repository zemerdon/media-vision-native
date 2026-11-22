using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Validation
{
    public class MediaVisionValidationResult : ValidationResult
    {
        public MediaVisionValidationResult()
        {
            Failures = new List<MediaVisionValidationFailure>();
            Errors = new List<MediaVisionValidationFailure>();
            Warnings = new List<MediaVisionValidationFailure>();
        }

        public MediaVisionValidationResult(ValidationResult validationResult)
            : this(validationResult.Errors)
        {
        }

        public MediaVisionValidationResult(IEnumerable<ValidationFailure> failures)
        {
            var errors = new List<MediaVisionValidationFailure>();
            var warnings = new List<MediaVisionValidationFailure>();

            foreach (var failureBase in failures)
            {
                if (failureBase is not MediaVisionValidationFailure failure)
                {
                    failure = new MediaVisionValidationFailure(failureBase);
                }

                if (failure.IsWarning)
                {
                    warnings.Add(failure);
                }
                else
                {
                    errors.Add(failure);
                }
            }

            Failures = errors.Concat(warnings).ToList();
            Errors = errors;
            errors.ForEach(base.Errors.Add);
            Warnings = warnings;
        }

        public IList<MediaVisionValidationFailure> Failures { get; private set; }
        public new IList<MediaVisionValidationFailure> Errors { get; private set; }
        public IList<MediaVisionValidationFailure> Warnings { get; private set; }

        public virtual bool HasWarnings => Warnings.Any();

        public override bool IsValid => Errors.Empty();
    }
}
