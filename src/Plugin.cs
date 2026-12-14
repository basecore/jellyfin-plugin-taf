using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Taf;

public sealed class TafConfiguration : BasePluginConfiguration
{
    public string SourceDirectory { get; set; } = string.Empty;
    public string OutputDirectory { get; set; } = string.Empty;
    public string LastOutputDirectory { get; set; } = string.Empty;
    public bool EnableExtraction { get; set; }
    public string TestFile { get; set; } = string.Empty;
    public string ServerUrl { get; set; } = "http://127.0.0.1:8096";
    public string Secret { get; set; } = string.Empty;
}

public sealed class Plugin : BasePlugin<TafConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths paths, IXmlSerializer serializer) : base(paths, serializer) => Instance = this;
    public static Plugin? Instance { get; private set; }
    public override string Name => "TAF Importer";
    public override Guid Id => Guid.Parse("3fb7aaf1-27f0-4772-a45d-b443abad4e95");
    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new() { Name = Name, EmbeddedResourcePath = "Jellyfin.Plugin.Taf.config.html" }
    ];
}
