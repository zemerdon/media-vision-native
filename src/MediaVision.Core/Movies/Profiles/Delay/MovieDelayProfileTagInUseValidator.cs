using System.Collections.Generic;
using System.Linq;
using FluentValidation.Validators;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Movies.Profiles.Delay;

public class MovieDelayProfileTagInUseValidator : PropertyValidator
{
    private readonly IMovieDelayProfileService _delayProfileService;

    public MovieDelayProfileTagInUseValidator(
        IMovieDelayProfileService delayProfileService)
    {
        _delayProfileService = delayProfileService;
    }

    protected override string GetDefaultMessageTemplate()
    {
        return "One or more tags is used in another Movie delay profile";
    }

    protected override bool IsValid(PropertyValidatorContext context)
    {
        if (context.PropertyValue == null)
        {
            return true;
        }

        dynamic instance = context.ParentContext.InstanceToValidate;
        var instanceId = (int)instance.Id;

        if (context.PropertyValue is not HashSet<int> tags ||
            tags.Empty())
        {
            return true;
        }

        return _delayProfileService.All().None(profile =>
            profile.Id != instanceId &&
            profile.Tags.Intersect(tags).Any());
    }
}
