using System.Diagnostics;
using System.Runtime.InteropServices;
using NVAN.A320.Sdk.HardwarePlugin;

namespace ExamplePanel;

// The only native export: Hardware calls it once when it loads the plugin. Keep it as is.
public static class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "nvan_hw_plugin_entry")]
    public static nint Entry(nint host) => PluginExports.Start(host, new ExamplePanelPlugin());
}

// What the plugin adds to Hardware: a panel with one button and one light (the plugin itself writes the button's
// dataref and follows the light's dataref; which datarefs those are is the plugin's own setting: two text settings the
// user fills in Hardware's device list, helped by the list the "Config..." button writes), and, since Plugin API 1.3.0,
// an air conditioning panel that lays out its own page in Hardware: Markdown with an image, a themed SVG embedded in the
// library, a live status text and a temperature knob reported as a remote axis on a writable analog dataref. On an older
// Hardware the second type still works: its default panel, and the knob written by the plugin itself.
public sealed class ExamplePanelPlugin : HardwarePlugin
{
    // A small picture of the panel (PNG, 120 x 40) as a data URI in the Markdown.
    private const string PanelPng = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAHgAAAAoCAYAAAA16j4lAAABO0lEQVR42u2cuw3CMBRFswQFDQtQ0iFR0lGwB5swAAswDR0VFWukBqWJrChfxXZu3jvFaeLm5h45spKnFPfH8wd2KSjBieD94QSGQDCCAcGAYEAwIBikBb8/X5kbV8qyWsFViUPkFKqSZfWCx5SZq1ylLCYEh0Vttruasixrwuspi1XKYkJwV6F9paYqVimLCcF9hQ6VGrtYpSzmBLcVNqbUsNhYghWymBA8VOjYUmMUq5QFwQ4EX163pOvH8xXBS2SpxDSJuV6JbYJgBD+jn1inMucEq5KlTU4oae56m9wuydl28NRSU+7gHFncPaIRjGBTgt2dor0KdvMmK2ehSlncvItOeXpWzuLma1LuQpWyuPgevEShSlmY6GCig5ksZrKYqmSqkrlo5qIBwYBgQDAgGGILBv6yAyvkD/cJ95i+V7RqAAAAAElFTkSuQmCC";

    public override PluginInfo Info
    {
        get
        {
            // Ids are stored in users' configurations: never change them once published.
            var type = new DeviceTypeInfo("example-panel", "Example panel", "One button and one light") { HasConfig = true };
            type.AddSetting(new SettingInfo("port", "Port", SettingType.String, "", "Where the panel is connected"));
            type.AddSetting(new SettingInfo("button", "Button dataref", SettingType.String, "glare.masterWarn.capt.pressed",
                "The pushbutton the button presses (Config... lists them)"));
            type.AddSetting(new SettingInfo("light", "Light dataref", SettingType.String, "glare.masterWarn.capt.lit",
                "The light that follows a dataref (Config... lists them)"));
            // Plugin API 1.3.0: the panel's page in Hardware, block by block (an older Hardware shows its default panel).
            var overhead = new DeviceTypeInfo("example-overhead", "Example AIR COND panel", "A temperature knob and a status text");
            overhead.AddSetting(new SettingInfo("port", "Port", SettingType.String, "", "Where the panel is connected"));
            overhead
                .AddBlock(PanelBlock.Image("res:knob.svg", width: 48, themed: true, alt: "Knob"))
                .AddBlock(PanelBlock.Markdown("## AIR COND panel\nTurn the **COCKPIT** knob: Hardware writes `overhead.airCond.cockpitTemp`. "
                    + "Enable *Calibrate in Hardware* below to set its end stops and curve.\n\n![The panel](" + PanelPng + ")"))
                .AddBlock(PanelBlock.Section("Connection"))
                .AddBlock(PanelBlock.Setting("port"))
                .AddBlock(PanelBlock.Markdown("*Waiting for the panel...*", key: "state"))
                .AddBlock(PanelBlock.Separator())
                // Plugin API 1.5.0: a card with a live position, a switch, a button and a red one that is always there; the axis
                // block works inside it as outside, with Hardware's calibration.
                .AddBlock(PanelBlock.Card(
                    header: new PanelHeader
                    {
                        Left = [new PanelLabel("Fan"), new PanelBadge("fan")],
                        Right = [PanelButton.Danger("stop", "STOP FAN")],
                    },
                    blocks:
                    [
                        PanelBlock.Gauge("speed", "Speed", 0, 100, "%", target: "Asked"),
                        PanelBlock.Switch("auto", "Follow the COCKPIT knob"),
                        PanelBlock.Axis("COCKPIT knob"),
                    ],
                    buttons: [PanelButton.Primary("full", "Full speed")]));
            var info = new PluginInfo("com.example.panel", "Example panel", "2.1.0")
            {
                Vendor = "Example",
                Description = "NVAN A320 Professional SDK example: one button and one light, and an air conditioning panel.",
                DeviceTypes = { type, overhead },
                Details = new PluginDetails(
                    "The SDK's example plugin.\n\n- **Example panel**: one button, one light\n- **Example AIR COND panel**: a knob on an analog dataref",
                    Website: "https://www.example.com/", Support: "mailto:support@example.com", Logo: "res:knob.svg"),
            };
            info.Resources["knob.svg"] = ReadResource("knob.svg");
            return info;
        }
    }

    // A file embedded in the library (EmbeddedResource in the project).
    private static byte[] ReadResource(string name)
    {
        using var stream = typeof(ExamplePanelPlugin).Assembly.GetManifestResourceStream(name);
        if (stream is null) return [];
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    public override HardwareDevice CreateDevice(DeviceTypeInfo type, DeviceSettings settings, DeviceContext context) => type.Id switch
    {
        "example-overhead" => new ExampleOverheadDevice(context),
        _ => new ExamplePanelDevice(context, settings.GetString("port"), settings.GetString("button", "glare.masterWarn.capt.pressed"),
            settings.GetString("light", "glare.masterWarn.capt.lit")),
    };
}

// The air conditioning panel (Plugin API 1.3.0) and its fan (Plugin API 1.5.0). No real hardware: the knob turns slowly by
// itself and the fan is a number. Replace Read() with your device's analog input and _speed with its motor.
public sealed class ExampleOverheadDevice : HardwareDevice
{
    private const string Dataref = "overhead.airCond.cockpitTemp";   // writable analog, 18 .. 30 °C
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _lastRaw = -1;
    private double _speed, _asked;
    private bool _auto;

    public ExampleOverheadDevice(DeviceContext context) : base(context)
    {
        Context.SetStatus(true, "Connected (simulated)");
        // What the user does on the panel, on the plugin thread (never called by a Hardware older than 1.5.0).
        Context.OnPanelEvent(e =>
        {
            if (e.Id == "auto") _auto = e.IsOn;
            else if (e.Id == "full") (_auto, _asked) = (false, 100);
            else if (e.Id == "stop") (_auto, _asked, _speed) = (false, 0, 0);
        });
    }

    // The fan goes to the speed asked for; the panel shows it. Only changes travel, so this may run on every update.
    private void Fan(int raw)
    {
        if (_auto) _asked = raw * 100.0 / 1023;
        _speed += Math.Clamp(_asked - _speed, -0.5, 0.5);
        Context.Set("speed", "value", _speed);
        Context.Set("speed", "target", _asked);
        Context.Set("auto", "value", _auto);
        Context.Set("stop", "enabled", _speed > 0 || _auto);
        Context.Set("fan", "text", _speed > 0 ? "Running" : "Off");
        Context.Set("fan", _speed > 0 ? PanelState.Ok : PanelState.Off);
    }

    // The knob's raw reading, 0..1023.
    private int Read() => (int)(512 + 400 * Math.Sin(_clock.Elapsed.TotalSeconds / 4));

    public override void Update()
    {
        var raw = Read();
        Fan(raw);
        if (raw == _lastRaw) return;
        _lastRaw = raw;
        // Hardware 1.3.0 calibrates the knob and writes the dataref in its range; an older one returns false: write it
        // ourselves (18 .. 30 °C).
        if (!Context.ReportRemoteAxis("COCKPIT knob", Dataref, raw, 0, 1023)) Datarefs.Write(Dataref, 18 + raw * 12.0 / 1023);
        // The live text under "Connection"; false on an older Hardware (the status line shows the state there).
        if (!Context.SetText("state", $"**Connected** · knob raw `{raw}`")) Context.SetStatus(true, $"Connected (simulated), knob {raw}");
    }
}

// One panel the user added. Update() runs on the plugin thread every 10 ms: read the hardware there, without blocking.
// This example has no real hardware: the button is "pressed" every 5 seconds and the light is written to the plugin
// log (Hardware's Plugins tab). Replace those two places with your device's I/O.
public sealed class ExamplePanelDevice : HardwareDevice
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly string _port;
    private readonly string _button;
    private bool _connected;
    private bool _wasPressed;

    public ExamplePanelDevice(DeviceContext context, string port, string button, string light) : base(context)
    {
        _port = port;
        _button = button;
        // The light follows its dataref (on the plugin thread). value.Valid is false while there is no data: dark.
        Context.Subscribe(light, value => Context.Log(LogLevel.Info, $"Light {(value.IsOn ? "ON" : "off")}"));
        // Systems (re)connected or restored a state (Plugin API 1.2.0; false on an older Hardware): write the positions of
        // your switches again here (this example has none).
        Context.OnSyncRequested(reason => Context.Log(LogLevel.Info, $"Sync: {reason}"));
        Context.SetStatus(false, "Connecting...");
    }

    public override void Update()
    {
        if (!_connected)
        {
            // Open the hardware here (with a short timeout). If it fails, return and try again on a later Update.
            _connected = true;
            Context.SetStatus(true, $"Connected (simulated) {_port}");
        }

        // The button: press its dataref when it goes down. A switch would write its position instead:
        // Datarefs.Write("overhead.elec.bat1.pressed", on).
        var pressed = _clock.Elapsed.TotalSeconds % 5 < 0.5;
        if (pressed && !_wasPressed) Datarefs.Press(_button);
        _wasPressed = pressed;
    }

    // "Config..." in Hardware (its own thread). A real plugin shows its own window here, listing Datarefs.Catalog so
    // the user picks the dataref of each button and light. This example writes the list to a file instead.
    public override void OpenConfig()
    {
        var catalog = Datarefs.Catalog;
        var file = Path.Combine(Environment.CurrentDirectory, "ExamplePanel-datarefs.txt"); // the plugin's folder
        File.WriteAllLines(file, catalog
            .Where(d => d.Kind is DatarefKind.Pushbutton or DatarefKind.Light)
            .Select(d => $"{d.Path}\t{(d.Writable ? "writable" : "read-only")}{(d.Momentary ? ", momentary" : "")}\t{d.Description}"));
        Context.Log(LogLevel.Info, $"{catalog.Count} datarefs; pushbuttons and lights listed in {file}");
    }
}
