namespace NVAN.A320.Sdk.Client;

/// <summary>What kind of value a <see cref="DatarefAttribute"/> takes.</summary>
public enum DatarefAttributeType
{
    /// <summary>A type this version of the library does not know (sent by a newer Systems): skip it.</summary>
    Unknown,

    /// <summary>A number: <see cref="DatarefAttribute.Unit"/>, <see cref="DatarefAttribute.Min"/>,
    /// <see cref="DatarefAttribute.Max"/>, <see cref="DatarefAttribute.Step"/>, <see cref="DatarefAttribute.Presets"/>.</summary>
    Number,

    /// <summary>On / off (0 / 1).</summary>
    Bool,

    /// <summary>A text: the value of one of the <see cref="DatarefAttribute.Options"/>.</summary>
    Choice,

    /// <summary>A text: the values of any of the <see cref="DatarefAttribute.Options"/>, separated by commas (empty = none).</summary>
    Choices,

    /// <summary>A pushbutton that does something: send it with <see cref="SystemsClient.PressAsync"/>.</summary>
    Action,
}

/// <summary>
/// Something else that can be set about a dataref, through a dataref of its own (Plugin API 1.4.0). The failures use it: how
/// much of the failure (a leak rate, a sensor error...) and what an engine or APU fire damages. Read, write and subscribe to
/// <see cref="Path"/> like any other dataref.
/// </summary>
/// <param name="Name">Short name, e.g. <c>level</c>.</param>
/// <param name="Label">Text for the user, e.g. <c>Leak rate</c>.</param>
/// <param name="Path">Its dataref, e.g. <c>failures.hyd.gLeak.level</c>.</param>
/// <param name="Type">What it takes.</param>
/// <param name="Writable">False: it only tells something.</param>
public sealed record DatarefAttribute(string Name, string Label, string Path, DatarefAttributeType Type, bool Writable)
{
    /// <summary>Unit of a number (<c>kg/h</c>, <c>°C</c>...).</summary>
    public string Unit { get; init; } = "";

    /// <summary>Lowest value of a number. Systems takes a lower one as this.</summary>
    public double Min { get; init; }

    /// <summary>Highest value of a number. Systems takes a higher one as this.</summary>
    public double Max { get; init; }

    /// <summary>A good step for a control of a number.</summary>
    public double Step { get; init; }

    /// <summary>The value nobody has changed; null when it has none (an action).</summary>
    public DatarefValue? Default { get; init; }

    /// <summary>Named values of a number.</summary>
    public IReadOnlyList<DatarefPreset> Presets { get; init; } = [];

    /// <summary>The options of a choice.</summary>
    public IReadOnlyList<DatarefOption> Options { get; init; } = [];

    internal static DatarefAttributeType ParseType(string? text) => text switch
    {
        "number" => DatarefAttributeType.Number,
        "bool" => DatarefAttributeType.Bool,
        "choice" => DatarefAttributeType.Choice,
        "choices" => DatarefAttributeType.Choices,
        "action" => DatarefAttributeType.Action,
        _ => DatarefAttributeType.Unknown,
    };
}

/// <summary>A named value of a number attribute.</summary>
/// <param name="Label">Text for the user.</param>
/// <param name="Value">The value to write.</param>
public sealed record DatarefPreset(string Label, double Value);

/// <summary>One option of a choice attribute.</summary>
/// <param name="Value">The text to write.</param>
/// <param name="Label">Text for the user.</param>
/// <param name="Group">Options shown together; empty when it has none.</param>
/// <param name="Exclusive">Only one option of its group can be chosen.</param>
public sealed record DatarefOption(string Value, string Label, string Group, bool Exclusive);
