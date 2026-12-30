# NVAN A320 Professional SDK

Connect your own software and hardware to **NVAN A320 Professional**. Every cockpit control, light, display and
aircraft state is a **dataref** served by the *Systems* program. There are two ways in, both by dataref path:

- **Datarefs:** a program talks to Systems directly over its WebSocket API to read, write, press and follow datarefs and to send signals.
- **Hardware plugin:** a native library loaded by the *Hardware* program drives your own device (I/O card, panel,
  button box). The plugin itself reads, writes, presses and follows datarefs; it lets its user choose them in its own
  settings or configuration window, from the dataref catalog.

Every dataref, with its type, kind, access and meaning, is listed in [DATAREFS.md](DATAREFS.md). The ready-to-draw
PFD (display streams over the same WebSocket) is described in [DISPLAY-STREAMS.md](DISPLAY-STREAMS.md).

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). Uses no NuGet packages. MIT license (see
[LICENSE](LICENSE)).

```sh
dotnet build NVAN.A320.Sdk.slnx
```

## Minimal examples

One short file each, nothing to install, no SDK library: read them first to see how the API works.

| Example | Run |
| --- | --- |
| [examples/python/datarefs.py](examples/python/datarefs.py) (Python 3) | `python3 examples/python/datarefs.py [address]` |
| [examples/js/datarefs.mjs](examples/js/datarefs.mjs) (Node.js 22+) | `node examples/js/datarefs.mjs [address]` |
| [examples/js/datarefs.html](examples/js/datarefs.html) (browser) | open the file; `datarefs.html?host=<address>` for another PC |
| [examples/c](examples/c) (Hardware plugin in C) | `gcc -shared -fPIC -I include -o example_panel.so examples/c/example_panel.c` |

The Python and Node.js ones follow BAT 1, read the FCU ALT window once, switch BAT 1 on and press MASTER WARN; the page
shows BAT 1 with a button to toggle it and one to press MASTER WARN. They use the WebSocket API at
`ws://<address>:8080/api/ws` (JSON: `subscribe`, `get`, `set`, `press`, `signal`); the full list of messages is in the
[Datarefs over WebSocket](#datarefs-over-websocket) section.

## Datarefs example

`examples/Datarefs` connects to Systems, lists the FCU pushbuttons, reads the FCU ALT window, follows a few lights, and
writes datarefs when you press keys (press AP 1, press MASTER WARN, toggle BAT 1).

```sh
dotnet run --project examples/Datarefs -- 192.168.1.20      # Systems' address; default localhost, port 8080
```

The address and API port are shown in the Systems window. Open `http://<address>:8080/api` in a browser to see every
dataref with its live value. The library is `src/Client` (`SystemsClient`). It reconnects and resubscribes on its own.

## Hardware plugin example

`examples/Plugin` is a device with one button and one light:

```csharp
Context.Subscribe("glare.masterWarn.capt.lit", value => SetLed(value.IsOn));   // the light follows a dataref
Datarefs.Press("glare.masterWarn.capt.pressed");                                // momentary pushbutton
Datarefs.Write("overhead.elec.bat1.pressed", true);                             // switch or latching pushbutton
```

A lever, stick, pedal or tiller the device reads can be a remote axis instead of a `ctl.axis.*` write: flat by default,
and the user may enable it in Hardware to calibrate it like a joystick axis (end stops, curve, a lever's detents and
reverse zone):

```csharp
Context.ReportRemoteAxis("THROTTLE 1", "ctl.axis.thrustLever1", raw, 0, 1023);   // false on an older Hardware
```

After Systems restores a state (an IOS situation, preset, reposition or jump) Hardware writes again the last value
your plugin wrote to each switch, selector, latching pushbutton and analog setting (never momentary pushbuttons, axes,
encoders, nor the controls the IOS asks the user to match: FLAPS, L/G, thrust levers, speed brake, parking brake, ENG
MASTERs), so the physical cockpit wins again. To re-read your inputs as well, register a sync callback (Plugin API
1.2.0): it runs on the plugin thread when Systems (re)connects and after every restore (after that replay):

```csharp
Context.OnSyncRequested(reason => WriteAllSwitches());   // SyncReason.Connected / StateRestored; false on an older Hardware
```

The counter `instructor.stateRestored` (read only, +1 per restore) is there too for clients of the WebSocket API. Systems can turn the resync off (Settings: "Sync hardware after a state load"; read-only `instructor.syncAfterRestore` = 0): then nothing is written again and the StateRestored callback is not called, but `instructor.stateRestored` still increments.

### Device panel, live text and analog datarefs (Plugin API 1.3.0, buttons and live elements 1.5.0)

The example's second device type, "Example AIR COND panel", lays out its own page in Hardware. A device type lists
**blocks**, shown in order under the device's status: Markdown text, images, section headings, separators, its
settings and its remote axes wherever it wants them. Settings and axes no block places follow at the end. Without
blocks, Hardware shows its default panel (status, settings, remote axes), exactly as before.

```csharp
overhead
    .AddBlock(PanelBlock.Image("res:knob.svg", width: 48, themed: true))          // an SVG embedded in the library
    .AddBlock(PanelBlock.Markdown("## AIR COND panel\nTurn the **COCKPIT** knob.\n\n![The panel](data:image/png;base64,...)"))
    .AddBlock(PanelBlock.Section("Connection"))
    .AddBlock(PanelBlock.Setting("port"))
    .AddBlock(PanelBlock.Markdown("*Waiting for the panel...*", key: "state"))   // replaced at run time
    .AddBlock(PanelBlock.Separator())
    .AddBlock(PanelBlock.Axis("COCKPIT knob"))
    .AddBlock(PanelBlock.Card(                                                    // since 1.5.0
        header: new PanelHeader
        {
            Left = [new PanelLabel("Trim wheel"), new PanelBadge("motor")],
            Right = [PanelButton.Danger("stop", "STOP MOTOR")],
        },
        blocks:
        [
            PanelBlock.Gauge("wheel", "Wheel", -4, 13.5, "°", target: "Aircraft"),
            PanelBlock.Switch("follow", "Follow the aircraft's trim"),
            PanelBlock.Axis("THROTTLE 1"),                                        // with its "Calibrate in Hardware"
        ],
        buttons: [PanelButton.Primary("center", "Center")]));
info.Details = new PluginDetails("Long **Markdown** description", Website: "https://...", Support: "mailto:...", Logo: "res:knob.svg");
info.Resources["knob.svg"] = bytes;                                               // images named "res:<name>"
```

- **Markdown**: headings, bold / italic / strikethrough, lists (nested, task items), links, inline and fenced code,
  quotes, tables, rules and images. Links open in the system browser on a click, only for `http`, `https` and
  `mailto`. HTML is shown as text, never run.
- **Images**: PNG or SVG, from `res:<name>` (the plugin's resources: `PluginInfo.Resources`, the C function
  `resource`) or a data URI (`data:image/png;base64,...`, `data:image/svg+xml,...`), up to 3 MB each (16 MB of
  resources per plugin). Nothing is loaded from the network. SVG: shapes and paths with solid fills and strokes,
  groups and transforms. A `themed` image is drawn in the theme's text color (a monochrome icon).
- **Live text**: `Context.SetText("state", "**Connected** · firmware 2.3")` replaces the Markdown block with that key
  until the device closes (`""` shows the manifest's text again). Only the newest text travels.
- **Groups** (1.5.0): `Card` (a header, blocks, buttons at its bottom), `Row` (columns, one under the other in a narrow
  window) and `Tabs`. They hold any block: settings, axes, Markdown and images work inside them exactly as outside. Blocks
  outside a card look as before.
- **Card header** (1.5.0): `Left` and `Right` hold any number of labels, badges and buttons, up to 8 each. With only a title:
  `PanelBlock.Card("Calibration", blocks: [...])`. A label with an id (`new PanelLabel("Trim wheel", "title")`) can be
  changed: `Context.Set("title", "text", "Trim wheel, moving")`. A narrow window shortens the labels, never a button.
- **Buttons** (1.5.0): `PanelButton.Normal`, `Primary` and `Danger`, in a card, a notice, the rows of a table or
  `PanelBlock.Buttons`. `confirm: "..."` asks first. `hold: true` tells you when it goes down and when it comes up, also
  if the window loses the focus or the device closes.
- **Inputs** (1.5.0): `Switch`, `Choice`, `Number`, `TextInput` and `Dataref` (picked from the catalog). Your plugin keeps their
  values. Hardware still keeps the settings; one with `Live: true` no longer opens the device again when it changes.
- **Live elements** (1.5.0): `Value`, `Status`, `Gauge` (with a target and marks), `Progress` (or a countdown), `Notice`,
  `Steps` and `Table`. `Context.Set("wheel", "value", 4.2)` changes one: `value`, `target`, `text`, `state` (off, info, ok,
  warning, fault), `enabled`, `visible`, `busy`, `current` (step), `seconds` (countdown), `rows`. Only changes travel: call
  it on every `Update`.
- **Events** (1.5.0): `Context.OnPanelEvent` gets each press and each new value once, on the plugin thread, before the next
  `Update`. A danger button goes ahead of the rest. Any other press the plugin could not take within 2 seconds is
  dropped, so nothing moves long after the click:

```csharp
Context.OnPanelEvent(e =>
{
    if (e.Id == "stop") motor.Stop();
    else if (e.Id == "center") motor.MoveTo(0);
    else if (e.Id == "follow") motor.Follow = e.IsOn;      // e.Number, e.Text; e.Row in a table
});
```

- **Plugin card**: `PluginInfo.Details` (long Markdown description, website, support address, logo) is shown in
  Hardware's Plugins tab.

A remote axis may also drive any **writable analog dataref** (an air conditioning temperature selector, a lighting
knob...) instead of a `ctl.axis.*` function. Flat by default: the raw range linearly onto the dataref's range (from its
description, for example 18 .. 30 °C; 0 .. 1 when it gives none). The user may enable "Calibrate in Hardware" to set
its end stops, response curve and output range, or pick another writable analog dataref. Hardware writes the dataref
only when the value changes, and again after Systems reconnects or restores a state:

```csharp
if (!Context.ReportRemoteAxis("COCKPIT knob", "overhead.airCond.cockpitTemp", raw, 0, 1023))
    Datarefs.Write("overhead.airCond.cockpitTemp", 18 + raw * 12.0 / 1023);   // an older Hardware: write it yourself
```

Since 1.5.0 an axis may also be for the plugin itself, so that you do not have to write a calibration of your own. Give the
block marks and report the axis with an empty function. The user calibrates it in Hardware (its end stops and where
each mark is), nothing is sent to the aircraft, and the calibrated value comes as an event:

```csharp
PanelBlock.Axis("TRIM WHEEL", unit: "°", marks: [new(-4, "4° down"), new(0, "0°"), new(13.5, "13.5° up")])

Context.ReportRemoteAxis("TRIM WHEEL", "", raw, 0, 1023);   // e.Id "TRIM WHEEL", e.Number in degrees
```

On a Hardware older than 1.3.0 the blocks, the details and the resources are ignored, `SetText` and
`ReportRemoteAxis` on a dataref return false, and the device keeps working with the default panel
(`DeviceContext.PanelsSupported`, `DeviceContext.DatarefAxesSupported`). In C, check `NVAN_HW_HOST_HAS_SET_TEXT(host)`
and `NVAN_HW_HOST_HAS_DATAREF_AXES(host)`; the manifest's `"layout"` and `"info"` are described in
`include/nvan_hardware_plugin.h`. On a Hardware older than 1.5.0 the new blocks are skipped (the settings and axes inside
them follow at the end), and `Set` and `OnPanelEvent` return false (`DeviceContext.PanelEventsSupported`; in C,
`NVAN_HW_HOST_HAS_PANEL_SET(host)`): a plugin that needs them, for example to stop a motor, declares
`MinPluginApi = "1.5.0"`.

Build it as a native library:

```sh
dotnet publish examples/Plugin -c Release -r linux-x64      # → examples/Plugin/bin/Release/net10.0/linux-x64/publish/ExamplePanel.so
dotnet publish examples/Plugin -c Release -r win-x64        # on Windows → ...\win-x64\publish\ExamplePanel.dll
```

Copy the `.so` / `.dll` into the `plugins` folder next to the Hardware executable and add an "Example panel" in the
Devices tab. Its settings name the button's and the light's datarefs; its Config… button lists the pushbuttons and
lights of `Datarefs.Catalog` (a real plugin shows them in its own window). The plugin's log is in the Plugins tab.

To build a plugin with NativeAOT you need `clang` and the `zlib` development files on Linux, or the Visual Studio
"Desktop development with C++" workload on Windows. The helper library is `src/HardwarePlugin`. Plugins in C, C++ or
Rust can implement the C interface in `include/nvan_hardware_plugin.h` instead.

## Datarefs over WebSocket

Connect to `ws://<address>:8080/api/ws` and send JSON text messages. Any request may carry an `"id"`, echoed in its
reply. A path ending in `*` means every dataref starting with that prefix.

| Send | Systems answers |
| --- | --- |
| `{"op":"subscribe","paths":["overhead.elec.*"]}` | `{"op":"subscribed","count":n}`, then `values` with the current values |
| `{"op":"unsubscribe","paths":[...]}` | `{"op":"unsubscribed","count":n}` |
| `{"op":"get","paths":["glare.fcu.altWindow"]}` | `{"op":"get","tick":123,"count":1,"values":{"glare.fcu.altWindow":"24000"}}` |
| `{"op":"set","path":"overhead.elec.bat1.pressed","value":1}` | `{"op":"ack","ok":true}` or `{"op":"error","message":"..."}` |
| `{"op":"press","path":"glare.masterWarn.capt.pressed","ms":100}` | `{"op":"ack","ok":true}`: 1 now, 0 after `ms` (100..10000, default 100); a pushbutton dataref, never a signal (an error) |
| `{"op":"signal","path":"perf.calc.takeoff.compute"}` | `{"op":"ack","ok":true}`: the signal is sent (only for type `signal`, see below; any other dataref: an error) |
| `{"op":"catalog"}` | `{"op":"catalog","datarefs":[{"path","panel","type","kind","writable","momentary","description"}]}`; a failure also has `"attributes"` (see [Failures](#failures)) |
| `{"op":"info"}` | `{"op":"info","product","version","api":1,"simId","name","instanceId"}` |

After subscribing, Systems sends `{"op":"values","tick":123,"values":{"path":value,...}}` with only the datarefs that
changed, at most every 30 ms. Bools are 0 / 1, strings are JSON strings. If Systems restarts the connection closes:
connect and subscribe again.

## Signals

A **signal** (type `signal` in the catalog and in [DATAREFS.md](DATAREFS.md), with no kind) is an action with no value,
like an X-Plane command: it is listed with the datarefs, but it is **never read or written**. The only way to use it is to
**send** it: the `signal` op over the WebSocket (`{"op":"signal","path":"..."}`, `SystemsClient.SignalAsync`) or HTTP
`POST /api/signal` with `{"path":"..."}`. Systems keeps it pending until it has processed it; sending it again before that
counts once. A `get`, `subscribe` or `set` of a signal is an error, and prefix subscriptions skip signals. Since Plugin
API 1.1.12.

Signals are for **API actions** (the performance calculators). **Cockpit pushbuttons are never signals**: their `.pressed`
datarefs keep the press and the release (`press`, or write 1 while held and 0 on release), because the aircraft needs to
know when a press starts and when it ends. Press and signals are separate: `press` refuses a signal, `signal` refuses
anything else.

## Failures

Every failure is a writable bool, `failures.<system>.<name>`: 1 fails it, 0 clears it. Since Plugin API 1.4.0 the catalog
(the `catalog` op, `GET /api/datarefs`, `DatarefInfo.Attributes` in the C# client) also says **what else can be set** about
each one, so a program can build its failures page without a list of its own. Every failure has the field `"attributes"`,
empty when it is only on or off:

```json
{"path":"failures.elec.gen1","type":"bool","kind":"failure","writable":true,"description":"...","attributes":[]}
{"path":"failures.hyd.gLeak","type":"bool","kind":"failure","writable":true,"description":"Green system external leak","attributes":[
  {"name":"level","label":"Leak rate","path":"failures.hyd.gLeak.level","type":"number","writable":true,"unit":"L/min",
   "min":0.1,"max":20,"step":0.1,"default":2,"presets":[{"label":"Slow","value":0.3},{"label":"Medium","value":2},{"label":"Rupture","value":20}]}]}
```

Each attribute has **its own dataref** (`path`), read, written and subscribed to like any other:

| `type` | Its dataref | Fields |
| --- | --- | --- |
| `number` | float | `unit`, `min`, `max`, `step`, `default`, `presets` (`label`, `value`) |
| `bool` | bool | `default` |
| `choice` | string: the `value` of one option | `default`, `options` (`value`, `label`) |
| `choices` | string: the `value` of any options, separated by commas, `""` for none | `default`, `options` (`value`, `label`, `group`, `exclusive`: only one of its group) |
| `action` | bool, momentary: press it | |

More types and fields may come: skip the ones you do not know. An attribute with `"writable":false` only tells something.

**How much of a failure: `failures.<x>.level`.** A leak rate, a sensor error, a drift... in its own unit; the unit, the range
and the default are in its description in [DATAREFS.md](DATAREFS.md) too.

- Write it **before** the failure (it waits for it, whoever sets it), or **while** it is on (it changes at once). Armed
  failures keep it for when they come.
- Read it to know the level in use. It is the same one the instructor station (IOS) shows and changes.
- Clearing the failure puts the default back. So a failure set without writing a level does the same as before 1.4.0.
- A value outside the range becomes the nearest limit. A text is an error.
- Four failures have a default that is not a number (an angle of attack vane stuck at its present angle, a rapid cabin leak).
  They also have `failures.<x>.useLevel`: 0 is that default, 1 the level. Writing the level sets it to 1.

```csharp
await client.SetAsync("failures.hyd.gLeak.level", 5);     // L/min
await client.SetAsync("failures.hyd.gLeak", true);        // the leak starts, at 5 L/min
await client.SetAsync("failures.hyd.gLeak.level", 12);    // it gets worse
await client.SetAsync("failures.hyd.gLeak", false);       // cleared: the level is the default again
```

**What an engine or APU fire damages: `failures.fire.eng1.*`, `eng2.*`, `apu.*`.** By default a fire is only a fire. Its
damage comes little by little while it burns, each item an ordinary failure; putting the fire out stops what is left.

| Dataref | What it does |
| --- | --- |
| `.damage` | A preset or a random level. Engines: `fireOnly` (default), `engineDamage`, `severe`, `randomLight`, `randomMedium`, `randomHeavy`. APU: `fireOnly`, `damage`, `randomLight`, `randomHeavy`. A random level is drawn when you write it. Reads `custom` when the items are not one of the presets |
| `.damageItems` | The items one by one, separated by commas. Engines: `flameout` or `seizure`; `fadecA`, `fadecB` or `fadec`; `loopA`, `loopB` or `loops`; `squib1`, `squib2`, `eiu`, `oil`, `bleed`, `generator`, `hydraulic`, `reverser`. APU: `ecb`, `generator`, `bleedLeak`; `loopA`, `loopB` or `loops`; `squib` |
| `.damagePace` | `slow`, `normal` (default) or `fast` |
| `.damageDone` | Read only: the items that have happened |
| `.clearAll` | Press it: clears the fire and every failure it caused. Writing 0 to the fire clears only the fire |

The three failures of an engine (`failures.fire.eng1`, `eng1TwoAgents`, `eng1Unextinguishable`: out with the first agent,
only with the second, never) share these datarefs. Write them before the fire or while it burns. The choice belongs to that
fire: once it is cleared, the next one is only a fire again. An unknown text is an error and changes nothing.

A Hardware plugin uses the same datarefs with `Datarefs.Write` / `Read` / `Press`. The plugin catalog (`Datarefs.Catalog`) has
no `attributes` field: the attributes are in it as datarefs of kind failure, with the unit, the range and the default in the
description.

If you subscribe to `failures.*`, you now get the attributes too: only the bool datarefs without a second name after the
failure (or those with `"attributes"` in the catalog) say whether something has failed.

## Performance calculators

The takeoff and landing calculators of the EFB and the IOS, as datarefs (Plugin API 1.1.12; panel "Performance
calculators (API)" in [DATAREFS.md](DATAREFS.md)): write the inputs `perf.calc.takeoff.*` (airport, runway or manual
runway data, conditions, CONF, thrust, `towKg`...), send the signal `perf.calc.takeoff.compute`, wait for
`perf.calc.takeoff.result.count` to change (`result.status` "done"), then read `perf.calc.takeoff.result.*` (V1 / VR / V2,
green dot, FLEX, THS, N1, distances, maximum weight and limitation, errors and warnings). The same for the landing:
`perf.calc.landing.*`, `perf.calc.landing.compute`, `perf.calc.landing.result.*` (VLS, VAPP, landing distances). The
results are the EFB's: the same computation in Systems. HTTP clients can use `POST /api/performance/compute` (JSON) instead.

```csharp
await client.SetAsync("perf.calc.takeoff.airport", "LEPA");
await client.SetAsync("perf.calc.takeoff.runway", "24R");
await client.SetAsync("perf.calc.takeoff.towKg", 66000);
await client.SignalAsync("perf.calc.takeoff.compute");      // a signal: sent, never written
```

Over the WebSocket: `{"op":"set","path":"perf.calc.takeoff.towKg","value":66000}`, then
`{"op":"signal","path":"perf.calc.takeoff.compute"}`.

## Display streams over WebSocket (the ready-to-draw PFD)

For a real or home-made PFD display unit: the same connection also gives each side's PFD exactly as the simulated DMC
computes it (every value, color, flag, shown decision and flashing phase) and the state of that side's two display
units, up to 50 times a second. Streams: `pfd.capt`, `pfd.fo`.

| Send | Systems answers |
| --- | --- |
| `{"op":"subscribe-display","streams":["pfd.capt","pfd.fo"],"rate":50}` | `{"op":"display-subscribed","streams":[...],"format":1,"rate":50}`, then `display` messages. `rate` optional, 10..50 Hz (default 50) |
| `{"op":"unsubscribe-display","streams":["pfd.fo"]}` | `{"op":"display-unsubscribed","streams":["pfd.fo"]}`; no message of those streams after it |

An unknown stream is an `error` and subscribes nothing. Then Systems sends
`{"op":"display","stream":"pfd.capt","format":1,"seq":N,"tick":T,"full":true|false,"data":{...}}`:

- **Full** messages (`"full":true`, every field): the first after subscribing and one every 2 s (a client that missed something has the whole PFD again within 2 s).
- **Deltas** otherwise: only the fields that changed since the last message of that stream to this connection. Keep
  one JSON object per stream; on a full message replace it with `data`; on a delta merge `data` into it **object by
  object, key by key** (any non-object value, `null` included, replaces the old one; no key is ever removed; arrays
  would be replaced whole, and format 1 has none). No message is sent while nothing changes.
- `format` is the display-stream schema version (1): raised only for a breaking change; new fields keep it (ignore
  keys you do not know). These ops did not change the API version (`"api":1`) nor the Plugin API version.
- `seq` counts the stream's messages from 1 at each subscription; `tick` is the simulation tick of the frame.
- Sizes: a full message about 6.3 KB, a delta about 125 B parked and 450 B in flight.

`data` (373 fields): `status`, `dmc`, `side`, `displayUnits` (the DUs at the PFD and ND positions: state, format shown,
DMC, brightness, CHECK / DU NOT MONITORED messages), `flags` / `flagsFlashOff` (ATT, SPD, ALT, V/S, HDG, MACH, SI, RA,
CHECK ATT / ALT / HDG, FD, FPV, windshear), `attitude`, `speed` (scale, trend, VMAX, Mach, targets, VLS, α prot, α max,
VSW, VFE next, green dot, F, S, V1, VR...), `altitude` (scale, window, target, baro reference, radio height, vertical
deviation), `verticalSpeed`, `tcas` (RA zones), `heading`, `guidance` (FD bars, FPV / FPD, yaw bar), `fma` (5 columns
× 3 lines: text, colors, boxes, flashing, span), `fctlMessage`, `landingSystem` (LOC / G/S, ILS data, course, markers,
flags). Colors and states are names, every flag a named boolean, flashing items carry a `...FlashOff` boolean (the off
phase, timed by Systems). **Every field, its unit and meaning, the conventions and an example session:
[DISPLAY-STREAMS.md](DISPLAY-STREAMS.md).**

## Compatibility

The **Plugin API** has its own version, `MAJOR.MINOR.PATCH`, starting at **1.0.0**:

- **PATCH** (1.0.0 → 1.0.1): datarefs added (or made writable).
- **MINOR** (1.0.x → 1.1.0): functions or services added (for example weather).
- **MAJOR** (1.x → 2.0.0): a rewrite that breaks older plugins. Not planned: the API only grows, nothing is ever removed.

| Plugin API | Added |
| --- | --- |
| 1.0.0 | The plugin ABI, datarefs, remote axes |
| 1.1.0 | `deviceId` in each device's settings (C#: `DeviceSettings.DeviceId`): the device's stable id, to store per-device data |
| 1.1.1 | Datarefs `gear.{nose,left,right}.doorPosition` and `.transit`, `hyd.rat.turbineRpm`, `hyd.rat.turbineAngleDeg` |
| 1.1.2 | Datarefs `mip.gear.leverSolenoid` (L/G lever locked DOWN), `ctl.sidestickSolenoid.capt` / `.fo` (sidestick locked in neutral, AP engaged) |
| 1.1.3 | `instructor.sim.paused` writable (1 pause, 0 resume, as the IOS PAUSE / PLAY; the value stays the simulator's state); `instructor.simRate` (writable before too) documented for clients: 1, 2, 4 or 8, any other value refused |
| 1.1.4 | Datarefs `ped.mcdu<n>.key.blank1` / `blank2`: the two unlabeled MCDU keys (upper function row right of DATA, and right of AIRPORT), momentary like the other keys |
| 1.1.5 | Datarefs `ped.mcdu<n>.subsystem.fmgc` / `aids` / `cfds` / `atsu`: select an MCDU MENU system directly (as MCDU MENU then its line select key), for ARINC MCDU hardware without an MCDU MENU key |
| 1.1.6 | Datarefs: failures `failures.elec.idg1Disc` / `idg2Disc` (IDG disconnected; 0 reconnects, in flight too), `failures.fire.*BottleDischarged` (fire bottles discharged; 0 refills), `failures.wshld.birdSplatL` / `R` and the decals `wshld.birdSplatL` / `R` |
| 1.1.7 | Datarefs: failures `failures.autoFlt.athrLock` (A/THR lost by the instinctive disconnect pb held > 15 s) and `failures.fctl.sidestickCaptLock` / `FoLock` (sidestick deactivated by the other takeover pb held > 40 s); `ground.externalTow` (read only: a tug that is not ours, X-Plane pushback or BetterPushback) |
| 1.1.8 | Datarefs per source for display gateways: ADR CAS / TAS / SAT / TAT / standard and baro-corrected altitude (own side, and both sides: `.baroAltitudeCaptFt` / `.baroAltitudeFoFt` with `.baroReferenceCaptHpa` / `.baroReferenceFoHpa`) / baro reference / V/S and IR pitch / roll / V/S / ground speed / lateral acceleration per ADIRU (`adirs.adr<n>.*`, `adirs.ir<n>.*`, with the ADR / IR pb states `.pbOff`); FG armed modes `fg.lateralArmed` / `fg.verticalArmed`, `fg.athrMode`, `fg.approachCapability`, `fg.appNav`, `fg.landMode`, FD per side `fg.fd.capt` / `fo.*`; `fac.vfeNextKt`, `fac.sideslipDeg`, `fac.betaTargetDeg`; `radio.mmr<n>.locValid` / `gsValid`; FADEC thrust limit mode and N1 limit, lever N1, FADEC powered, nacelle temperature; bus voltages `elec.bus.<bus>.volts`, `elec.essTr.inputPowered`; hydraulic reservoirs and pump LO; bleed, pack, trim air, hot air and ram air valves, both cabin safety valves (`press.safetyValve1` / `press.safetyValve2`, `press.safetyValve` the more open), the six avionics ventilation valves (`vent.inletValve`, `vent.extractValve`, `vent.skinExchInletBypassValve`, `vent.skinExchOutletBypassValve`, `vent.skinExchIsolationValve`, `vent.aircondInletValve`), their failures (`failures.vent.skinExchInletBypassValve`, `.skinExchOutletBypassValve`, `.skinExchIsolValve`, `.aircondInletValve`) and the safety valve failures `failures.press.safetyValve1Open` / `safetyValve2Open` (replacing `failures.press.safetyValveOpen`), pack flow ratio, CPC landing elevation; `fwc.alerts` (the E/WD warnings and cautions as JSON) and `fwc.alertCount`; the SD time `eis.sdUtc` / `eis.sdUtcSeconds`. Writable absolute FCU / EFIS settings: `glare.fcu.hdgValue`, `glare.efisCapt` / `efisFo.baroHpa` / `.baroInHg` (as the knob turned to that value) |
| 1.1.9 | Datarefs: FAC single-channel failures `failures.fctl.fac1` / `fac2` `YawDamper` / `RudTrim` / `RudTrvLim`; FQI degraded mode `fuel.fqiDegraded`, `fuel.fqiDegradedTanks` and its failures `failures.fuel.fqiProbe*` / `fqiCadensicon*`; the refuel / defuel panel 800VU `ground.refuelPanel.*` (switches writable, lights and displays read only); the cockpit printer `pedestal.printer.slew.pressed`, `printer.powered`, `printer.jobCount`; CFDS `failures.cfds.cfdiu`; the older ADIRS panel with the CDU `overhead.adirs.cdu.*` (option `.installed`, DATA / SYS selectors, keys 0–9 / CLR / ENT, display, lights) and `overhead.adirs.ir1` / `ir2` / `ir3.align`; QFE option `efis.qfe.installed`, `glare.efisCapt` / `efisFo.baroQfe`; landing capability `fg.landingInop`, `fg.locCaptureAssist`; GLS option `radio.gls.installed`, `radio.mmr1` / `mmr2.gls`; takeoff runway condition `perf.to.condition` / `depthMm` / `rwycc` / `limiting`; EGPWS obstacles `gpws.obstacleDatabase`, `gpws.obstacles`, `gpws.obstacleAlert` |
| 1.1.10 | Datarefs: the APU external panel 108VU `ground.extPwrPanel.apuShutOff` (APU SHUT OFF pb, momentary) and `ground.extPwrPanel.apuFire` (APU FIRE light) Datarefs: ROW / ROP (runway overrun prevention) `rops.installed` (the aircraft option, writable), `rops.messages`, `.runway`, `.ldaM`, `.dryLandingM`, `.wetLandingM`, `.ropStopM`, `.lost` and the failure `failures.rops.rowRop`; display stream fields `flags.ifWetRwyTooShort` / `rwyTooShort` / `maxBraking` / `maxReverse` ([DISPLAY-STREAMS.md](DISPLAY-STREAMS.md)). ROW / ROP Step 2+: `rops.standard` (writable: 0 Step 2, 1 Step 2+), `rops.runwayCondition` (0 none, 1 DRY, 2 WET), the runway condition selector `mip.rowRop.runwayCondition` (0 WXR, 1 WET, 2 DRY), the ROW/ROP pushbutton `overhead.rowRop` (`.pressed`, `.off`), `rops.messages` bit 16 (amber RWY TOO SHORT) and the display stream field `flags.rwyTooShortAmber`. A320neo: `aircraft.airframe` (1 A320ceo, 2 A320neo), `aircraft.engineType` 3 (CFM LEAP-1A), `fg.athrMode` 14 (MAN GA SOFT), the centre tank transfer valves `fuel.ctrXfr.left` / `right` and their failures `failures.fuel.ctrXfrL` / `R`, the cockpit foot heaters `overhead.airCond.heaterCapt` / `heaterFo` and `aircond.footCaptTempC` / `footFoTempC`; failures `failures.eng.*` of the LEAP-1A (`fadecBlower`, `fanCowl`, `fuelLeak`, `oilChip`, `oilFilterPartly`, `fuelFilterPartly`, `tipCtl`, `ovthrProt`, engines 1 / 2), `failures.bleed.eng1LeakLoopB` / `hpValve1Open` / `engAntiIce1Mon` / `engAntiIce1Regul` (and engine 2), `failures.antiIce.iceDetector1` / `2` Datarefs: A320neo equipment items (writable options): `fmgc.fls.installed`, `dbus.installed`, `atsaw.installed`, `wxr.hazard.installed`, `oxygen.secondBottle.installed`, `ddrmi.installed`. FLS: `fmgc.fls.capability`, `.anchor`, `.slopeDeg`, `.courseDeg`, `radio.mmr1.flsLoc` / `flsGs` (and `mmr2`), failures `failures.radio.fls1` / `fls2`. DBUS (digital backup speed / altitude): `mip.bkupSpdAlt.capt` / `fo` (`.pressed`, `.on`), `dbus.speedKt`, `dbus.fault`, failure `failures.nav.bkupSpd`; display stream fields `speed.backup`, `speed.mach.backupThousandthsDigit`, `altitude.gps` ([DISPLAY-STREAMS.md](DISPLAY-STREAMS.md)). ATSAW (ADS-B IN): `mip.trafficSelector.capt` / `fo` (`.knob`, `.pull`, `.push`), `atsaw.trafCapt` / `trafFo`, `atsaw.fltIdCapt` / `fltIdFo`, `atsaw.highlightCapt` / `highlightFo`, `atsaw.selected`, `atsaw.trafficCount`, `atsaw.active`, failure `failures.nav.adsBTraf`. Second cockpit oxygen bottle: `oxygen.crewBottle2Psi`, failure `failures.oxy.crewRegulator2`. `pedestal.wxr.mode` 2 is WX+T+HZD with the hazard prediction. OANS (the airport moving map on the ND, an aircraft option fitted by default): `oans.installed` (writable), `oans.capt.range` / `oans.fo.range` (the ZOOM range, NM), `oans.capt.shown` / `oans.fo.shown`, `oans.airport`, `oans.state`; the EFIS range `glare.efisCapt` / `efisFo.ndRange` -1 .. -5 = the ZOOM ranges (0..5 unchanged: classic rotary hardware keeps working), `.ndRangeEncoder` (the OANS panel's endless range knob) and the range lights `.ndRangeLight10` .. `.ndRangeLight320` / `.ndRangeLightZoom`; the OANS cursor control devices `ccd.capt` / `ccd.fo` `.moveX` / `.moveY` (movement counters), `.validate` / `.escape` (momentary), `.cursorX` / `.cursorY` / `.menu`; failure `failures.nav.arptNav`, C/Bs `cb.121vu.2fx` / `37wt` / `38wt`. BUSS (the A320ceo backup speed scale with all three ADRs OFF, an equipment item fitted on the ceo; the DBUS replaces it): `buss.installed` (writable), `buss.active`, `buss.captZone` / `buss.foZone`; display stream fields `speed.buss.shown`, `.ratio`, `.redSlowTop`, `.vls`, `.amberFastBottom`, `.redFastBottom`, `.target`, `altitude.gpsBussLabels` ([DISPLAY-STREAMS.md](DISPLAY-STREAMS.md)). The backup speed is one equipment choice: `backupSpeed.type` (writable: 0 none, 1 BUSS, 2 reversible BUSS with the BKUP SPD/ALT pbs, 3 DBUS; the DBUS locked on the A320neo), with `buss.installed`, `buss.reversible.installed` and `dbus.installed` as writable views. Failure `failures.wxr.stab` (weather radar antenna stabilization, WXR STAB on the ND) |
| 1.1.11 | Datarefs: the external power panel 108VU lights `ground.extPwrPanel.extPwrAvail` (EXT PWR AVAIL, amber: the GPU plugged in and within limits) and `ground.extPwrPanel.extPwrNotInUse` (EXT PWR NOT IN USE, white: the GPU plugged in but not supplying the aircraft), and its LIGHT TEST pushbutton `ground.extPwrPanel.lightTest` (momentary) |
| 1.1.12 | Signals: type `signal`, an action with no value, listed with the datarefs but never read or written; sent with the WebSocket `signal` op or HTTP `POST /api/signal` ("Signals" above). The performance calculators as datarefs: inputs `perf.calc.takeoff.*` / `perf.calc.landing.*`, signals `perf.calc.takeoff.compute` / `perf.calc.landing.compute`, results `perf.calc.takeoff.result.*` (with `greenDotKt`, the green dot for the takeoff weight) / `perf.calc.landing.result.*`. HTTP compute reply: `takeoff.greenDotKt` ISIS BARO option `isis.hpaOnly` (writable: hPa only). Cockpit foot heating as one choice `footHeating.type` (writable: 0 none, 1 pedal foot warmer, 2 AIR COND foot heaters; the warmer refused while `atsaw.installed`), with the writable views `aircond.footHeaters.installed` and `footWarmer.installed`; the FOOT WARMER switches `mip.footWarmer.capt` / `fo` and outputs `footWarmer.captPlateTempC` / `foPlateTempC`, `footWarmer.captHeating` / `foHeating`; `overhead.airCond.heaterCapt` / `heaterFo` are 3-position switches (0 OFF, 1 LO, 2 HI); C/B `cb.122vu.1dr.fitted`. `overhead.rowRop` moved to the panel "Overhead / SURV 21VU". `fwc.aural.voice` 69 = AUTOBRAKE OFF. |
| 1.1.13 | Axis functions `ctl.axis.captBrakes` / `foBrakes` (one axis for both toe brakes of one pilot). State datarefs for display gateways: SD values `elec.idg1` / `idg2.oilTempC`, `engine1` / `engine2.vibN1` / `.vibN2`, `aircond.pack1` / `pack2.outletTempC` / `.compressorOutletTempC`, `apu.bleedPressurePsi`; the ILS course of each MMR `radio.mmr1` / `mmr2.courseDeg`; the FMGC gross weight `fmgc.gwKg`; IAE EPR `engine1` / `engine2.epr`, `.eprTla`, `.eprCommand` and `fadec.eprLimit`; `fg.ap1.engaged` / `fg.ap2.engaged`; `glare.efisCapt` / `efisFo.lsSelected`; `glare.fcu.spdDashed` / `hdgDashed` / `vsDashed`; `gpws.terrStby` / `terrStbyMemo`; `engine1` / `engine2.hpFuelValve`, `.startValve`, `.reverser.unlocked`; the fire detection loops `fire.eng1` / `eng2` / `apu.loopA` / `loopB.fire` / `.fault`; `gear.nose` / `left` / `right.uplockLocked`; and the raw fault states of the systems (`elec.*.fault`, `engine1.*` FADEC / EIU reports, `fire.*`, `fctl.*`, `fac.fac1` / `fac2.fault`, `radio.ra1` / `ra2.fault`, `radio.mmr1` / `mmr2.ilsFault` / `gpsFault`, `fmgc.gpsPositionDisagree`, `adirs.static*.fault`, `atc.xpdr1` / `xpdr2.fault`, `tcas.fault`, `rcdr.*.fault`, `antiIce.*`, `bleed.*`, `aircond.acsc1` / `acsc2.operative`, `aircond.*.fault`, `vent.*.fault`, `press.cpc1` / `cpc2.fault`, `fuel.apuLpValve.fault`, `hyd.*.overheat`, `hyd.rat.fault`, `brakes.*`, `wheel.nws.fault`, `lg.*`, `fws.fwc1` / `fwc2` / `sdac1` / `sdac2.fault`, `fcu.channel1` / `channel2.fault`; see [DATAREFS.md](DATAREFS.md), panels "State (values)" and "State (faults)"). One bool per fuel alert condition `fuel.alert.*` (`fuel.alert.fqiCh1Fault`, `fuel.alert.lTkPump1LoPr`...); the `fuel.alerts` bit mask is removed (an int could not hold all its bits). Kind `analog` (not `encoder`) for the absolute settings `glare.fcu.hdgValue`, `glare.efisCapt` / `efisFo.baroHpa` / `.baroInHg` and `ground.refuelPanel.preselectedKg`: `encoder` is only a click counter; `baroHpa` / `baroInHg` keep the reference through ANN LT TEST. Momentary pushbuttons: every press is seen at least once as 1 by `get`, subscribers and plugins. |
| 1.2.0 | `instructor.stateRestored` (read only, +1 at the end of every state restore Systems applies: IOS situation load, start-up recovery, IOS preset, reposition, air start, ENROUTE jump, aircraft change); Hardware then writes again each plugin's last write of every cockpit control position (switches, selectors, latching pushbuttons, analog settings; not momentaries, `ctl.*` axes and buttons, encoders, knob settings such as `glare.fcu.hdgValue`, options, nor the controls the IOS set-up asks to match: `pedestal.flaps.lever`, `mip.gear.lever`, `pedestal.thrust.lever1` / `2`, `pedestal.speedBrake.lever`, `pedestal.parkingBrake.set`, `pedestal.engine.master1` / `2`). Sync callbacks: the host function `register_sync(context, callback, user)` at the end of the host table (`NVAN_HW_HOST_HAS_REGISTER_SYNC(host)`), called on the plugin thread with `NVAN_HW_SYNC_CONNECTED` (after `on_systems_changed(1)`) or `NVAN_HW_SYNC_STATE_RESTORED` (after the replay); C#: `Datarefs.OnSyncRequested` / `DeviceContext.OnSyncRequested` (`SyncReason`); `instructor.syncAfterRestore` (read only bool, Systems' setting "Sync hardware after a state load", on by default): when 0 Hardware neither writes the positions again nor calls the sync callback with `NVAN_HW_SYNC_STATE_RESTORED` (the counter still increments; `NVAN_HW_SYNC_CONNECTED` unaffected) |
| 1.2.1 | Aircraft option `rcdr.cvr.recordingTimeOption` (writable int, minutes: 120 CVR 120 min, the default, or 30 CVR 30 min; with 30 the CVR TEST tone `rcdr.cvr.testTone` is continuous while the pb is held, with 120 a short tone then a beep every 4 s). Cabin (CIDS): `cids.cabin.fwdEntryLights` / `aftEntryLights` / `lavLights` (light levels 0 .. 1) and `cids.cabin.smokeAlert` (lavatory smoke indications in the cabin until SMOKE RESET). FAP controls and indications: `cids.fap.lights.fwdEntry` / `aftEntry` (0 OFF, 1 DIM 2, 2 DIM 1, 3 BRT), `cids.fap.lightsMain` (LIGHTS MAIN ON/OFF, momentary), `cids.fap.lavMaint` (LAV MAINT, alternate action), `cids.fap.smokeReset` (SMOKE RESET, momentary), `cids.fap.smoke.lavSmoke` / `lavDetFault`, `cids.fap.water.preselectPct` (25 / 50 / 75 / 100) |
| 1.2.2 | New aircraft options (writable bool, panel "Aircraft options"; set the option as Systems' Settings tab does, never changed by a situation): `fg.fmaEnhancement.installed` (FMA enhancement, mod P7790: the triple click at once on most FG mode reversions), `fg.apFdTcas.installed` (AP/FD TCAS mode), `signs.noPed.installed` (the SIGNS panel's NO PORTABLE ELEC DEVICE switch instead of NO SMOKING: NO PED memo, NO MOBILE cabin signs), `autobrake.offAlert.installed` (autobrake disengagement awareness: AUTO BRAKE OFF voice, MASTER CAUT and single chime), `fuel.centerTransfer.installed` (centre tank transfer valves and jet pumps, mod J3527, instead of the CTR TK pumps), `aircond.packControllerK9965.installed` (older pack controllers: PACK FAULT / OVHT also at 230 °C four times in a flight). Read only: `cids.fap.starting` (the CIDS director is starting, about 4 minutes after a power-up with normal power) |
| 1.3.0 | Device panels laid out by the plugin: a device type's `"layout"` blocks (Markdown, images, sections, separators, settings and remote axes placed anywhere; C#: `DeviceTypeInfo.Layout`, `PanelBlock`), the plugin card's `"info"` (Markdown, website, support, logo; C#: `PluginInfo.Details`), images from the plugin's resources (`resource` at the end of the plugin table; C#: `PluginInfo.Resources`) or data URIs, live text with `set_text` at the end of the host table (`NVAN_HW_HOST_HAS_SET_TEXT(host)`; C#: `DeviceContext.SetText`). Remote axes on any writable analog dataref (`NVAN_HW_HOST_HAS_DATAREF_AXES(host)`; C#: `ReportRemoteAxis` with a dataref path, `DeviceContext.DatarefAxesSupported`). Dataref `failures.hyd.ratExtended` (RAT extended; clear = stowed) |
| 1.3.1 | HF 1 / HF 2 radios: `radio.hf1` / `hf2` `.active` / `.standby` ("8.879", MHz with the kHz digits; "" when not fitted), `.tuneActiveKhz` / `.tuneStandbyKhz` (writable, for external RMPs: kHz 2800..23999, MHz accepted), `.amMode` (writable: 1 AM, 0 SSB), `.transmitting`; the aircraft option `radio.hf2.installed` (writable bool, fitted by default), the C/B `cb.121vu.1re2.fitted`; failures `failures.radio.hf1` / `hf2` / `hf1StuckTx` / `hf2StuckTx`. GPS failures `failures.nav.gpsJamming`, `failures.nav.gpsSpoofingFast`, `failures.nav.gpsSpoofingSlow`. Failure `failures.autoFlt.athrNoRearm` (A/THR cannot be rearmed until airborne or both FDs reset). `water.quantityL` and `waste.levelL` writable (the level set at once, clamped). DCDU lines `mip.dcdu1` / `dcdu2` `.line01..line09` `.text` / `.color` / `.reverse` are now 28 characters (were 30): line01 the header (time / station 0-19, status 20-27), line02..06 the message (24 large characters in 0-23, 24-27 blank), line07..09 the lower area (prompts 0-6 and 21-27, center 7-20). `failures.hyd.ratExtended` (1.3.0) now listed in DATAREFS.md |
| 1.3.2 | `ped.mcdu1.brightness` / `ped.mcdu2.brightness` writable (0..1: 0 turns the screen off as DIM does, above 0 turns it on again through its power-up test as BRT does), for hardware with a brightness knob |
| 1.3.3 | ROW / ROP MCDU standard: `rops.standard` 2 (runway condition and ROW/ROP ON/OFF on the MCDU, no selector nor pushbutton), `rops.runwayCondition` also 3 COMP SNOW, 4 SNOW/SLIP, 5 WATER/SLUSH, 6 ICE; read only `fmgc.perf.rwyCondition` (the MCDU's runway condition) and `fmgc.surv.rowRop` (MCDU SURV CONTROLS ROW/ROP ON/OFF). Aircraft option `signs.seatBeltsAuto.installed` (writable bool: SEAT BELTS switch OFF / AUTO / ON; off by default, `overhead.signs.seatBelts` 1 and 2 both ON). Pushback: `ground.pushback.state` 9 (the ground crew asks for the external power disconnection; `ground.gpu.connected` = 0 goes on) and 10 (waiting for the parking brake set before connecting the tug), read only `ground.pushback.crewVoice` (the ground crew's phrase on the interphone). Failure `failures.press.windowBlowout` (a cabin window blown out: rapid decompression). Read only `perf.calc.takeoff.result.engOutAccFt` (the takeoff calculator's engine-out acceleration altitude, ft) and the warning `engOutAccNotAchievable` in `perf.calc.takeoff.result.warnings` |
| 1.3.4 | Aircraft option `fire.setwa.installed` (writable bool, panel "Aircraft options"): single engine taxi without APU (SETWA); off by default. When fitted, the engines' fire bottles 2 stay available on batteries only |
| 1.3.5 | Aircraft option `aircond.cargoHeat.installed` (writable bool, panel "Aircraft options"): cargo heating; off by default (22VU CARGO VENT panel), on: 22VU CARGO HEAT panel (HOT AIR, FWD / AFT temperature selectors). Internal datarefs are no longer listed (the cabin FAP `cids.fap.*` until the FAP is released, pushback tuning `ground.pushback.debug.*`, `wxr.debug.pattern`) |
| 1.3.6 | Flight Attendant Panel (FAP) program published: every `cids.fap.*` dataref is listed (panel "CIDS / FAP (cabin)"): cabin calls, evacuation, lights, cabin temperature (zone actual / selected / target / limits, trim `tempTrimFwd` / `tempTrimAft`), water / waste (quantities, preselection, `water.depressurize`, `water.noPressure`, messages), lavatory smoke and detector faults, SYSTEM INFO messages (`info.cidsMessages`, `info.iceMessages`), `inFlight`, `evacCmdLight`. Door / slide bottle pressures `doors.<door>.slidePressureLow` / `doorPressureLow`. Passenger cabin per variant: `aircraft.passengerSeats` (A320ceo 180, A320neo 186), the fourth cabin zone `ground.load.pax.target.od` (writable) / `load.pax.od`; `ground.load.paxTarget` and the zone targets take the loaded cabin's limits. DRAIMS radio / audio units (option): `ped.draims1` / `ped.draims2` screen contents (`page`, `rowN.left` / `center` / `right` / `rx`, `boxN.label` / `value`, `message`), key lights, `on`, `navAudio`, `voice`. New failures (writable `failures.*`): cabin (`water.depressurized`, `waste.llt` / `lls` / `lav<A|D|E>WaterValve` / `lav<A|D|E>Power`, `ice.drainMastFwd` / `Aft`, `com.cids1Internal` / `cids2Internal` / `cidsTopLine` / `deuA` / `deuBHandset` / `deuBNoHandset` / `deuBServicePanel` / `fap` / `pram`, `fire.lavDSmoke` / `lavESmoke` / `lavDDet` / `lavEDet`, `door.slideBottle<FwdL|FwdR|AftL|AftR>` / `doorBottle<...>`, `aircond.zoneSensorFwd` / `Aft`), engines and their systems (`eng.*` FADEC, fuel and oil sensors, reversers, hot air detection; `bleed.eng<n>Bts<A|B|Disagree>` / `eng<n>FanDuctBurst`, `fuel.idg<n>Cool`, `fuel.loLvlDet`, `fg.softGa`) and their indications `fuel.alert.idg<n>CoolFault` / `loLvlDetFault` |
| 1.3.7 | Fleet options (writable, panel "Aircraft options"; saved as the installation's choice): `fg.athrOverspeed.installed` (A/THR in overspeed), `fg.alphaFloorNoTogaLock.installed` (alpha floor without TOGA LK), `fac.vfeNext20000.installed` (VFE NEXT on the PFD below 20 000 ft; 0: 15 000 ft), `pfd.metricAlt.installed` (PFD metric altitude), `fac.stopRudderInputPfd.installed` (STOP RUDDER INPUT on the PFD), `fuel.inerting.installed` (fuel tank inerting system, fitted by default; read only `fuel.inerting.active` / `fuel.inerting.fault`). GLS option: the RMP GLS key `pedestal.rmp<n>.gls.pressed` / `.on`. Read only `vent.ductTempC` (avionics duct temperature) and `engine1.coolingS` / `engine2.coolingS` (engine pre-start cooling time, s; 0 none). `ped.draims<n>.page` 10: a whole-page message (text in `row2.center`). New failures (writable `failures.*`): `adirs.adiru<n>DelayMaint` / `cduFault` (ADIRS CDU), `atsu.aoc` / `atc`, `eng.fuelContamination`, `eng.hotAirLeak<n>`, `eng.starterShaftShear<n>`, `eng.bowedRotorProt<n>`, `eng.startPressSensor<n>`, `eng.pmv<n>`, `eng.fuelReturnValveOpen<n>` / `fuelReturnValveSensor<n>` (`eng.fuelReturnValve<n>` is the valve failed closed), `fctl.splr<n><L|R>Runaway`, `fuel.inertingCsas` / `inertingIggs`, `nav.adsBRptg<n>`, `radio.gls<n>`, `radio.ra<n>Bias`, `radio.rmp<n>AmuLink` |
| 1.3.8 | `overhead.rcdr.gndCtl.pressed` is now a momentary pushbutton (as the real RCDR GND CTL): each press alternates ON / AUTO, the state is `overhead.rcdr.gndCtl.on` (it was a latched pb-sw written 1 / 0); map it as hold / momentary. Cabin effects for home cockpit smoke machines and foggers: read only `cabin.effects.smoke` (0 none, 1 medium, 2 high: dense smoke) and `cabin.effects.fog` (1 during the fog of a rapid decompression). New failure `failures.fire.cabinSmokeDense` (dense smoke filling the cockpit and the cabin). `ground.wheelChange` now changes every wheel, intact ones too |
| 1.3.9 | Weather radar WEATHER AHEAD: the aircraft option `wxr.weatherAhead.installed` (writable; off on the A320ceo by default, always on on the A320neo) and read only `wxr.weatherAhead` (the amber WEATHER AHEAD message on both NDs); `fwc.aural.raas` word 129 = the WEATHER AHEAD aural. FAP CABIN PROGRAMMING: writable `cids.fap.nonSmokerAircraft` (non smoker A/C mode, on by default: the cabin NO SMOKING signs stay on with the switch at AUTO) and `cids.fap.nonSmokerBoundaryRow` (last non smoker seat row, 0-29) |
| 1.4.0 | **Adjustable failures** (see [Failures](#failures)): `failures.<x>.level` (writable float, how much of the failure in its own unit) for the 71 failures that have one, `failures.<x>.useLevel` for the four whose default is not a number; what an engine or APU fire damages: `failures.fire.eng1` / `eng2` / `apu` `.damage`, `.damageItems`, `.damagePace`, `.damageDone`, `.clearAll`. The catalog (`catalog` op, `GET /api/datarefs`, C# `DatarefInfo.Attributes`) lists each failure's `"attributes"`. Aircraft option `antiIce.iceDetection.installed` (writable; ice detection system, fitted by default); `failures.antiIce.iceDetector1` / `2` now act on every aircraft with it. New failures (writable `failures.*`): `eis.duCaptPfdBrightness` / `duCaptNdBrightness` / `duUpperEcamBrightness` / `duLowerEcamBrightness` / `duFoNdBrightness` / `duFoPfdBrightness` (a display unit too dim), `radio.ilsGndLoc` / `ilsGndGs` / `ilsGnd` (the ILS ground station in use off the air), `lg.downlockNose` / `downlockLeft` / `downlockRight`, `brakes.dragging1` .. `dragging4`, `eng.hungStart<n>`, `eng.hotStart<n>`, `eng.oilLeak<n>`, `eng.seized<n>`, `eng.fadecDead<n>`, `fctl.thsRunawayUp` / `thsRunawayDn`, `hyd.ratSolenoid1`, `bleed.xbleedAuto`. `failures.brakes.antiSkid` now also loses the nose wheel steering. [DISPLAY-STREAMS.md](DISPLAY-STREAMS.md) lists every field of the PFD stream |
| 1.5.0 | More device panel blocks: `Card`, `Row`, `Tabs`, `Buttons`, `Switch`, `Choice`, `Number`, `TextInput`, `Dataref`, `Value`, `Status`, `Gauge`, `Progress`, `Notice`, `Steps`, `Table` (C#: `PanelBlock`, `PanelButton`), axes with marks whose calibrated value goes to the plugin, `label` on axes, settings with `live` that do not open the device again. Host functions `panel_set_number` / `panel_set_text` (`NVAN_HW_HOST_HAS_PANEL_SET(host)`; C#: `DeviceContext.Set`) and `on_panel_event` at the end of the plugin table (C#: `DeviceContext.OnPanelEvent`). A320neo with PW1100G-JM: `aircraft.engineType` 4. ENG DUAL COOLING pushbutton (this engine only, no effect with the others): `overhead.eng.dualCooling.pressed` (writable) and its light `overhead.eng.dualCooling.on`. New failures of this engine (writable, engine 1 and 2): `failures.eng.bufferAirClosed` / `bufferAirOpen` / `bufferCheckValve` / `fuelHeating` / `heatExchgrClog` / `heatSys` / `heatSysDegraded` / `oilSys` / `shaft` / `stage6Bleed` / `startBleedValve` / `turbCool` + `1` / `2`. `ground.fuel.instant` now also works in flight. Everything of 1.4.0 works unchanged |

Each plugin declares the **minimum** Plugin API it needs (and a maximum only after a drastic change). It works on every
product version that provides that API or later within the same MAJOR. NVAN may also mark specific versions compatible
or not.

Declare it in the manifest (`"minPluginApi": "1.0.0"`, optional `"maxPluginApi"`, excluded; the default minimum is
1.0.0). With the C# helper:

```csharp
new PluginInfo("com.example.panels", "Example panels", "1.2.0") { MinPluginApi = "1.0.0" }
```

Hardware checks the range when it loads the plugin: a plugin needing a newer Plugin API than the installed product
provides is not started and shows "Not compatible with this version" (its users update the product, or keep an older
plugin release). Plugins installed from the Plugin Marketplace are also checked by NVAN's server after every product update,
and disabled (kept installed) while it says they are not compatible.

The binary ABI number in `nvan_hardware_plugin.h` (`NVAN_HW_ABI_VERSION`, 2) is the struct layout version, separate from
the Plugin API version: functions are only added at the end of the tables, so check that the host has one before calling
it (for example `NVAN_HW_HOST_HAS_REMOTE_AXIS(host)`, `NVAN_HW_HOST_HAS_REGISTER_SYNC(host)`, `NVAN_HW_HOST_HAS_SET_TEXT(host)`;
the C# helper does it for you: `ReportRemoteAxis`, `OnSyncRequested` and `SetText` return false on an older Hardware).
A plugin built with an older header loads unchanged on a newer Hardware, and a newer plugin's extra manifest members
(`"layout"`, `"info"`) and plugin table entry (`resource`) are ignored by an older Hardware.
