using System.Linq;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities.Commands;

namespace MediaVision.Core.Qualities
{
    // Keep the reset orchestration outside QualityDefinitionService:
    // the Series profile service requires SeriesService -> paths -> FileNameBuilder,
    // which itself requires IQualityDefinitionService. An eager profile-service
    // dependency in QualityDefinitionService makes this a DryIoc constructor cycle.
    public class QualityDefinitionResetCommandService : IExecute<ResetQualityDefinitionsCommand>
    {
        private readonly IQualityDefinitionService _definitions;
        private readonly IQualityProfileService _profiles;

        public QualityDefinitionResetCommandService(
            IQualityDefinitionService definitions,
            IQualityProfileService profiles)
        {
            _definitions = definitions;
            _profiles = profiles;
        }

        public void Execute(ResetQualityDefinitionsCommand message)
        {
            _definitions.ResetToDefaults(message.ResetTitles);

            // Preserve the v1.0.36 contract: reset propagates the persisted
            // Series defaults to all existing Series profiles, including null
            // (unlimited) values. This must never consult Movies state.
            _profiles.UpdateAllSizeLimits(
                _definitions.All()
                    .Select(definition => new QualityProfileSizeLimit(definition))
                    .ToArray());
        }
    }
}
