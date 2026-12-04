namespace MediaVision.Core.Movies;

// Coordinate folder audit corrections with the normal Movie disk scanner.
internal static class MovieFolderPathGate
{
    internal static readonly object Sync = new();
}
