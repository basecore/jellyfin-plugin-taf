using MediaBrowser.Controller;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Taf;

public sealed class ImportTask(IServerApplicationPaths paths, ILogger<ImportTask> logger) : IScheduledTask
{
    private enum Result { Imported, CoverAdded, Skipped }

    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public string Name => "Import local TAF audiobooks";
    public string Description => "Optional extraction of TAF audio and the streaming test stub. Does nothing unless enabled in the plugin settings.";
    public string Category => "TAF Importer";
    public string Key => "LocalTafImport";

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin configuration unavailable.");
        var config = plugin.Configuration;
        var output = string.IsNullOrWhiteSpace(config.OutputDirectory)
            ? Path.Combine(paths.DataPath, "taf-audiobooks")
            : Normalize(config.OutputDirectory);
        output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        Directory.CreateDirectory(output);
        RequirePlainDirectory(output);
        if (config.LastOutputDirectory != output)
        {
            config.LastOutputDirectory = output;
            plugin.UpdateConfiguration(config);
        }

        logger.LogInformation("TAF output folder: {Output}", output);
        if (!string.IsNullOrWhiteSpace(config.TestFile))
            await WriteStreamingTest(plugin, config, output, cancellationToken);

        if (!config.EnableExtraction)
        {
            logger.LogInformation("TAF extraction is disabled in the plugin settings.");
            progress.Report(100);
            return;
        }

        var roots = ResolveRoots(config, output);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            MatchCasing = MatchCasing.CaseInsensitive
        };
        var work = new List<(string File, string Root, string Prefix)>();
        foreach (var (root, prefix) in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var file in Directory.EnumerateFiles(root, "*.taf", options))
            {
                if (!Contains(output, file)) work.Add((file, root, prefix));
            }
        }

        int imported = 0, covers = 0, skipped = 0, failed = 0;
        for (int i = 0; i < work.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (file, root, prefix) = work[i];
            try
            {
                switch (await ImportOne(file, root, prefix, output, cancellationToken))
                {
                    case Result.Imported: imported++; break;
                    case Result.CoverAdded: covers++; break;
                    default: skipped++; break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
                logger.LogWarning(ex, "TAF could not be imported: {File}", file);
            }
            progress.Report(100.0 * (i + 1) / work.Count);
        }

        logger.LogInformation(
            "TAF import: {Found} found, {Imported} imported, {Covers} covers added, {Skipped} unchanged, {Failed} failed",
            work.Count, imported, covers, skipped, failed);
        progress.Report(100);
    }

    private async Task WriteStreamingTest(Plugin plugin, TafConfiguration config, string output, CancellationToken ct)
    {
        var query = config.TestFile.Trim().Trim('"', '\'');
        logger.LogInformation("TAF test file setting: {Query}", query);
        var file = FindTestFile(query, ct);
        logger.LogInformation("TAF test file found: {File}", file);
        if (string.IsNullOrWhiteSpace(config.ServerUrl))
            throw new InvalidOperationException("The server URL is empty.");
        if (string.IsNullOrEmpty(config.Secret))
        {
            config.Secret = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            plugin.UpdateConfiguration(config);
        }

        var name = Path.GetFileNameWithoutExtension(file);
        var folder = Path.Combine(output, "streaming-test", name);
        Directory.CreateDirectory(folder);
        var stub = Path.Combine(folder, name + ".strm");
        await File.WriteAllTextAsync(stub, TafLinks.BuildUrl(config.ServerUrl, file, config.Secret), ct);
        var cover = Path.Combine(folder, "cover.png");
        if (!File.Exists(cover)) await TryCopyCover(Path.GetDirectoryName(file)!, name, cover, ct);
        logger.LogInformation("TAF streaming test stub written: {Stub}", stub);
    }

    private string FindTestFile(string query, CancellationToken ct)
    {
        if (Path.IsPathFullyQualified(query) && query.EndsWith(".taf", StringComparison.OrdinalIgnoreCase) && File.Exists(query))
            return Path.GetFullPath(query);

        var leaf = query.Replace('\\', '/').Split('/').Last();
        var needle = leaf.EndsWith(".taf", StringComparison.OrdinalIgnoreCase) ? leaf[..^4] : leaf;
        if (needle.Length < 3)
            throw new InvalidOperationException($"Test file '{query}' was not found and is too short to search for.");

        var roots = LibraryRoots().Distinct(StringComparer.Ordinal).ToList();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            MatchCasing = MatchCasing.CaseInsensitive
        };
        var matches = new List<string>();
        foreach (var root in roots)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var candidate in Directory.EnumerateFiles(root, "*.taf", options))
            {
                if (Path.GetFileNameWithoutExtension(candidate).Contains(needle, StringComparison.OrdinalIgnoreCase) && !matches.Contains(candidate))
                    matches.Add(candidate);
                if (matches.Count > 5) break;
            }
            if (matches.Count > 5) break;
        }

        var exact = matches.Where(m => Path.GetFileNameWithoutExtension(m).Equals(needle, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count == 1) return exact[0];
        if (matches.Count == 1) return matches[0];
        if (matches.Count == 0)
            throw new InvalidOperationException(
                $"No .taf file matching '{needle}' found in {roots.Count} library folders: {string.Join(", ", roots)}");
        throw new InvalidOperationException(
            $"Several .taf files match '{needle}', use a more specific name: {string.Join(" | ", matches.Take(5))}");
    }

    private List<(string Root, string Prefix)> ResolveRoots(TafConfiguration config, string output)
    {
        if (!string.IsNullOrWhiteSpace(config.SourceDirectory))
        {
            var source = Normalize(config.SourceDirectory);
            if (Contains(source, output) || Contains(output, source))
                throw new InvalidOperationException("Source and output must be separate, non-nested directories.");
            RequirePlainDirectory(source);
            return [(source, string.Empty)];
        }

        var found = LibraryRoots()
            .Where(root => !Contains(output, root))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return found
            .Where(root => !found.Any(other => other != root && Contains(other, root)))
            .Select(root => (root, Path.GetFileName(root) is { Length: > 0 } leaf ? leaf : "root"))
            .ToList();
    }

    private IEnumerable<string> LibraryRoots()
    {
        var views = paths.DefaultUserViewsPath;
        if (!Directory.Exists(views)) yield break;
        foreach (var link in Directory.EnumerateFiles(views, "*.mblink", SearchOption.AllDirectories))
        {
            string target;
            try
            {
                target = File.ReadAllText(link).Trim();
            }
            catch (IOException)
            {
                continue;
            }
            if (Path.IsPathFullyQualified(target) && Directory.Exists(target))
                yield return Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        }
    }

    private static string Normalize(string path) => Path.IsPathFullyQualified(path)
        ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))
        : throw new InvalidOperationException("Configure absolute paths only.");

    private static bool Contains(string root, string path) =>
        path.Equals(root, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void RequirePlainDirectory(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"Expected a non-symlink directory: {path}");
    }

    private static async Task<Result> ImportOne(string file, string root, string prefix, string output, CancellationToken ct)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        if (name.Length == 0 || name.StartsWith('.'))
            throw new IOException("Empty or hidden title stem.");
        var origin = Path.GetDirectoryName(file)!;
        var segments = Path.GetRelativePath(root, origin)
            .Split(Path.DirectorySeparatorChar)
            .Where(segment => segment.Length > 0 && segment != ".")
            .ToList();
        if (prefix.Length > 0) segments.Insert(0, prefix);
        var parent = output;
        foreach (var segment in segments)
        {
            parent = Path.Combine(parent, segment);
            Directory.CreateDirectory(parent);
            RequirePlainDirectory(parent);
        }

        var destination = Path.Combine(parent, name);
        if (Directory.Exists(destination))
        {
            var existingCover = Path.Combine(destination, "cover.png");
            if (!File.Exists(existingCover) && await TryCopyCover(origin, name, existingCover, ct))
                return Result.CoverAdded;
            return Result.Skipped;
        }

        var stage = Path.Combine(parent, ".taf-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            await using var input = File.OpenRead(file);
            input.Position = 4096;
            var page = new byte[27];
            await input.ReadExactlyAsync(page, ct);
            if (!page.AsSpan(0, 4).SequenceEqual("OggS"u8) || page[4] != 0 || page[26] == 0)
                throw new IOException("No supported Ogg page at byte 4096.");
            input.Position += page[26];
            var opus = new byte[8];
            await input.ReadExactlyAsync(opus, ct);
            if (!opus.AsSpan().SequenceEqual("OpusHead"u8)) throw new IOException("No Opus identification header.");
            input.Position = 4096;
            await using (var audio = new FileStream(Path.Combine(stage, name + ".ogg"), FileMode.CreateNew))
                await input.CopyToAsync(audio, ct);
            await TryCopyCover(origin, name, Path.Combine(stage, "cover.png"), ct);
            ct.ThrowIfCancellationRequested();
            Directory.Move(stage, destination);
            return Result.Imported;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    private static async Task<bool> TryCopyCover(string origin, string name, string target, CancellationToken ct)
    {
        var cover = Directory.EnumerateFiles(origin).FirstOrDefault(candidate =>
            Path.GetFileNameWithoutExtension(candidate).Equals(name, StringComparison.Ordinal) &&
            Path.GetExtension(candidate).Equals(".png", StringComparison.OrdinalIgnoreCase) &&
            (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) == 0);
        if (cover is null) return false;
        await using var image = File.OpenRead(cover);
        if (image.Length < 8) return false;
        var signature = new byte[8];
        await image.ReadExactlyAsync(signature, ct);
        if (!signature.AsSpan().SequenceEqual(PngSignature)) return false;
        image.Position = 0;
        await using var copy = new FileStream(target, FileMode.CreateNew);
        await image.CopyToAsync(copy, ct);
        return true;
    }
}
