using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.RootFolders;
using NLog;

namespace MediaVision.Core.Movies.Importing;

public sealed record MovieFolderAuditRoot(int Id, string Path);

public sealed record MovieFolderAuditFile(string Name, string Title, int? Year);

public sealed class MovieFolderAuditRow
{
    public string Folder { get; init; }
    public string Status { get; init; }
    public string Reason { get; init; }
    public List<MovieFolderAuditFile> Files { get; init; } = new();
    public string SuggestedFolder { get; init; }
    public string Token { get; init; }
    public int? ImportedMovieId { get; init; }
    public string ImportedMovieTitle { get; init; }
}

public sealed class MovieFolderAuditResult
{
    public int Scanned { get; set; }
    public int Matched { get; set; }
    public int Protected { get; set; }
    public List<MovieFolderAuditRow> Rows { get; } = new();
}

public sealed record MovieFolderRenameItem(string Folder, string Token);

public sealed record MovieFolderRenameProgress(int Completed, int Total, string CurrentFolder, string Destination, string Status, string Message);

public interface IMovieFolderAuditService
{
    List<MovieFolderAuditRoot> Roots();
    MovieFolderAuditResult Scan(int rootId, CancellationToken cancellationToken);
    string Rename(int rootId, string folder, string token);
    void RenameBatch(int rootId, List<MovieFolderRenameItem> items, Action<MovieFolderRenameProgress> progress, CancellationToken cancellationToken);
}

// Advisory service. No provider lookups, identity changes, imports,
// media file writes or Series configuration. A filename is not proof of identity.
public sealed class MovieFolderAuditService : IMovieFolderAuditService
{
    private static readonly Regex YearPattern = new(@"(?:[ ._\-\[(])(?<year>(?:18|19|20)\d{2})(?=$|[ ._\-\])])", RegexOptions.Compiled);
    private static readonly Regex KnownReleaseSuffix = new(@"^(?:480[pi]|576[pi]|720[pi]|1080[pi]|2160[pi]|4320[pi]|[48]k|blu[ ._-]?ray|b[dr]rip|web[ ._-]?(?:dl|rip)|hdtv|dvdrip|remux|x26[45]|h26[45]|hevc|av1|hdr10?|dolby[ ._-]?vision|dts|aac|atmos|dubbed|subbed|proper|repack|rerip|vostfr|remastered|extended|unrated|director[’\x27]?s?[ ._-]+cut|special[ ._-]+edition|theatrical[ ._-]+cut|imax|(?:8|10)bit|(?:2\.0|5\.1|7\.1)|\d+(?:\.\d+)?[ ]*(?:mib|gib|mb|gb)|yts(?:[ ._-]+(?:ag|mx|lt|am))?|\d{1,3}(?:st|nd|rd|th)[ ._-]+anniversary)(?=$|[ ._\-\[\]()])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex WordPattern = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
    private static readonly HashSet<string> SpecialFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "$recycle.bin", "system volume information", "recycler", "lost+found", ".appledb",
        ".appledesktop", ".appledouble", "@eadir", ".grab", "extras", "samples", "trailers"
    };
    private static readonly HashSet<string> VideoExtensions = MediaFileExtensions.Extensions;
    private readonly IMovieRootFolderService _roots;
    private readonly IMovieService _movies;
    private readonly Logger _logger;
    private readonly IMovieRepository _repository;

    public MovieFolderAuditService(IMovieRootFolderService roots, IMovieService movies, IMovieRepository repository, Logger logger)
    {
        _roots = roots;
        _movies = movies;
        _repository = repository;
        _logger = logger;
    }

    public List<MovieFolderAuditRoot> Roots()
    {
        return _roots.GetPaths().Select(pair => new MovieFolderAuditRoot(pair.Key, pair.Value))
            .OrderBy(root => root.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool Linked(FileSystemInfo item) =>
        (item.Attributes & FileAttributes.ReparsePoint) != 0 || item.LinkTarget != null;

    private static bool SafeName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 240 &&
        name == name.Trim() && !name.EndsWith('.') && name != "." && name != ".." &&
        !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)) &&
        !Regex.IsMatch(name, @"^(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase);

    private static string FullPath(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    // Deliberately case-insensitive even on Linux: SMB and Windows can
    // treat case variants as the same path. Never permit overlapping roots.
    private static bool ContainsPath(string parent, string child)
    {
        parent = FullPath(parent);
        child = FullPath(child);
        return string.Equals(parent, child, StringComparison.OrdinalIgnoreCase) ||
            child.StartsWith(Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
    }

    private static bool Overlaps(string first, string second) =>
        ContainsPath(first, second) || ContainsPath(second, first);

    private static DirectoryInfo CheckedRoot(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            throw new InvalidOperationException("The Movie root must be an absolute path.");
        }

        var root = new DirectoryInfo(FullPath(path));
        for (var item = root; item != null; item = item.Parent)
        {
            if (!item.Exists || Linked(item))
            {
                throw new InvalidOperationException("The Movie root is unavailable or passes through a linked directory.");
            }
        }

        return root;
    }

    private DirectoryInfo GetRoot(int rootId, IReadOnlyDictionary<int, string> roots)
    {
        if (!roots.TryGetValue(rootId, out var path))
        {
            throw new InvalidOperationException("Select a configured Movie root folder.");
        }

        return CheckedRoot(path);
    }

    private static bool SamePath(string first, string second) =>
        string.Equals(FullPath(first), FullPath(second), StringComparison.OrdinalIgnoreCase);

    private static Movie ExactOwner(string path, int rootId, List<Movie> movies, out bool ambiguous)
    {
        var owners = movies.Where(movie => !string.IsNullOrWhiteSpace(movie.Path) && Overlaps(path, movie.Path)).ToList();
        ambiguous = owners.Count > 1 || (owners.Count == 1 &&
            (!SamePath(owners[0].Path, path) || (owners[0].RootFolderId != 0 && owners[0].RootFolderId != rootId) || owners[0].Id <= 0));
        return !ambiguous && owners.Count == 1 ? owners[0] : null;
    }

    private static bool ProtectedDestination(string path, int rootId, IReadOnlyDictionary<int, string> roots, List<Movie> movies) =>
        roots.Any(pair => pair.Key != rootId && Overlaps(path, pair.Value)) ||
        movies.Any(movie => !string.IsNullOrWhiteSpace(movie.Path) && Overlaps(path, movie.Path));

    // Accept explicit final years and a known technical release suffix.
    // A number within a real title (e.g. "2001 A Space Odyssey") is not
    // interpreted as a date; missing/unclear dates stay unknown.
    private static (string Title, int? Year) ParseName(string name)
    {
        foreach (var match in YearPattern.Matches(name).Cast<Match>().Reverse())
        {
            var year = int.Parse(match.Groups["year"].Value, CultureInfo.InvariantCulture);
            if (year > DateTime.UtcNow.Year + 2 || match.Index == 0)
            {
                continue;
            }

            var tail = name.Substring(match.Index + match.Length).Trim(' ', '.', '_', '-', ')', ']', '[', '(');
            if (tail.Length != 0 && !KnownReleaseSuffix.IsMatch(tail))
            {
                continue;
            }

            var title = DisplayName(name.Substring(0, match.Index));
            var withoutEdition = Regex.Replace(title, @"\s+(?:director[’\x27]?s?[ ._-]+cut|extended[ ._-]+cut|theatrical[ ._-]+cut|unrated[ ._-]+edition|remastered)$", string.Empty, RegexOptions.IgnoreCase).Trim();
            if (WordKey(withoutEdition).Length > 0)
            {
                title = withoutEdition;
            }

            if (WordKey(title).Length > 0)
            {
                return (title, year);
            }
        }

        return (DisplayName(name), null);
    }

    private static string DisplayName(string title) =>
        Regex.Replace(title.Replace('.', ' ').Replace('_', ' '), @"\s+", " ").Trim(' ', '-', '_', '(', '[');

    private static string WordKey(string title)
    {
        var text = title.Normalize(NormalizationForm.FormKD).Replace("&", " and ");
        text = string.Concat(text.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .Replace("'", "").Replace("’", "");
        return string.Join(" ", WordPattern.Matches(text).Select(match => match.Value)).ToLowerInvariant();
    }

    private static bool IsExtra(string name) =>
        Regex.IsMatch(
            Path.GetFileNameWithoutExtension(name),
            @"^(?:sample|trailer|featurette)$|(?:[ ._\-])(?:sample|trailer|featurette)$",
            RegexOptions.IgnoreCase);

    private static string Fingerprint(int rootId, string rootPath, string folder, string target, Movie owner, IEnumerable<FileSystemInfo> items)
    {
        var evidence = items.OrderBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => new { item.Name, item.Attributes, item.LastWriteTimeUtc, Length = item is FileInfo file ? file.Length : 0 });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new { rootId, rootPath, folder, target, ownerId = owner?.Id, ownerPath = owner?.Path, ownerRootId = owner?.RootFolderId, evidence }))));
    }

    private static MovieFolderAuditRow Inspect(int rootId, DirectoryInfo root, DirectoryInfo folder, IReadOnlyDictionary<int, string> roots, List<Movie> movies, HashSet<string> occupied)
    {
        MovieFolderAuditRow Review(string reason, List<MovieFolderAuditFile> files = null) =>
            new() { Folder = folder.Name, Status = "review", Reason = reason, Files = files ?? new() };

        if (Linked(folder))
        {
            return Review("Linked folder — inspect manually.");
        }

        var owner = ExactOwner(folder.FullName, rootId, movies, out var ambiguous);
        if (ambiguous || roots.Any(pair => pair.Key != rootId && Overlaps(folder.FullName, pair.Value)))
        {
            return new MovieFolderAuditRow { Folder = folder.Name, Status = "protected", Reason = "Ambiguous Movie ownership or overlapping Movie root." };
        }

        var entries = folder.GetFileSystemInfos();
        if (entries.Any(Linked))
        {
            return Review("Contains linked files or folders — inspect manually.");
        }

        var files = entries.OfType<FileInfo>().Where(file => VideoExtensions.Contains(file.Extension) && !IsExtra(file.Name))
            .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var observations = files.Select(file =>
        {
            var parsed = ParseName(Path.GetFileNameWithoutExtension(file.Name));
            return new MovieFolderAuditFile(file.Name, parsed.Title, parsed.Year);
        }).ToList();

        // No recursion: a nested release/disc/extra folder may contain a
        // different production. Do not infer identity from one chosen file.
        if (entries.Any(item => item is DirectoryInfo))
        {
            return Review("Contains subfolders — inspect manually.", observations);
        }

        if (files.Count == 0 || files.Any(file => MediaFileExtensions.DiskExtensions.Contains(file.Extension) ||
            MediaFileExtensions.StreamingExtensions.Contains(file.Extension)))
        {
            return Review("No supported direct movie filename evidence.", observations);
        }

        if (observations.Any(file => !file.Year.HasValue || WordKey(file.Title).Length == 0))
        {
            return Review("A video filename has no clear release year — inspect manually.", observations);
        }

        var candidate = observations[0];
        if (observations.Any(file => WordKey(file.Title) != WordKey(candidate.Title) || file.Year != candidate.Year))
        {
            return Review("Video filenames disagree on title or release year.", observations);
        }

        var current = ParseName(folder.Name);
        var titleMismatch = WordKey(current.Title) != WordKey(candidate.Title);
        var yearMismatch = current.Year.HasValue && current.Year != candidate.Year;
        if (!titleMismatch && !yearMismatch)
        {
            return new MovieFolderAuditRow { Folder = folder.Name, Status = "match", Reason = "Filename agrees with the folder.", Files = observations };
        }

        var target = $"{candidate.Title} ({candidate.Year})";
        var reason = titleMismatch && yearMismatch ? "Title and year differ." : titleMismatch ? "Title differs." : "Release year differs.";
        if (!SafeName(folder.Name) || !SafeName(target) || ProtectedDestination(Path.Combine(root.FullName, target), rootId, roots, movies) ||
            occupied.Contains(target))
        {
            return Review(reason + " Destination is invalid, occupied or protected.", observations);
        }

        return new MovieFolderAuditRow
        {
            Folder = folder.Name,
            Status = "mismatch",
            Reason = reason,
            Files = observations,
            SuggestedFolder = target,
            ImportedMovieId = owner?.Id,
            ImportedMovieTitle = owner?.Title,
            Token = Fingerprint(rootId, root.FullName, folder.Name, target, owner, entries)
        };
    }

    public MovieFolderAuditResult Scan(int rootId, CancellationToken cancellationToken)
    {
        var roots = _roots.GetPaths();
        var root = GetRoot(rootId, roots);
        var movies = _movies.GetAllMovies();
        var result = new MovieFolderAuditResult();
        var entries = root.GetFileSystemInfos();
        var occupied = entries.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in entries.OfType<DirectoryInfo>().OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SpecialFolders.Contains(folder.Name) || folder.Name.StartsWith('.'))
            {
                continue;
            }

            result.Scanned++;
            MovieFolderAuditRow row;
            try
            {
                row = Inspect(rootId, root, folder, roots, movies, occupied);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                row = new MovieFolderAuditRow { Folder = folder.Name, Status = "review", Reason = "Folder could not be read — inspect manually." };
            }

            if (row.Status == "match")
            {
                result.Matched++;
            }
            else if (row.Status == "protected")
            {
                result.Protected++;
                result.Rows.Add(row);
            }
            else
            {
                result.Rows.Add(row);
            }
        }

        return result;
    }

    // Linux rename(2) may replace an existing empty directory in a race.
    // Require the native no-replace operation; fail closed on unsupported
    // filesystems. Windows Directory.Move has no replacement semantics.
    [DllImport("libc", EntryPoint = "renameat2", SetLastError = true)]
    private static extern int RenameAt2(
        int oldDirFd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldPath,
        int newDirFd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string newPath,
        uint flags);

    private static void RenameWithoutOverwrite(string source, string destination)
    {
        if (OperatingSystem.IsLinux())
        {
            try
            {
                const int currentDirectory = -100;
                const uint noReplace = 1;
                if (RenameAt2(currentDirectory, source, currentDirectory, destination, noReplace) != 0)
                {
                    throw new IOException("The filesystem refused the no-overwrite folder rename.");
                }
            }
            catch (EntryPointNotFoundException)
            {
                throw new IOException("The filesystem platform cannot guarantee a no-overwrite folder rename.");
            }

            return;
        }

        if (OperatingSystem.IsWindows())
        {
            Directory.Move(source, destination);
            return;
        }

        throw new IOException("Safe folder rename is unavailable on this platform.");
    }

    private static void ValidateRename(MovieFolderRenameItem item)
    {
        if (item == null || !SafeName(item.Folder) || string.IsNullOrEmpty(item.Token) || item.Token.Length != 64)
        {
            throw new InvalidOperationException("Invalid folder or scan evidence. Scan again.");
        }
    }

    private sealed class RenameInventory
    {
        public IReadOnlyDictionary<int, string> Roots { get; init; }
        public DirectoryInfo Root { get; init; }
        public List<Movie> Movies { get; init; }
        public Dictionary<string, DirectoryInfo> Folders { get; init; }
        public HashSet<string> Occupied { get; init; }
    }

    private RenameInventory LoadRenameInventory(int rootId)
    {
        var roots = _roots.GetPaths();
        var root = GetRoot(rootId, roots);
        var entries = root.GetFileSystemInfos();
        return new RenameInventory
        {
            Roots = roots,
            Root = root,
            Movies = _movies.GetAllMovies(),
            Folders = entries.OfType<DirectoryInfo>().ToDictionary(item => item.Name, StringComparer.Ordinal),
            Occupied = entries.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
        };
    }

    private string RenameOne(int rootId, MovieFolderRenameItem item, RenameInventory inventory)
    {
        var root = inventory.Root;
        var folder = item.Folder;
        if (!inventory.Folders.TryGetValue(folder, out var source) ||
            SpecialFolders.Contains(folder) || folder.StartsWith('.'))
        {
            throw new InvalidOperationException("The folder no longer exists. Scan again.");
        }

        source.Refresh();
        if (!source.Exists || Linked(source))
        {
            throw new InvalidOperationException("The source folder changed. Scan again.");
        }

        var row = Inspect(rootId, root, source, inventory.Roots, inventory.Movies, inventory.Occupied);
        if (row.Status != "mismatch" || row.Token != item.Token || !SafeName(row.SuggestedFolder))
        {
            throw new InvalidOperationException("The evidence or destination changed. Scan again; nothing was renamed.");
        }

        var destination = Path.Combine(root.FullName, row.SuggestedFolder);
        var owner = ExactOwner(source.FullName, rootId, inventory.Movies, out var ambiguous);
        if (ambiguous || owner?.Id != row.ImportedMovieId)
        {
            throw new InvalidOperationException("The folder ownership changed. Scan again.");
        }

        // The repository checks the latest roots, ownership and tracked
        // files transactionally on EVERY rename. The batch snapshot is
        // only an inspection optimization, never write authorization.
        _repository.RenameAuditedFolder(
            owner,
            rootId,
            root.FullName,
            source.FullName,
            destination,
            () =>
            {
                var checkedRoot = CheckedRoot(root.FullName);
                source.Refresh();
                if (!source.Exists || Linked(source) ||
                    !string.Equals(checkedRoot.FullName, root.FullName, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("The folder evidence changed. Scan again.");
                }

                // Check the actual current destination, including
                // case variants created outside this batch. Never replace
                // a target even when it appears after this check.
                if (checkedRoot.EnumerateFileSystemInfos(row.SuggestedFolder, new EnumerationOptions
                    {
                        MatchCasing = MatchCasing.CaseInsensitive,
                        MatchType = MatchType.Simple,
                        AttributesToSkip = 0,
                        IgnoreInaccessible = false
                    }).Any())
                {
                    throw new InvalidOperationException("The destination is occupied. Scan again.");
                }

                var entries = source.GetFileSystemInfos();
                if (entries.Any(Linked) ||
                    row.Token != Fingerprint(rootId, root.FullName, source.Name, row.SuggestedFolder, owner, entries))
                {
                    throw new InvalidOperationException("The folder evidence changed. Scan again.");
                }

                RenameWithoutOverwrite(source.FullName, destination);
            },
            () => RenameWithoutOverwrite(destination, source.FullName));

        inventory.Folders.Remove(folder);
        inventory.Folders.Add(row.SuggestedFolder, new DirectoryInfo(destination));
        inventory.Occupied.Remove(folder);
        inventory.Occupied.Add(row.SuggestedFolder);
        if (owner != null)
        {
            owner.Path = destination;
        }

        _logger.Info("Explicit Movie folder correction: {0} -> {1}", source.FullName, destination);
        return row.SuggestedFolder;
    }

    public string Rename(int rootId, string folder, string token)
    {
        var item = new MovieFolderRenameItem(folder, token);
        ValidateRename(item);
        lock (MovieFolderPathGate.Sync)
        {
            return RenameOne(rootId, item, LoadRenameInventory(rootId));
        }
    }

    public void RenameBatch(int rootId, List<MovieFolderRenameItem> items, Action<MovieFolderRenameProgress> progress, CancellationToken cancellationToken)
    {
        if (items == null || items.Count is < 1 or > 5000 || progress == null)
        {
            throw new InvalidOperationException("Select a bounded batch of reviewed folder corrections.");
        }

        foreach (var item in items)
        {
            ValidateRename(item);
        }

        if (items.Select(item => item.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count() != items.Count)
        {
            throw new InvalidOperationException("A folder occurs more than once in the batch. Scan again.");
        }

        lock (MovieFolderPathGate.Sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var inventory = LoadRenameInventory(rootId);
            var completed = 0;
            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress(new MovieFolderRenameProgress(completed, items.Count, item.Folder, null, "renaming", null));
                string destination;
                try
                {
                    destination = RenameOne(rootId, item, inventory);
                }
                catch (InvalidOperationException ex)
                {
                    progress(new MovieFolderRenameProgress(completed, items.Count, item.Folder, null, "stopped", ex.Message));
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    progress(new MovieFolderRenameProgress(completed, items.Count, item.Folder, null, "stopped", "The folder could not be safely renamed. Check permissions and scan again."));
                    return;
                }

                completed++;
                progress(new MovieFolderRenameProgress(completed, items.Count, item.Folder, destination, "renamed", null));
            }

            progress(new MovieFolderRenameProgress(completed, items.Count, null, null, "complete", null));
        }
    }
}
