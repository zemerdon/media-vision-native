using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.ImportLists.Simkl.User
{
    public class SimklUserSettingsValidator : SimklSettingsBaseValidator<SimklUserSettings>
    {
        public SimklUserSettingsValidator()
        {
            RuleFor(c => c.ListType).NotNull();
        }
    }

    public class SimklUserSettings : SimklSettingsBase<SimklUserSettings>
    {
        private static readonly SimklUserSettingsValidator Validator = new();

        public SimklUserSettings()
        {
            ShowType = (int)SimklUserShowType.Shows;
            ListType = (int)SimklUserListType.Watching;
        }

        [FieldDefinition(1, Label = "ImportListsSimklSettingsShowType", Type = FieldType.Select, SelectOptions = typeof(SimklUserShowType), HelpText = "ImportListsSimklSettingsShowTypeHelpText")]
        public int ShowType { get; set; }

        [FieldDefinition(2, Label = "ImportListsSimklSettingsListType", Type = FieldType.Select, SelectOptions = typeof(SimklUserListType), HelpText = "ImportListsSimklSettingsListTypeHelpText")]
        public int ListType { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
