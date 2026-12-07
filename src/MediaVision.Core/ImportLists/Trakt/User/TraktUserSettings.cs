using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.ImportLists.Trakt.User
{
    public class TraktUserSettingsValidator : TraktSettingsBaseValidator<TraktUserSettings>
    {
        public TraktUserSettingsValidator()
        {
            RuleFor(c => c.TraktListType).NotNull();
            RuleFor(c => c.TraktWatchedListType).NotNull();
            RuleFor(c => c.AuthUser).NotEmpty();

            RuleFor(c => c.Years)
                .Must(BeValidYearRange)
                .When(c => c.Years.IsNotNullOrWhiteSpace())
                .WithMessage("Not a valid year or range of years");
        }
    }

    public class TraktUserSettings : TraktSettingsBase<TraktUserSettings>
    {
        private static readonly TraktUserSettingsValidator Validator = new();

        public TraktUserSettings()
        {
            TraktListType = (int)TraktUserListType.UserWatchList;
            TraktWatchedListType = (int)TraktUserWatchedListType.All;
            TraktWatchSorting = (int)TraktUserWatchSorting.Rank;
        }

        [FieldDefinition(1, Label = "ImportListsTraktSettingsListType", Type = FieldType.Select, SelectOptions = typeof(TraktUserListType), HelpText = "ImportListsTraktSettingsListTypeHelpText")]
        public int TraktListType { get; set; }

        [FieldDefinition(2, Label = "ImportListsTraktSettingsWatchedListFilter", Type = FieldType.Select, SelectOptions = typeof(TraktUserWatchedListType), HelpText = "ImportListsTraktSettingsWatchedListFilterSeriesHelpText")]
        public int TraktWatchedListType { get; set; }

        [FieldDefinition(3, Label = "ImportListsTraktSettingsWatchListSorting", Type = FieldType.Select, SelectOptions = typeof(TraktUserWatchSorting), HelpText = "ImportListsTraktSettingsWatchListSortingHelpText")]
        public int TraktWatchSorting { get; set; }

        [FieldDefinition(4, Label = "Username", HelpText = "ImportListsTraktSettingsUserListUsernameHelpText")]
        public string Username { get; set; }

        [FieldDefinition(5, Label = "ImportListsTraktSettingsYears", HelpText = "ImportListsTraktSettingsYearsSeriesHelpText")]
        public string Years { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }

    public enum TraktUserWatchSorting
    {
        Rank = 0,
        Added = 1,
        Title = 2,
        Released = 3
    }
}
