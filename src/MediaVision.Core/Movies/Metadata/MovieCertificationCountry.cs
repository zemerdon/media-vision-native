using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaVision.Core.Movies.Metadata;

public static class MovieCertificationCountries
{
    public const string Default = "US";

    public static readonly IReadOnlyList<string> All = new[]
    {
        "AU",
        "BR",
        "CA",
        "FR",
        "DE",
        "GB",
        "IN",
        "IE",
        "IT",
        "NZ",
        "RO",
        "ES",
        "US"
    };

    public static bool IsValid(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               All.Contains(value.Trim().ToUpperInvariant());
    }

    public static string Normalize(string value)
    {
        return IsValid(value)
            ? value.Trim().ToUpperInvariant()
            : Default;
    }
}
