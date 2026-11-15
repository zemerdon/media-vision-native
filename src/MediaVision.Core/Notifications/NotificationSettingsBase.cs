using System;
using Equ;
using MediaVision.Core.ThingiProvider;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Notifications
{
    public abstract class NotificationSettingsBase<TSettings> : IProviderConfig, IEquatable<TSettings>
        where TSettings : NotificationSettingsBase<TSettings>
    {
        private static readonly MemberwiseEqualityComparer<TSettings> Comparer = MemberwiseEqualityComparer<TSettings>.ByProperties;

        public abstract MediaVisionValidationResult Validate();

        public bool Equals(TSettings other)
        {
            return Comparer.Equals(this as TSettings, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as TSettings);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this as TSettings);
        }
    }
}
