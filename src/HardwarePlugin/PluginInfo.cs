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

/// <summary>One setting of a device type, edited by the user in Hardware and passed to the device when it opens. A change opens
/// the device again; with <paramref name="Live"/> (Plugin API 1.5.0) it comes to <see cref="DeviceContext.OnPanelEvent"/> instead
/// and the device stays open.</summary>
public sealed record SettingInfo(string Key, string Label, SettingType Type, object? Default = null, string Help = "",
    IReadOnlyList<string>? Choices = null, double? Min = null, double? Max = null, bool Live = false);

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
    /// <summary>Blocks under a title, with buttons (Plugin API 1.5.0, as every kind from here on).</summary>
    Card,
    /// <summary>Columns of blocks.</summary>
    Row,
    /// <summary>Tabs of blocks.</summary>
    Tabs,
    /// <summary>Buttons on their own.</summary>
    Buttons,
    /// <summary>On or off.</summary>
    Switch,
    /// <summary>One of several texts.</summary>
    Choice,
    /// <summary>A number within limits.</summary>
    Number,
    /// <summary>A text the user writes.</summary>
    Text,
    /// <summary>A dataref picked from the catalog.</summary>
    Dataref,
    /// <summary>A labeled live number or text.</summary>
    Value,
    /// <summary>A line with a colored dot.</summary>
    Status,
    /// <summary>Progress, or a countdown.</summary>
    Progress,
    /// <summary>A position within its range, with a target and marks.</summary>
    Gauge,
    /// <summary>A notice with a title, a text and buttons.</summary>
    Notice,
    /// <summary>The steps of a procedure.</summary>
    Steps,
    /// <summary>Rows with buttons.</summary>
    Table,
}

/// <summary>The state of an element of a device panel: its color (Plugin API 1.5.0).</summary>
public enum PanelState
{
    /// <summary>Gray.</summary>
    Off,
    /// <summary>Blue.</summary>
    Info,
    /// <summary>Green.</summary>
    Ok,
    /// <summary>Amber.</summary>
    Warning,
    /// <summary>Red.</summary>
    Fault,
}

/// <summary>The top of a <see cref="PanelBlock.Card"/> (Plugin API 1.5.0): labels, badges and buttons, up to 8 on each side, in any
/// order. In a narrow window the labels are shortened first; buttons are never cut off. A text alone is a header with one label.</summary>
public sealed record PanelHeader
{
    /// <summary>From the left, usually the card's title and a badge.</summary>
    public IReadOnlyList<PanelHeaderItem> Left { get; init; } = [];

    /// <summary>At the right end, usually buttons.</summary>
    public IReadOnlyList<PanelHeaderItem> Right { get; init; } = [];

    /// <summary>A header with one label at the left ("": empty).</summary>
    public static implicit operator PanelHeader(string label) => label.Length == 0 ? new() : new() { Left = [new PanelLabel(label)] };
}

/// <summary>What a <see cref="PanelHeader"/> holds: a <see cref="PanelLabel"/>, a <see cref="PanelBadge"/> or a <see cref="PanelButton"/>.</summary>
public abstract record PanelHeaderItem
{
    private protected PanelHeaderItem() { }
}

/// <summary>A text in a card's header: its title.</summary>
/// <param name="Text">The text.</param>
/// <param name="Id">Only to change it at run time ("text", "visible"), or "".</param>
public sealed record PanelLabel(string Text, string Id = "") : PanelHeaderItem;

/// <summary>A small colored text in a card's header. It shows once it has a text.</summary>
/// <param name="Id">Its id, to set its "text", "state" and "visible".</param>
public sealed record PanelBadge(string Id) : PanelHeaderItem;

/// <summary>A button of a device panel (Plugin API 1.5.0): in a card or its header, a notice, the rows of a table or
/// <see cref="PanelBlock.Buttons"/>. Create it with the static methods.</summary>
/// <param name="Id">Its id in <see cref="PanelEvent.Id"/> and <see cref="DeviceContext.Set(string, string, double)"/>.</param>
/// <param name="Text">What it says: what happens when it is pressed.</param>
/// <param name="Style">"" normal, "primary" or "danger".</param>
/// <param name="Hold">It acts while it is held: an event when it goes down (1) and one when it comes up (0).</param>
/// <param name="Confirm">A question asked first, or "".</param>
public sealed record PanelButton(string Id, string Text, string Style = "", bool Hold = false, string Confirm = "") : PanelHeaderItem
{
    /// <summary>A normal button.</summary>
    public static PanelButton Normal(string id, string text, bool hold = false, string confirm = "") => new(id, text, "", hold, confirm);

    /// <summary>The one most people should press.</summary>
    public static PanelButton Primary(string id, string text, string confirm = "") => new(id, text, "primary", false, confirm);

    /// <summary>Red: it stops something or something is lost. Its press goes ahead of every other event and is never dropped.</summary>
    public static PanelButton Danger(string id, string text, string confirm = "") => new(id, text, "danger", false, confirm);
}

/// <summary>A mark of a <see cref="PanelBlock.Gauge"/>, or of an axis of the plugin's own (<see cref="PanelBlock.Axis"/>).</summary>
public sealed record PanelMark(double Value, string Name = "");

/// <summary>A step of <see cref="PanelBlock.Steps"/>; its text shows while it is the current one.</summary>
public sealed record PanelStep(string Title, string Text = "");

/// <summary>One tab of <see cref="PanelBlock.Tabs"/>.</summary>
public sealed record PanelTab(string Id, string Title, IReadOnlyList<PanelBlock> Blocks);

/// <summary>One row of a table (<see cref="DeviceContext.Set(string, IReadOnlyList{PanelRow})"/>); its state colors the last cell.</summary>
public sealed record PanelRow(string Id, IReadOnlyList<string> Cells, PanelState? State = null);

/// <summary>What the user did on a device's panel (<see cref="DeviceContext.OnPanelEvent"/>, Plugin API 1.5.0).</summary>
/// <param name="Id">The button, the input, the live setting's key, or the name of an axis with marks.</param>
/// <param name="Row">The row's id for a button of a table, else "".</param>
/// <param name="Number">A button: 1 (a hold button that comes up: 0); a switch 0 or 1; a number; a calibrated axis; else NaN.</param>
/// <param name="Text">The new text, choice or dataref path; a number formatted invariantly.</param>
public readonly record struct PanelEvent(string Id, string Row, double Number, string Text)
{
    /// <summary>A switch is on, a button is down.</summary>
    public bool IsOn => Number is not (0 or double.NaN);
}

/// <summary>One block of a device panel's free layout in Hardware (Plugin API 1.3.0; manifest "layout"). Blocks show in
/// order under the device's status; settings and remote axes no block places follow at the end. A Hardware older than
/// 1.3.0 ignores the layout and shows the panel of before (status, settings, remote axes); one older than 1.5.0 skips the
/// blocks added then, with what is inside them. Create them with the static methods.</summary>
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
    /// placed here, with Hardware's calibration. Plugin API 1.5.0: <paramref name="label"/> is shown instead of the name. With
    /// <paramref name="marks"/> (two or more) the axis is the plugin's own: report it with the function "", the user calibrates in
    /// Hardware where each mark is, and its value, in the marks' unit, comes to <see cref="DeviceContext.OnPanelEvent"/>.</summary>
    public static PanelBlock Axis(string name, string label = "", string unit = "", IReadOnlyList<PanelMark>? marks = null) =>
        new(PanelBlockKind.Axis, label, name) { Unit = unit, Marks = marks ?? [] };

    // ---- Plugin API 1.5.0 ------------------------------------------------------------------------------------------

    /// <summary>A card: <paramref name="blocks"/> of any kind under a <paramref name="header"/>, its title or a <see cref="PanelHeader"/>
    /// with badges and buttons too; <paramref name="text"/>: a line under it; <paramref name="buttons"/>: at the bottom, the main one last;
    /// <paramref name="id"/>: to change its "text" or hide it.</summary>
    public static PanelBlock Card(PanelHeader header, IReadOnlyList<PanelBlock> blocks, string id = "", string text = "",
        IReadOnlyList<PanelButton>? buttons = null) =>
        new(PanelBlockKind.Card, text, id) { Header = header, ButtonList = buttons ?? [], Children = [blocks] };

    /// <summary>Columns side by side; one under the other where there is no room.</summary>
    public static PanelBlock Row(params IReadOnlyList<PanelBlock>[] columns) => new(PanelBlockKind.Row) { Children = columns };

    /// <summary>Tabs. A tab's "state" shows a dot beside its title.</summary>
    public static PanelBlock Tabs(params PanelTab[] tabs) => new(PanelBlockKind.Tabs) { TabList = tabs };

    /// <summary>Buttons on their own.</summary>
    public static PanelBlock Buttons(params PanelButton[] buttons) => new(PanelBlockKind.Buttons) { ButtonList = buttons };

    /// <summary>A switch: its event has 0 or 1.</summary>
    public static PanelBlock Switch(string id, string label, bool on = false, string help = "") =>
        new(PanelBlockKind.Switch, label, id) { Help = help, Start = on ? 1 : 0 };

    /// <summary>One of <paramref name="choices"/> (they can change at run time: "choices").</summary>
    public static PanelBlock Choice(string id, string label, IReadOnlyList<string> choices, string value = "", string help = "") =>
        new(PanelBlockKind.Choice, label, id, value) { Help = help, Texts = choices };

    /// <summary>A number from <paramref name="min"/> to <paramref name="max"/>.</summary>
    public static PanelBlock Number(string id, string label, double min, double max, double step = 1, double? value = null, string unit = "", string help = "") =>
        new(PanelBlockKind.Number, label, id) { Help = help, Min = min, Max = max, Step = step, Start = value ?? min, Unit = unit };

    /// <summary>A text; its event comes with Enter or when the user leaves it.</summary>
    public static PanelBlock TextInput(string id, string label, string value = "", string help = "") => new(PanelBlockKind.Text, label, id, value) { Help = help };

    /// <summary>A dataref the user picks from the catalog; <paramref name="writable"/>: only those that can be written.</summary>
    public static PanelBlock Dataref(string id, string label, bool writable, string value = "", string help = "") =>
        new(PanelBlockKind.Dataref, label, id, value) { Help = help, Writable = writable };

    /// <summary>A live number with its unit ("value"), or a text ("text").</summary>
    public static PanelBlock Value(string id, string label, string unit = "", int decimals = 0) =>
        new(PanelBlockKind.Value, label, id) { Unit = unit, Decimals = decimals };

    /// <summary>A line with a dot: "text" and "state".</summary>
    public static PanelBlock Status(string id, string text = "", PanelState state = PanelState.Off) => new(PanelBlockKind.Status, text, id) { State = state };

    /// <summary>A bar: "value" from 0 to 1, or "seconds" for a countdown ("{s}" in the text: the seconds left).</summary>
    public static PanelBlock Progress(string id, string text = "") => new(PanelBlockKind.Progress, text, id);

    /// <summary>A position within its range: "value" and, when <paramref name="target"/> names one, "target".</summary>
    public static PanelBlock Gauge(string id, string label, double min, double max, string unit = "", int decimals = 0, string target = "",
        IReadOnlyList<PanelMark>? marks = null) =>
        new(PanelBlockKind.Gauge, label, id) { Min = min, Max = max, Unit = unit, Decimals = decimals, Target = target, Marks = marks ?? [] };

    /// <summary>A notice; hide it ("visible") when it no longer applies.</summary>
    public static PanelBlock Notice(string id, PanelState state, string title, string text = "", IReadOnlyList<PanelButton>? buttons = null) =>
        new(PanelBlockKind.Notice, text, id) { State = state, Title = title, ButtonList = buttons ?? [] };

    /// <summary>The steps of a procedure; "current" is the one the user is in (1 the first), the ones before it are done.</summary>
    public static PanelBlock Steps(string id, params PanelStep[] steps) => new(PanelBlockKind.Steps, Key: id) { StepList = steps };

    /// <summary>A table: its rows come with <see cref="DeviceContext.Set(string, IReadOnlyList{PanelRow})"/>; each has the
    /// <paramref name="rowButtons"/>, whose events carry the row's id.</summary>
    public static PanelBlock Table(string id, IReadOnlyList<string> columns, IReadOnlyList<PanelButton>? rowButtons = null) =>
        new(PanelBlockKind.Table, Key: id) { Texts = columns, ButtonList = rowButtons ?? [] };

    internal string Title { get; init; } = "";
    internal string Help { get; init; } = "";
    internal string Unit { get; init; } = "";
    internal string Target { get; init; } = "";
    internal PanelHeader Header { get; init; } = new();
    internal IReadOnlyList<PanelButton> ButtonList { get; init; } = [];
    internal IReadOnlyList<IReadOnlyList<PanelBlock>> Children { get; init; } = [];
    internal IReadOnlyList<PanelTab> TabList { get; init; } = [];
    internal IReadOnlyList<PanelMark> Marks { get; init; } = [];
    internal IReadOnlyList<PanelStep> StepList { get; init; } = [];
    internal IReadOnlyList<string> Texts { get; init; } = [];
    internal PanelState State { get; init; }
    internal double Min { get; init; }
    internal double Max { get; init; }
    internal double Step { get; init; }
    internal double Start { get; init; }
    internal int Decimals { get; init; }
    internal bool Writable { get; init; }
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
                Text(w, "label", b.Text);
                Text(w, "unit", b.Unit);
                WriteMarks(w, b.Marks);
                break;
            default:
                WriteNewBlock(w, b);
                break;
        }
        w.WriteEndObject();
    }

    // The blocks of Plugin API 1.5.0.
    private static void WriteNewBlock(Utf8JsonWriter w, PanelBlock b)
    {
        w.WriteString("type", b.Kind.ToString().ToLowerInvariant());
        Text(w, "id", b.Key);
        switch (b.Kind)
        {
            case PanelBlockKind.Card:
                WriteHeader(w, b.Header);
                Text(w, "text", b.Text);
                WriteBlocks(w, "blocks", b.Children[0]);
                WriteButtons(w, "buttons", b.ButtonList);
                break;
            case PanelBlockKind.Row:
                w.WriteStartArray("columns");
                foreach (var column in b.Children) WriteBlocks(w, null, column);
                w.WriteEndArray();
                break;
            case PanelBlockKind.Tabs:
                w.WriteStartArray("tabs");
                foreach (var tab in b.TabList)
                {
                    w.WriteStartObject();
                    w.WriteString("id", tab.Id);
                    w.WriteString("title", tab.Title);
                    WriteBlocks(w, "blocks", tab.Blocks);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                break;
            case PanelBlockKind.Buttons:
                WriteButtons(w, "buttons", b.ButtonList);
                break;
            case PanelBlockKind.Switch:
                w.WriteString("label", b.Text);
                if (b.Start != 0) w.WriteBoolean("value", true);
                Text(w, "help", b.Help);
                break;
            case PanelBlockKind.Choice or PanelBlockKind.Text or PanelBlockKind.Dataref:
                w.WriteString("label", b.Text);
                Text(w, "value", b.Source);
                if (b.Kind == PanelBlockKind.Choice) WriteTexts(w, "choices", b.Texts);
                if (b.Writable) w.WriteBoolean("writable", true);
                Text(w, "help", b.Help);
                break;
            case PanelBlockKind.Number:
                w.WriteString("label", b.Text);
                w.WriteNumber("min", b.Min);
                w.WriteNumber("max", b.Max);
                w.WriteNumber("step", b.Step);
                w.WriteNumber("value", b.Start);
                Text(w, "unit", b.Unit);
                Text(w, "help", b.Help);
                break;
            case PanelBlockKind.Value:
                w.WriteString("label", b.Text);
                Text(w, "unit", b.Unit);
                if (b.Decimals > 0) w.WriteNumber("decimals", b.Decimals);
                break;
            case PanelBlockKind.Status:
                Text(w, "text", b.Text);
                w.WriteString("state", StateName(b.State));
                break;
            case PanelBlockKind.Progress:
                Text(w, "text", b.Text);
                break;
            case PanelBlockKind.Gauge:
                w.WriteString("label", b.Text);
                w.WriteNumber("min", b.Min);
                w.WriteNumber("max", b.Max);
                Text(w, "unit", b.Unit);
                if (b.Decimals > 0) w.WriteNumber("decimals", b.Decimals);
                Text(w, "target", b.Target);
                WriteMarks(w, b.Marks);
                break;
            case PanelBlockKind.Notice:
                w.WriteString("state", StateName(b.State));
                Text(w, "title", b.Title);
                Text(w, "text", b.Text);
                WriteButtons(w, "buttons", b.ButtonList);
                break;
            case PanelBlockKind.Steps:
                w.WriteStartArray("steps");
                foreach (var step in b.StepList)
                {
                    w.WriteStartObject();
                    w.WriteString("title", step.Title);
                    Text(w, "text", step.Text);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                break;
            case PanelBlockKind.Table:
                WriteTexts(w, "columns", b.Texts);
                WriteButtons(w, "rowButtons", b.ButtonList);
                break;
        }
    }

    internal static string StateName(PanelState state) => state.ToString().ToLowerInvariant();

    private static void Text(Utf8JsonWriter w, string name, string text)
    {
        if (text.Length > 0) w.WriteString(name, text);
    }

    private static void WriteBlocks(Utf8JsonWriter w, string? name, IReadOnlyList<PanelBlock> blocks)
    {
        if (name is null) w.WriteStartArray();
        else w.WriteStartArray(name);
        foreach (var block in blocks) WriteBlock(w, block);
        w.WriteEndArray();
    }

    private static void WriteTexts(Utf8JsonWriter w, string name, IReadOnlyList<string> texts)
    {
        w.WriteStartArray(name);
        foreach (var text in texts) w.WriteStringValue(text);
        w.WriteEndArray();
    }

    private static void WriteMarks(Utf8JsonWriter w, IReadOnlyList<PanelMark> marks)
    {
        if (marks.Count == 0) return;
        w.WriteStartArray("marks");
        foreach (var mark in marks)
        {
            w.WriteStartObject();
            w.WriteNumber("value", mark.Value);
            Text(w, "name", mark.Name);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    private static void WriteButtons(Utf8JsonWriter w, string name, IReadOnlyList<PanelButton> buttons)
    {
        if (buttons.Count == 0) return;
        w.WriteStartArray(name);
        foreach (var button in buttons)
        {
            w.WriteStartObject();
            WriteButton(w, button);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    private static void WriteButton(Utf8JsonWriter w, PanelButton button)
    {
        w.WriteString("id", button.Id);
        w.WriteString("text", button.Text);
        Text(w, "style", button.Style);
        if (button.Hold) w.WriteBoolean("hold", true);
        Text(w, "confirm", button.Confirm);
    }

    private static void WriteHeader(Utf8JsonWriter w, PanelHeader header)
    {
        if (header.Left.Count + header.Right.Count == 0) return;
        w.WriteStartObject("header");
        foreach (var (name, items) in new[] { ("left", header.Left), ("right", header.Right) })
        {
            if (items.Count == 0) continue;
            w.WriteStartArray(name);
            foreach (var item in items)
            {
                w.WriteStartObject();
                switch (item)
                {
                    case PanelLabel label:
                        w.WriteString("type", "label");
                        w.WriteString("text", label.Text);
                        Text(w, "id", label.Id);
                        break;
                    case PanelBadge badge:
                        w.WriteString("type", "badge");
                        w.WriteString("id", badge.Id);
                        break;
                    case PanelButton button:
                        w.WriteString("type", "button");
                        WriteButton(w, button);
                        break;
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
    }

    internal static string RowsJson(IReadOnlyList<PanelRow> rows) => Json(w =>
    {
        w.WriteStartArray();
        foreach (var row in rows)
        {
            w.WriteStartObject();
            w.WriteString("id", row.Id);
            WriteTexts(w, "cells", row.Cells);
            if (row.State is { } state) w.WriteString("state", StateName(state));
            w.WriteEndObject();
        }
        w.WriteEndArray();
    });

    internal static string ChoicesJson(IReadOnlyList<string> choices) => Json(w =>
    {
        w.WriteStartArray();
        foreach (var choice in choices) w.WriteStringValue(choice);
        w.WriteEndArray();
    });

    private static string Json(Action<Utf8JsonWriter> write)
    {
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer)) write(w);
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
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
        if (s.Live) w.WriteBoolean("live", true);
        w.WriteEndObject();
    }
}
