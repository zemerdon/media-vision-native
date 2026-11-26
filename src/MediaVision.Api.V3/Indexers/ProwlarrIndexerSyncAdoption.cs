using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using MediaVision.Core.Indexers.Newznab;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Api.V3.Indexers
{
    // Prowlarr may no longer recognize a remote indexer after its own
    // application map or Prowlarr Server URL changes. Adopt ONLY an existing
    // Prowlarr-managed indexer with the same upstream numeric ID and name,
    // implementation and verified upstream identity; never silently update it.
    public static class ProwlarrIndexerSyncAdoption
    {
        private static readonly Regex ManagedPath = new(@"/(?<indexer>[0-9]{1,6})/?$", RegexOptions.Compiled);

        public static TDefinition FindMatch<TResource, TDefinition>(
            TResource incoming,
            IEnumerable<TDefinition> existingDefinitions)
            where TResource : ProviderResource<TResource>
            where TDefinition : ProviderDefinition
        {
            return FindMatchCore(incoming, existingDefinitions, true);
        }

        public static bool IsManagedRequest<TResource>(TResource resource)
            where TResource : ProviderResource<TResource>
        {
            if (resource == null ||
                resource.Name?.EndsWith(" (Prowlarr)", StringComparison.OrdinalIgnoreCase) != true ||
                (resource.Implementation != "Newznab" && resource.Implementation != "Torznab") ||
                resource.Fields == null)
            {
                return false;
            }

            // Manual editor updates commonly send the masked API key.
            // Those remain ordinary editable indexer updates. Only a fully
            // specified upstream Prowlarr synchronization is fail-closed.
            // Malformed upstream URLs must ALSO fail closed instead of
            // falling through to mutable provider updates.
            var key = GetField(resource, "apiKey");
            return !string.IsNullOrWhiteSpace(key) && key != "********";
        }

        // Prowlarr app mappings can contain stale route IDs. Resolve the
        // incoming identity within the target manager and never write to a
        // different existing indexer merely to satisfy a stale mapping.
        public static TDefinition FindUpdateMatch<TResource, TDefinition>(
            int routeId,
            TResource incoming,
            IEnumerable<TDefinition> existingDefinitions)
            where TResource : ProviderResource<TResource>
            where TDefinition : ProviderDefinition
        {
            if (routeId <= 0 || incoming == null)
            {
                return null;
            }

            var definitions = existingDefinitions.ToList();
            var matchingIdentity = FindMatchCore(incoming, definitions, false);
            if (matchingIdentity == null)
            {
                return null;
            }

            if (matchingIdentity.Id == routeId)
            {
                // All verified Prowlarr-managed PUTs are idempotent; do not
                // overwrite local disabled flags even with a correct body ID.
                return matchingIdentity;
            }

            // A stale Prowlarr AppIndexerMap may PUT a different indexer's
            // name through this route. Never overwrite either record. Permit
            // a no-write response only when both existing records came from
            // the same Prowlarr instance and each has a valid managed URL.
            var routed = definitions.FirstOrDefault(item => item.Id == routeId);
            if (routed == null ||
                routed.Name?.EndsWith(" (Prowlarr)", StringComparison.OrdinalIgnoreCase) != true ||
                !TryManagedUri(GetExistingUrl(routed.Settings), out var routedUri, out _) ||
                !TryManagedUri(GetExistingUrl(matchingIdentity.Settings), out var matchingUri, out _) ||
                !SameManagedServer(routedUri, matchingUri) ||
                !string.Equals(GetExistingKey(routed.Settings), GetExistingKey(matchingIdentity.Settings), StringComparison.Ordinal))
            {
                return null;
            }

            return matchingIdentity;
        }

        private static bool SameManagedServer(Uri first, Uri second)
        {
            var left = ManagedPath.Match(first.AbsolutePath);
            var right = ManagedPath.Match(second.AbsolutePath);
            return left.Success && right.Success &&
                   string.Equals(
                       first.GetLeftPart(UriPartial.Authority),
                       second.GetLeftPart(UriPartial.Authority),
                       StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(
                       first.AbsolutePath[..left.Index],
                       second.AbsolutePath[..right.Index],
                       StringComparison.Ordinal);
        }

        private static TDefinition FindMatchCore<TResource, TDefinition>(
            TResource incoming,
            IEnumerable<TDefinition> existingDefinitions,
            bool isCreate)
            where TResource : ProviderResource<TResource>
            where TDefinition : ProviderDefinition
        {
            if (incoming == null || (isCreate && incoming.Id != 0) ||
                incoming.Fields == null || string.IsNullOrWhiteSpace(incoming.Name) ||
                !incoming.Name.EndsWith(" (Prowlarr)", StringComparison.OrdinalIgnoreCase) ||
                (incoming.Implementation != "Newznab" && incoming.Implementation != "Torznab") ||
                string.IsNullOrWhiteSpace(incoming.ConfigContract))
            {
                return null;
            }

            var requestedUrl = GetField(incoming, "baseUrl");
            var requestedKey = GetField(incoming, "apiKey");

            if (string.IsNullOrWhiteSpace(requestedKey) || requestedKey == "********" ||
                !TryManagedUri(requestedUrl, out _, out var upstreamId))
            {
                return null;
            }

            // Fail closed if multiple existing records claim the same identity.
            var matches = existingDefinitions.Where(item =>
            {
                if (item == null || item.Id <= 0 ||
                    !string.Equals(item.Name, incoming.Name, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(item.Implementation, incoming.Implementation, StringComparison.Ordinal) ||
                    !string.Equals(item.Settings?.GetType().Name, incoming.ConfigContract, StringComparison.Ordinal))
                {
                    return false;
                }

                var localUrl = GetExistingUrl(item.Settings);
                if (!TryManagedUri(localUrl, out _, out var localUpstreamId) ||
                    upstreamId != localUpstreamId)
                {
                    return false;
                }

                // Even when the upstream URL matches, a changed API key may
                // belong to a different Prowlarr installation with reused
                // numeric indexer IDs. Never adopt without the saved key.
                return string.Equals(requestedKey, GetExistingKey(item.Settings), StringComparison.Ordinal);
            }).Take(2).ToList();

            return matches.Count == 1 ? matches[0] : null;
        }

        private static string GetField<TResource>(TResource resource, string name)
            where TResource : ProviderResource<TResource>
        {
            var field = resource.Fields.FirstOrDefault(f =>
                string.Equals(f.Name, name, StringComparison.Ordinal));
            return field?.Value switch
            {
                string text => text,
                JsonElement value when value.ValueKind == JsonValueKind.String => value.GetString(),
                _ => null
            };
        }

        private static string GetExistingUrl(IProviderConfig settings)
        {
            return settings switch
            {
                NewznabSettings series => series.BaseUrl,
                MovieNewznabSettings movie => movie.BaseUrl,
                _ => null
            };
        }

        private static string GetExistingKey(IProviderConfig settings)
        {
            return settings switch
            {
                NewznabSettings series => series.ApiKey,
                MovieNewznabSettings movie => movie.ApiKey,
                _ => null
            };
        }

        private static bool TryManagedUri(string value, out Uri uri, out string upstreamId)
        {
            uri = null;
            upstreamId = null;

            if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed) ||
                (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) ||
                parsed.UserInfo.Length != 0 || parsed.Query.Length != 0 ||
                parsed.Fragment.Length != 0)
            {
                return false;
            }

            var match = ManagedPath.Match(parsed.AbsolutePath);
            if (!match.Success)
            {
                return false;
            }

            uri = parsed;
            upstreamId = match.Groups["indexer"].Value;
            return true;
        }
    }
}
