using System.Text;
using System.Text.Json;

namespace NVAN.A320.Sdk.HardwarePlugin;

/// <summary>Type of a device setting shown to the user in Hardware.</summary>
public enum SettingType
{
    /// <summary>Free text.</summary>
    String,
    /// <summary>A number (optional min / max).</summary>
    Number,
    /// <summary>A check box.</summary>
    Bool,
    /// <summary>One of <see cref="SettingInfo.Choices"/>.</summary>
    Choice,
}

/// <summary>One setting of a device type, edited by the user in Hardware and passed to the device when it opens.</summary>
public sealed record SettingInfo(string Key, string Label, SettingType Type, object? Default = null, string Help = "",
    IReadOnlyList<string>? Choices = null, double? Min = null, double? Max = null);

/// <summary>Kinds of <see cref="PanelBlock"/>.</summary>
public enum PanelBlockKind
{
    /// <summary>Markdown text (<see cref="PanelBlock.Text"/>); with a <see cref="PanelBlock.Key"/> it can be changed at run
    /// time with <see cref="DeviceContext.SetText"/>.</summary>
    Markdown,
    /// <summary>An image (<see cref="PanelBlock.Source"/>: "res:&lt;name&gt;" or a data URI).</summary>
    Image,
    /// <summary>A section heading (<see cref="PanelBlock.Text"/>).</summary>
    Section,
    /// <summary>A horizontal separator.</summary>
    Separator,
    /// <summary>One of the type's settings (<see cref="PanelBlock.Key"/>), placed here.</summary>
    Setting,
    /// <summary>The remote axis named <see cref="PanelBlock.Key"/> (<see cref="DeviceContext.ReportRemoteAxis"/>), placed here.</summary>
    Axis,
}

/// <summary>One block of a device panel's free layout in Hardware (Plugin API 1.3.0; manifest "layout"). Blocks show in
/// order under the device's status; settings and remote axes no block places follow at the end. A Hardware older than
/// 1.3.0 ignores the layout and shows the panel of before (status, settings, remote axes). Create them with the static
/// methods.</summary>
public sealed record PanelBlock(PanelBlockKind Kind, string Text = "", string Key = "", string Source = "", double? Width = null, bool Themed = false)
{
    /// <summary>Markdown text: headings, emphasis, lists, links (http, https, mailto), code, quotes, tables, images
    /// ("res:&lt;name&gt;" or data URIs). With a <paramref name="key"/>, <see cref="DeviceContext.SetText"/> replaces it at
    /// run time.</summary>
    public static PanelBlock Markdown(string text, string key = "") => new(PanelBlockKind.Markdown, text, key);

    /// <summary>An image: <paramref name="source"/> is "res:&lt;name&gt;" (one of <see cref="PluginInfo.Resources"/>) or a
    /// data URI ("data:image/png;base64,..."); PNG or SVG. <paramref name="width"/>: maximum width in pixels;
    /// <paramref name="themed"/>: a monochrome SVG drawn in the theme's text color.</summary>
    public static PanelBlock Image(string source, double? width = null, bool themed = false, string alt = "") =>
        new(PanelBlockKind.Image, alt, Source: source, Width: width, Themed: themed);

    /// <summary>A section heading.</summary>
    public static PanelBlock Section(string title) => new(PanelBlockKind.Section, title);

    /// <summary>A separator line.</summary>
    public static PanelBlock Separator() => new(PanelBlockKind.Separator);

    /// <summary>The setting <paramref name="key"/> of this device type, placed here.</summary>
    public static PanelBlock Setting(string key) => new(PanelBlockKind.Setting, Key: key);

    /// <summary>The remote axis <paramref name="name"/> (as reported with <see cref="DeviceContext.ReportRemoteAxis"/>),
    /// placed here.</summary>
    public static PanelBlock Axis(string name) => new(PanelBlockKind.Axis, Key: name);
}

/// <summary>The plugin's presentation on its card in Hardware's Plugins tab (Plugin API 1.3.0; manifest "info").</summary>
/// <param name="Markdown">A long description (Markdown).</param>
/// <param name="Website">The plugin's website (http or https), or "".</param>
/// <param name="Support">Where users get support (http, https or mailto:), or "".</param>
/// <param name="Logo">The logo: "res:&lt;name&gt;" or a data URI, or "".</param>
public sealed record PluginDetails(string Markdown = "", string Website = "", string Support = "", string Logo = "");

/// <summary>A kind of device the plugin adds to Hardware's "Add device" list.</summary>
public sealed class DeviceTypeInfo(string id, string name, string description = "")
{
    /// <summary>Stable id (A-Z a-z 0-9 . _ -, up to 64 characters): stored in the user's configuration.</summary>
    public string Id { get; } = id;

    /// <summary>Name shown to the user.</summary>
    public string Name { get; } = name;

    /// <summary>One line shown to the user.</summary>
    public string Description { get; } = description;

    /// <summary>Devices of this type have their own configuration window: Hardware shows a "Config…" button that calls
    /// <see cref="HardwareDevice.OpenConfig"/> (manifest <c>"hasConfig": true</c>).</summary>
    public bool HasConfig { get; init; }

    /// <summary>Settings, in display order.</summary>
    public List<SettingInfo> Settings { get; } = new();

    /// <summary>Adds a setting.</summary>
    public DeviceTypeInfo AddSetting(SettingInfo setting)
    {
        Settings.Add(setting);
        return this;
    }

    /// <summary>The device panel's blocks (Plugin API 1.3.0), in order; empty = Hardware's default panel.</summary>
    public List<PanelBlock> Layout { get; } = new();

    /// <summary>Adds a block to <see cref="Layout"/>.</summary>
    public DeviceTypeInfo AddBlock(PanelBlock block)
    {
        Layout.Add(block);
        return this;
    }
}

/// <summary>Who the plugin is and the device types it adds (the manifest of the C ABI).</summary>
public sealed class PluginInfo(string id, string name, string version)
{
    /// <summary>Unique id, reverse-domain style recommended ("com.example.panels"): A-Z a-z 0-9 . _ -, up to 64 characters.</summary>
    public string Id { get; } = id;

    /// <summary>Name shown to the user.</summary>
    public string Name { get; } = name;

    /// <summary>Plugin version shown to the user (free text, e.g. "1.2.0").</summary>
    public string Version { get; } = version;

    /// <summary>Who made it.</summary>
    public string Vendor { get; init; } = "";

    /// <summary>One or two sentences shown to the user.</summary>
    public string Description { get; init; } = "";

    /// <summary>How often <see cref="HardwareDevice.Update"/> runs, 1..1000 ms (default 10).</summary>
    public int UpdateIntervalMs { get; init; } = 10;

    /// <summary>The oldest Plugin API ("x.y.z") the plugin needs (README "Compatibility"); default "1.0.0".</summary>
    public string MinPluginApi { get; init; } = "1.0.0";

    /// <summary>Optional Plugin API the plugin no longer works with (excluded), only after a drastic (MAJOR) change.</summary>
    public string? MaxPluginApi { get; init; }

    /// <summary>The device types.</summary>
    public List<DeviceTypeInfo> DeviceTypes { get; } = new();

    /// <summary>The plugin card's long description, links and logo (Plugin API 1.3.0), or null.</summary>
    public PluginDetails? Details { get; init; }

    /// <summary>Named resources (Plugin API 1.3.0): images (PNG, SVG) the layout, <see cref="Details"/> and
    /// <see cref="DeviceContext.SetText"/> texts refer to as "res:&lt;name&gt;" (1..128 of A-Z a-z 0-9 . _ - /; up to 3 MB
    /// each, 16 MB in all). Typically embedded in the library (EmbeddedResource) and read at start.</summary>
    public Dictionary<string, byte[]> Resources { get; } = new(StringComparer.Ordinal);

    /// <summary>The manifest JSON (see include/nvan_hardware_plugin.h).</summary>
    public string ToJson()
    {
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("id", Id);
            w.WriteString("name", Name);
            w.WriteString("version", Version);
            if (Vendor.Length > 0) w.WriteString("vendor", Vendor);
            if (Description.Length > 0) w.WriteString("description", Description);
            w.WriteNumber("updateIntervalMs", UpdateIntervalMs);
            w.WriteString("minPluginApi", MinPluginApi);
            if (MaxPluginApi is { Length: > 0 }) w.WriteString("maxPluginApi", MaxPluginApi);
            w.WriteStartArray("deviceTypes");
            foreach (var type in DeviceTypes)
            {
                w.WriteStartObject();
                w.WriteString("id", type.Id);
                w.WriteString("name", type.Name);
                if (type.Description.Length > 0) w.WriteString("description", type.Description);
                if (type.HasConfig) w.WriteBoolean("hasConfig", true);
                w.WriteStartArray("settings");
                foreach (var s in type.Settings) WriteSetting(w, s);
                w.WriteEndArray();
                if (type.Layout.Count > 0)
                {
                    w.WriteStartArray("layout");
                    foreach (var b in type.Layout) WriteBlock(w, b);
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            if (Details is { } d)
            {
                w.WriteStartObject("info");
                if (d.Markdown.Length > 0) w.WriteString("markdown", d.Markdown);
                if (d.Website.Length > 0) w.WriteString("website", d.Website);
                if (d.Support.Length > 0) w.WriteString("support", d.Support);
                if (d.Logo.Length > 0) w.WriteString("logo", d.Logo);
                w.WriteEndObject();
            }
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static void WriteBlock(Utf8JsonWriter w, PanelBlock b)
    {
        w.WriteStartObject();
        switch (b.Kind)
        {
            case PanelBlockKind.Markdown:
                w.WriteString("type", "markdown");
                w.WriteString("text", b.Text);
                if (b.Key.Length > 0) w.WriteString("key", b.Key);
                break;
            case PanelBlockKind.Image:
                w.WriteString("type", "image");
                w.WriteString("src", b.Source);
                if (b.Width is { } width) w.WriteNumber("width", width);
                if (b.Themed) w.WriteBoolean("themed", true);
                if (b.Text.Length > 0) w.WriteString("alt", b.Text);
                break;
            case PanelBlockKind.Section:
                w.WriteString("type", "section");
                w.WriteString("title", b.Text);
                break;
            case PanelBlockKind.Separator:
                w.WriteString("type", "separator");
                break;
            case PanelBlockKind.Setting:
                w.WriteString("type", "setting");
                w.WriteString("key", b.Key);
                break;
            case PanelBlockKind.Axis:
                w.WriteString("type", "axis");
                w.WriteString("name", b.Key);
                break;
        }
        w.WriteEndObject();
    }

    private static void WriteSetting(Utf8JsonWriter w, SettingInfo s)
    {
        w.WriteStartObject();
        w.WriteString("key", s.Key);
        w.WriteString("label", s.Label);
        w.WriteString("type", s.Type.ToString().ToLowerInvariant());
        if (s.Help.Length > 0) w.WriteString("help", s.Help);
        switch (s.Default)
        {
            case string text: w.WriteString("default", text); break;
            case bool flag: w.WriteBoolean("default", flag); break;
            case double number: w.WriteNumber("default", number); break;
            case int number: w.WriteNumber("default", number); break;
            case float number: w.WriteNumber("default", number); break;
        }
        if (s.Choices is { Count: > 0 } choices)
        {
            w.WriteStartArray("choices");
            foreach (var c in choices) w.WriteStringValue(c);
            w.WriteEndArray();
        }
        if (s.Min is { } min) w.WriteNumber("min", min);
        if (s.Max is { } max) w.WriteNumber("max", max);
        w.WriteEndObject();
    }
}
