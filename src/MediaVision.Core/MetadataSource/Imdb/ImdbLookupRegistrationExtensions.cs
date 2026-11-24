using DryIoc;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public static class ImdbLookupRegistrationExtensions
    {
        public static IContainer AddImdbLookupIsolation(this IContainer container)
        {
            // Registration auto-discovery also sees inherited interfaces on
            // Series/Movie-scoped lookups. Keep the unscoped legacy service
            // explicitly host-backed so neither manager can inadvertently
            // become another manager's operational fallback.
            container.Register<IImdbMetadataLookup, ImdbMetadataLookupService>(
                Reuse.Singleton, ifAlreadyRegistered: IfAlreadyRegistered.Replace);
            return container;
        }
    }
}
