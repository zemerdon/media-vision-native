#pragma warning disable SA1117 // Diagnostic identity matching checks use readable multiline predicates.
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaVision.Api.V5.Diagnostics;

// Diagnostic evidence only: never converts or writes manager-owned library rows.
// Title/year agreement is necessary but never sufficient for an IMDb identity.
// Two independently captured provider passes must agree on the exact IMDb ID.
public static class CrossProviderIdentityAssessment
{
    public sealed record Result(
        bool PrimaryAmbiguous,
        bool IdentityCorroborated,
        bool ConflictingAutoSelection,
        string? CorroboratedImdbId);

    private static readonly HashSet<string> TrustedReasons = new(StringComparer.Ordinal)
    {
        "unique_exact_title",
        "unique_exact_title_year",
        "unique_season_evidence",
        "confident_import_match"
    };

    public static Result Assess(
        ContributionDiagnosticsStore.Evidence? imdb,
        ContributionDiagnosticsStore.Evidence? secondary)
    {
        if (imdb is null || imdb.Provider != "imdb")
        {
            return new Result(false, false, false, null);
        }

        var conflicted = secondary is not null &&
                         !string.IsNullOrWhiteSpace(imdb.SelectedImdbId) &&
                         !string.IsNullOrWhiteSpace(secondary.SelectedImdbId) &&
                         !string.Equals(imdb.SelectedImdbId, secondary.SelectedImdbId,
                             StringComparison.OrdinalIgnoreCase);

        var candidates = (imdb.Candidates ?? new())
            .Where(candidate => ValidId(candidate.ImdbId) && MatchesFolder(imdb, candidate))
            .ToList();
        var groups = candidates.GroupBy(candidate => candidate.ImdbId!,
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(),
                StringComparer.OrdinalIgnoreCase);
        var ambiguous = groups.Count >= 2;
        if (!ambiguous || conflicted || secondary is null ||
            secondary.Provider is not ("tvdb" or "tmdb") ||
            imdb.Manager != secondary.Manager ||
            !ContributionDiagnosticsStore.Valid(imdb.Manager, secondary.Provider) ||
            imdb.ProviderMismatch == true || secondary.ProviderMismatch == true ||
            !TrustedReasons.Contains(secondary.MatchReason ?? "") ||
            !ValidId(secondary.SelectedImdbId) ||
            !groups.TryGetValue(secondary.SelectedImdbId!, out var matchingPrimary) ||
            matchingPrimary.Count != 1)
        {
            return new Result(ambiguous, false, conflicted, null);
        }

        var secondaryMatches = (secondary.Candidates ?? new())
            .Count(candidate => ValidId(candidate.ImdbId) &&
                                string.Equals(candidate.ImdbId, secondary.SelectedImdbId,
                                    StringComparison.OrdinalIgnoreCase) &&
                                MatchesFolder(imdb, candidate));
        if (secondaryMatches != 1)
        {
            return new Result(true, false, conflicted, null);
        }

        return new Result(true, true, false, matchingPrimary[0].ImdbId);
    }

    private static bool ValidId(string? id) =>
        !string.IsNullOrWhiteSpace(id) &&
        Regex.IsMatch(id, @"^tt\d{7,}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static bool MatchesFolder(
        ContributionDiagnosticsStore.Evidence evidence,
        ContributionDiagnosticsStore.Candidate candidate)
    {
        if (string.IsNullOrWhiteSpace(evidence.Term) ||
            string.IsNullOrWhiteSpace(candidate.Title))
        {
            return false;
        }

        var name = Regex.Replace(candidate.Title,
            @"\s+[\[(](?:18|19|20)\d{2}[\])]\s*$", "");
        return Canonical(name) == Canonical(evidence.Term) &&
               (!evidence.Year.HasValue || candidate.Year == evidence.Year);
    }

    private static string Canonical(string title)
    {
        var normalized = title.Replace("&", " and ").Normalize(NormalizationForm.FormD);
        var result = new StringBuilder();
        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category is UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpacingCombiningMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                result.Append(char.ToLowerInvariant(c));
            }
        }

        return result.ToString();
    }
}
