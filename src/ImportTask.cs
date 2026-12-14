using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Taf;

public sealed class ImportTask(ILogger<ImportTask> logger) : IScheduledTask
{
    public string Name => "Import local TAF audiobooks";
    public string Description => "Extract Ogg/Opus audio and copy matching PNG covers to a separate library folder.";
    public string Category => "TAF Importer";
    public string Key => "LocalTafImport";
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration ?? throw new InvalidOperationException("Plugin configuration unavailable.");
        var source = Normalize(config.SourceDirectory);
        var output = Normalize(config.OutputDirectory);
        if (Contains(source, output) || Contains(output, source))
            throw new InvalidOperationException("Source and output must be separate, non-nested directories.");
        RequirePlainDirectory(source);
        Directory.CreateDirectory(output);
        RequirePlainDirectory(output);

        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var files = Directory.EnumerateFiles(source, "*", options)
            .Where(file => Path.GetExtension(file).Equals(".taf", StringComparison.OrdinalIgnoreCase)).ToArray();
        int imported = 0, skipped = 0, failed = 0;
        for (int i = 0; i < files.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await ImportOne(files[i], source, output, cancellationToken)) imported++;
                else skipped++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
                logger.LogWarning(ex, "TAF could not be imported: {File}", files[i]);
            }
            progress.Report(100.0 * (i + 1) / files.Length);
        }
        logger.LogInformation("TAF import: {Imported} imported, {Skipped} existing, {Failed} failed", imported, skipped, failed);
        progress.Report(100);
    }

    private static string Normalize(string path) => Path.IsPathFullyQualified(path)
        ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))
        : throw new InvalidOperationException("Configure both absolute paths before importing.");

    private static bool Contains(string root, string path) =>
        path.Equals(root, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void RequirePlainDirectory(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"Expected a non-symlink directory: {path}");
    }

    private static async Task<bool> ImportOne(string file, string source, string output, CancellationToken ct)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        if (name is "" or "." or ".." || name.StartsWith('.'))
            throw new IOException("Empty or hidden title stem.");
        var origin = Path.GetDirectoryName(file)!;
        var parent = output;
        foreach (var segment in Path.GetRelativePath(source, origin).Split(Path.DirectorySeparatorChar))
        {
            if (segment == ".") continue;
            parent = Path.Combine(parent, segment);
            Directory.CreateDirectory(parent);
            RequirePlainDirectory(parent);
        }
        var destination = Path.Combine(parent, name);
        if (Directory.Exists(destination)) return false;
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
            var cover = Directory.EnumerateFiles(origin).FirstOrDefault(candidate =>
                Path.GetFileNameWithoutExtension(candidate).Equals(name, StringComparison.Ordinal) &&
                Path.GetExtension(candidate).Equals(".png", StringComparison.OrdinalIgnoreCase) &&
                (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) == 0);
            if (cover is not null)
            {
                await using var image = File.OpenRead(cover);
                var signature = new byte[8];
                if (image.Length >= 8)
                {
                    await image.ReadExactlyAsync(signature, ct);
                    if (signature.AsSpan().SequenceEqual(new byte[] {137, 80, 78, 71, 13, 10, 26, 10}))
                    {
                        image.Position = 0;
                        await using var copy = new FileStream(Path.Combine(stage, "cover.png"), FileMode.CreateNew);
                        await image.CopyToAsync(copy, ct);
                    }
                }
            }
            ct.ThrowIfCancellationRequested();
            Directory.Move(stage, destination);
            return true;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }
}
