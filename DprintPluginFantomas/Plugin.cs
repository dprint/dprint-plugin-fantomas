using System;
using System.IO;
using Dprint.Plugins.Fantomas.Serialization;

namespace Dprint.Plugins.Fantomas;

/// <summary>
/// Handles the requests made by dprint.
/// </summary>
public class Plugin
{
    /// <summary>
    /// Extensions of the F# files the Fantomas CLI formats, except its OCaml ones (`.ml` and `.mli`).
    /// </summary>
    public static readonly string[] FileExtensions = ["fs", "fsi", "fsx"];

    private readonly Workspace _workspace = new();

    public byte[] GetPluginInfo()
    {
        return PluginJson.SerializePluginInfo(GetAssemblyVersion());
    }

    public string GetLicenseText()
    {
        using var stream =
            typeof(Plugin).Assembly.GetManifestResourceStream("Dprint.Plugins.Fantomas.LICENSE")
            ?? throw new Exception("Could not find license text.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public void RegisterConfig(uint configId, byte[] configJson)
    {
        var (globalConfig, pluginConfig) = PluginJson.DeserializeRegisterConfig(configJson);
        _workspace.SetConfig(configId, globalConfig, pluginConfig);
    }

    public void ReleaseConfig(uint configId)
    {
        _workspace.ReleaseConfig(configId);
    }

    public byte[] GetConfigDiagnostics(uint configId)
    {
        return PluginJson.SerializeDiagnostics(_workspace.GetDiagnostics(configId));
    }

    public byte[] GetResolvedConfig(uint configId)
    {
        return PluginJson.SerializeConfig(_workspace.GetFormatter(configId).Config.ToDictionary());
    }

    public byte[] GetFileMatchingInfo()
    {
        return PluginJson.SerializeFileMatchingInfo(FileExtensions);
    }

    public byte[] CheckConfigUpdates()
    {
        return """{"kind":"ok","data":[]}"""u8.ToArray();
    }

    /// <summary>
    /// Formats the file returning the formatted bytes or null when there was no change.
    /// </summary>
    public byte[]? Format(
        uint configId,
        string filePath,
        byte[] fileBytes,
        (int Start, int End)? byteRange,
        byte[]? overrideConfigJson
    )
    {
        var overrideConfig = overrideConfigJson is null
            ? null
            : PluginJson.DeserializeConfig(overrideConfigJson);
        var formatter = _workspace.GetFormatter(configId, overrideConfig);
        return formatter.Format(filePath, fileBytes, byteRange);
    }

    private static string GetAssemblyVersion()
    {
        var version =
            typeof(Plugin).Assembly.GetName().Version
            ?? throw new Exception("Could not find assembly version.");
        return $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
