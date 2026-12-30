/*
 * NVAN A320 Professional - Hardware plugin ABI, version 2.
 *
 * Copyright (c) 2026 NVAN. Licensed under the MIT License. See LICENSE in the SDK root.
 *
 * A Hardware plugin is a native shared library (.so on Linux, .dll on Windows, x86-64) that exports ONE function,
 * nvan_hw_plugin_entry. The Hardware program runs every plugin in its own helper process (HardwarePluginHost), so a
 * plugin that crashes or hangs never takes Hardware down: the process is restarted on its own.
 *
 * Install: copy the library into the "plugins" folder next to the Hardware executable (plugins/<name>.so|.dll or
 * plugins/<name>/<name>.so|.dll). Hardware picks it up within 2 seconds; its log is in Hardware's Plugins tab.
 *
 * Datarefs: every cockpit control, light, display and aircraft state is a dataref, named by a path
 * ("glare.fcu.ap1.pressed", "overhead.elec.bat1.pressed", "glare.fcu.altWindow"...). The plugin itself reads, writes and
 * follows the datarefs it needs through the host functions below; nothing is bound in Hardware. Which datarefs a
 * button, light or display uses is the plugin's choice: its own settings or configuration window (open_config) can
 * offer them from the catalog (host->catalog).
 *
 * Rules (summary):
 *  - Strings are UTF-8 and NUL-terminated. Strings the host passes in are valid only during that call: copy them.
 *    The manifest string the plugin returns must stay valid until shutdown() returns.
 *  - Every function of nvan_hw_plugin_api except open_config is called from ONE host thread (the plugin thread),
 *    never concurrently, so a plugin needs no locking for state touched only from those functions. open_config is
 *    the exception: it runs on its own thread, concurrently with the others (see open_config below).
 *  - Thread safety of the host: every function of nvan_hw_host_api is thread-safe and never blocks (it queues the
 *    request or reads a cache): it may be called from any thread (the plugin thread, open_config, the plugin's own
 *    reader threads) from the moment nvan_hw_plugin_entry is called until shutdown() returns. Writes, presses and
 *    subscriptions made from one thread reach Hardware in the order they were made.
 *  - Values are absolute (a switch's position, a knob's value), never deltas.
 *  - Do not block: update() runs every update interval (manifest "updateIntervalMs"); a call that does not return
 *    for 3 seconds makes Hardware kill and restart the plugin process.
 *  - Reconnection: Systems may restart or the network may drop at any time. Subscriptions survive it on their own
 *    (values become "not valid", then every value is delivered again). Writes made while Systems is not connected
 *    are dropped after 3 s: write the state of your switches again in on_systems_changed(1).
 *  - A plugin process that ends (crash, hang, restart, disabled) has every press it was holding released by Hardware.
 *  - Compatibility: structures only grow at the end. struct_size tells the reader which fields exist.
 *    abi_version is the major version: a plugin built for another major version is refused.
 *    Version 2 renamed two members to American spelling on 2026-11-14 (catalogue -> catalog,
 *    on_catalogue_changed -> on_catalog_changed) without bumping the version: names are not part of the binary
 *    interface and the layout is unchanged, so a library built from the older header still loads.
 *    The host table grew on 2026-11-16 (remote_axis, at its end): check NVAN_HW_HOST_HAS_REMOTE_AXIS(host) before
 *    calling it (an older Hardware has a 96-byte table without it). It grew again with Plugin API 1.2.0 (register_sync,
 *    112 bytes): check NVAN_HW_HOST_HAS_REGISTER_SYNC(host), and with Plugin API 1.3.0 (set_text, 120 bytes): check
 *    NVAN_HW_HOST_HAS_SET_TEXT(host). The plugin table grew with Plugin API 1.3.0 too (resource, at its end: 88 bytes);
 *    an older Hardware reads only the first 80 bytes and never calls it. A plugin built with an older header loads
 *    unchanged. Plugin API 1.5.0: panel_set_number and panel_set_text (136 bytes; NVAN_HW_HOST_HAS_PANEL_SET(host)) and, in the
 *    plugin table, on_panel_event (96 bytes).
 *  - Device panel (Plugin API 1.3.0): a device type may lay out its panel in Hardware with "layout" blocks in the
 *    manifest (Markdown, images, sections, separators, its settings and remote axes where it wants them), update the
 *    text of a Markdown block at run time with set_text(), and show its own images (resource()). The plugin's card in
 *    Hardware's Plugins tab shows the manifest's "info" (long Markdown description, website, support, logo). An older
 *    Hardware ignores "layout" and "info" and shows the panel of before (status, settings, remote axes). Plugin API 1.5.0 adds
 *    cards, buttons, inputs and live elements: what the user does comes to on_panel_event, panel_set_number() and
 *    panel_set_text() change what they show.
 *  - Sync (Plugin API 1.2.0): register a callback with register_sync() to be told when to write the physical state of
 *    your switches again: when Systems (re)connects and after Systems restored a state (an IOS situation, preset,
 *    reposition...). After a restore Hardware has already written again the last value your plugin wrote to each
 *    cockpit control position (latching pushbuttons, switches, selectors, analog settings), except the controls the
 *    IOS asks the user to match (FLAPS, L/G, thrust levers, speed brake, parking brake, ENG MASTERs).
 *  - Remote axes: a lever, stick, pedal or tiller the plugin reads may be reported with remote_axis() (raw value and its
 *    range) instead of writing its ctl.axis.* dataref; since Plugin API 1.3.0 a potentiometer may also be reported on a
 *    writable analog dataref (a temperature selector, a lighting knob); see remote_axis below.
 */
#ifndef NVAN_HARDWARE_PLUGIN_H
#define NVAN_HARDWARE_PLUGIN_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define NVAN_HW_ABI_VERSION 2u

#if defined(_WIN32)
#define NVAN_HW_EXPORT __declspec(dllexport)
#else
#define NVAN_HW_EXPORT __attribute__((visibility("default")))
#endif

/* The manifest and other JSON in C without escaping the quotes: NVAN_HW_JSON({"id": "com.example.panels", ...}). Macros inside
 * are not expanded. (Microsoft's compiler limits one string to 16 KB: embed a longer manifest as a file.) */
#define NVAN_HW_JSON(...) #__VA_ARGS__

/* Log levels for nvan_hw_host_api.log. */
#define NVAN_HW_LOG_DEBUG 0
#define NVAN_HW_LOG_INFO 1
#define NVAN_HW_LOG_WARNING 2
#define NVAN_HW_LOG_ERROR 3

/* Results of open_device. */
#define NVAN_HW_OK 0
#define NVAN_HW_ERROR_UNKNOWN_TYPE (-1)
#define NVAN_HW_ERROR_BAD_SETTINGS (-2)
#define NVAN_HW_ERROR_FAILED (-3)

/* Dataref value types (nvan_hw_dataref_info.type). */
#define NVAN_HW_TYPE_BOOL 0     /* 0 / 1 */
#define NVAN_HW_TYPE_INT 1
#define NVAN_HW_TYPE_FLOAT 2
#define NVAN_HW_TYPE_STRING 3   /* text with a fixed format: "0456", "121.800", "24000" */

/* Dataref kinds (nvan_hw_dataref_info.kind): what the dataref is in the cockpit. */
#define NVAN_HW_KIND_PUSHBUTTON 0
#define NVAN_HW_KIND_SWITCH 1
#define NVAN_HW_KIND_ROTARY 2
#define NVAN_HW_KIND_ENCODER 3   /* a click counter (int, +1 per clockwise click) */
#define NVAN_HW_KIND_ANALOG 4    /* an absolute value: lever, axis, or a setting such as a heading or a baro reference
                                    (glare.fcu.hdgValue, glare.efis*.baroHpa: Encoder before Plugin API 1.1.13) */
#define NVAN_HW_KIND_LIGHT 5
#define NVAN_HW_KIND_SERVICE 6
#define NVAN_HW_KIND_FAILURE 7   /* a failure (bool, 1 = failed), or since Plugin API 1.4.0 one of its attributes (e.g. the
                                  * float "failures.hyd.gLeak.level": unit, range and default in the description) */
#define NVAN_HW_KIND_OUTPUT 8
#define NVAN_HW_KIND_GATE 9

/* Sync reasons (register_sync callbacks). */
#define NVAN_HW_SYNC_CONNECTED 1        /* Systems (re)connected (right after on_systems_changed(1)) */
#define NVAN_HW_SYNC_STATE_RESTORED 2   /* Systems restored a state; Hardware wrote your remembered positions again */

/* A sync callback (register_sync): called on the plugin thread, after the values of that round were delivered. Write
 * the current position of your switches and selectors (read them from the hardware again if you can). */
typedef void (*nvan_hw_sync_fn)(void *user, int32_t reason);

/* One dataref of the catalog. */
typedef struct nvan_hw_dataref_info {
    const char *path;          /* "glare.fcu.ap1.pressed" */
    const char *panel;         /* where it is: "Glareshield / FCU" */
    const char *description;   /* one line for the user */
    int32_t type;              /* NVAN_HW_TYPE_* */
    int32_t kind;              /* NVAN_HW_KIND_* */
    int32_t writable;          /* 1: write_number / write_text / press accept it */
    int32_t momentary;         /* 1: a pushbutton that is 1 only while held: press() it, or write 1 then 0 */
} nvan_hw_dataref_info;

/* Provided by the host. Every function is thread-safe and non-blocking (see the rules above). */
typedef struct nvan_hw_host_api {
    uint32_t struct_size;   /* sizeof(nvan_hw_host_api) of the host */
    uint32_t abi_version;   /* NVAN_HW_ABI_VERSION of the host */
    void *context;          /* pass back as the first argument of every function below */

    /* Writes a line to the plugin's log (Hardware's Plugins tab and plugin-logs/<file>.log). */
    void (*log)(void *context, int32_t level, const char *message);

    /* Connection state of a device and a short text for the device list ("Connected: PoKeys 12345",
     * "Waiting for COM3"...). A device starts as not connected. */
    void (*set_status)(void *context, uint32_t device, int32_t connected, const char *text);

    /* Follows a dataref: returns its id (1, 2, ...; 0 for an empty or over-long path). The same path always gets the
     * same id in this process, so subscribing twice is harmless (one subscription). Its value then comes to
     * on_dataref: the current value as soon as Hardware has it, then every change, "not valid" while Systems is not
     * connected or does not know the path (logged once), and every value again after Systems reconnects or restarts. */
    uint32_t (*subscribe)(void *context, const char *path);

    /* Stops following a dataref (its id stays reserved for the path: subscribe returns it again). */
    void (*unsubscribe)(void *context, uint32_t id);

    /* Writes a dataref: bool (0 / non-zero), int (rounded) or float; a string dataref gets the number as text. The
     * write waits (up to 3 s) until Systems is connected and knows the path; unknown or read-only paths are dropped and
     * logged. A non-zero write of a momentary dataref is held at least 100 ms, then until the plugin writes 0. */
    void (*write_number)(void *context, const char *path, double value);

    /* Writes a string dataref; a numeric dataref gets the text parsed as a number ("1", "0.5", "true"). */
    void (*write_text)(void *context, const char *path, const char *text);

    /* A momentary press: writes 1, then 0 at least 100 ms later (Hardware releases it even if the plugin dies). */
    void (*press)(void *context, const char *path);

    /* The last value delivered for a subscribed path, without waiting: returns 1 and fills *number (NaN for a string
     * dataref) and text (the value as text, cut to text_size bytes, NUL-terminated; either may be NULL), or 0 when
     * there is no value (not subscribed, not received yet, Systems not connected, unknown path). */
    int32_t (*read)(void *context, const char *path, double *number, char *text, uint32_t text_size);

    /* The dataref catalog: an array of *count entries in Systems' order (count 0 until Hardware has received it
     * from Systems). The array and its strings stay valid until the process ends, also after on_catalog_changed
     * brings a newer one: keep the pointer, read it from any thread. */
    const nvan_hw_dataref_info *(*catalog)(void *context, uint32_t *count);

    /* 1 while Hardware is connected to Systems (values and writes flow), else 0. on_systems_changed reports changes. */
    int32_t (*systems_connected)(void *context);

    /* (Since 2026-11-16; check NVAN_HW_HOST_HAS_REMOTE_AXIS(host) first.) Reports a remote axis of a device: a lever,
     * stick, pedal or tiller the plugin reads. `name` identifies the axis on the device ("THROTTLE LEFT"; shown to the
     * user), `function` is the axis function it drives by default ("ctl.axis.thrustLever1", "ctl.axis.speedBrakeLever"...
     * from the catalog, panel "Controls / Axes (hardware)"), `value` its raw reading between `min` and `max` (the axis'
     * own units, e.g. 0..1023; min > max for a reversed axis). By default Hardware sends it flat: the raw range linearly
     * onto the function's range (a lever: 0 = IDLE / RET .. 1 = TO/GA / FULL, no detents, no reverse; a stick -1..1).
     * The user may enable it, per axis, in the device's editor: it is then handled like a joystick axis (any function,
     * end stops, response curve, a lever's detents and reverse zone). Sent to Systems while the device is open; a closed
     * device, or value NaN, releases it (sticks and pedals return to neutral, levers hold). Call it whenever the value
     * changes (more often is harmless: only changes travel). Do not also write the ctl.axis.* dataref.
     * Analog datarefs (Plugin API 1.3.0; check NVAN_HW_HOST_HAS_DATAREF_AXES(host)): `function` may instead be a
     * writable analog dataref of the catalog (kind NVAN_HW_KIND_ANALOG, a number: "overhead.airCond.cockpitTemp",
     * "glare.intLt.integLt"...). Flat by default: the raw range linearly onto the dataref's range (from its description,
     * e.g. "18 to 30"; 0..1 when it gives none). Enabled by the user: end stops and response curve like a joystick axis,
     * the output range editable, and the user may pick another writable analog dataref. Hardware writes the dataref only
     * when the value changes (at most every 20 ms), again after Systems (re)connects and after a state restore; the axis
     * holds its last value when released. An older Hardware ignores an axis whose function is not ctl.axis.*: without
     * NVAN_HW_HOST_HAS_DATAREF_AXES write the dataref yourself (write_number). */
    void (*remote_axis)(void *context, uint32_t device, const char *name, const char *function, double value, double min,
                        double max);

    /* (Plugin API 1.2.0; check NVAN_HW_HOST_HAS_REGISTER_SYNC(host) first.) Registers the plugin's sync callback, called
     * on the plugin thread with NVAN_HW_SYNC_CONNECTED when Systems (re)connects and NVAN_HW_SYNC_STATE_RESTORED after
     * Systems restored a state (an IOS situation load, preset, reposition or jump; Hardware first wrote again the last
     * value the plugin wrote to each cockpit control position, except the controls the user must match). One callback
     * per plugin: a new call replaces it, callback NULL removes it. `user` is passed back as is. Opt-in: a plugin that
     * never registers keeps on_systems_changed only. */
    void (*register_sync)(void *context, nvan_hw_sync_fn callback, void *user);

    /* (Plugin API 1.3.0; check NVAN_HW_HOST_HAS_SET_TEXT(host) first.) Sets the text of the Markdown block with this
     * `key` in device `device`'s panel (a "layout" block {"type": "markdown", "key": ..., "text": ...} of its type):
     * "Connected, firmware 2.3", a live raw value... `markdown` replaces the block's text until the device closes; ""
     * shows the manifest's text again. Only the newest text per device and key travels (call it as often as you like;
     * up to 1 MB). Images in it are "res:<name>" resources of the plugin or data URIs. Ignored for a key no block of
     * the type has. */
    void (*set_text)(void *context, uint32_t device, const char *key, const char *markdown);

    /* (Plugin API 1.5.0; check NVAN_HW_HOST_HAS_PANEL_SET(host) first.) Changes one property of a block of device `device`'s
     * panel: `id` the block's (or the label's, button's, badge's, tab's), `property` "value", "target", "current", "seconds" (NaN = none),
     * "enabled", "visible", "busy" (0 / 1). Everything set during one call of the plugin shows together; only changes
     * travel, the newest value: call it on every update. It never causes an event. */
    void (*panel_set_number)(void *context, uint32_t device, const char *id, const char *property, double value);

    /* (Plugin API 1.5.0.) The same for texts: "text", "title", "state" ("off", "info", "ok", "warning", "fault"), "value" (a text,
     * choice or dataref), "choices" (JSON array of strings) and "rows" (JSON: [{"id": "1", "cells": ["BAT 1", "On"],
     * "state": "ok"}]). Plain text up to 4 KB, rows up to 256 KB. */
    void (*panel_set_text)(void *context, uint32_t device, const char *id, const char *property, const char *text);
} nvan_hw_host_api;

/* Whether the host table has remote_axis (Hardware from 2026-11-16 on). */
#define NVAN_HW_HOST_HAS_REMOTE_AXIS(host) \
    ((host)->struct_size >= (uint32_t)(offsetof(nvan_hw_host_api, remote_axis) + sizeof(void *)) && (host)->remote_axis != 0)

/* Whether the host table has register_sync (Plugin API 1.2.0 on). */
#define NVAN_HW_HOST_HAS_REGISTER_SYNC(host) \
    ((host)->struct_size >= (uint32_t)(offsetof(nvan_hw_host_api, register_sync) + sizeof(void *)) && (host)->register_sync != 0)

/* Whether the host table has set_text (Plugin API 1.3.0 on): that Hardware also lays out "layout" blocks, shows
 * "info", calls resource() and takes remote axes on writable analog datarefs. */
#define NVAN_HW_HOST_HAS_SET_TEXT(host) \
    ((host)->struct_size >= (uint32_t)(offsetof(nvan_hw_host_api, set_text) + sizeof(void *)) && (host)->set_text != 0)

/* Whether remote_axis takes a writable analog dataref as its function (Plugin API 1.3.0 on). */
#define NVAN_HW_HOST_HAS_DATAREF_AXES(host) (NVAN_HW_HOST_HAS_REMOTE_AXIS(host) && NVAN_HW_HOST_HAS_SET_TEXT(host))

/* Whether the host table has panel_set_number and panel_set_text (Plugin API 1.5.0 on): that Hardware also draws the blocks of
 * 1.5.0, calls on_panel_event and does not open the device again when a "live" setting changes. */
#define NVAN_HW_HOST_HAS_PANEL_SET(host) \
    ((host)->struct_size >= (uint32_t)(offsetof(nvan_hw_host_api, panel_set_text) + sizeof(void *)) && (host)->panel_set_text != 0)

/* What the user did on a device's panel (on_panel_event). Strings are never NULL and valid only during the call. */
typedef struct nvan_hw_panel_event {
    uint32_t struct_size;   /* of the host: it only grows at the end */
    uint32_t device;
    const char *id;         /* the button, the input, the live setting's key or the axis' name */
    const char *row;        /* the row's id for a button of a table, else "" */
    double number;          /* a button: 1 pressed (a "hold" button: 0 released); switch 0 / 1, number, calibrated axis; else NaN */
    const char *text;       /* the new text, choice or dataref path; a number formatted invariantly */
} nvan_hw_panel_event;

/* Provided by the plugin (returned by nvan_hw_plugin_entry). */
typedef struct nvan_hw_plugin_api {
    uint32_t struct_size;   /* sizeof(nvan_hw_plugin_api) */
    uint32_t abi_version;   /* NVAN_HW_ABI_VERSION */

    /* Manifest (JSON), valid until shutdown() returns. Unknown members are ignored. Ids: 1..64 of A-Z a-z 0-9 . _ -
     *   {"id": "com.example.panels",          unique, never change it (users' devices refer to it)
     *    "name": "Example panels", "version": "1.0.0", "vendor": "...", "description": "...",
     *    "updateIntervalMs": 10,              1..1000, default 10
     *    "minPluginApi": "1.0.0",             the oldest Plugin API ("x.y.z") the plugin needs; default "1.0.0"
     *    "maxPluginApi": "2.0.0",             optional, excluded; only after a drastic (MAJOR) change
     *    "deviceTypes": [{                    1..64 types
     *      "id": "fcu", "name": "Example FCU", "description": "...",
     *      "hasConfig": false,                true: a "Config..." button calls open_config
     *      "settings": [{"key": "port", "label": "Port", "type": "string", "default": "", "help": "..."}],
     *                                         type: string | number (min, max) | bool | choice ("choices": [...])
     *      "layout": [ ... ]},                optional, Plugin API 1.3.0: the device panel's blocks, see below
     *    ],
     *    "info": {"markdown": "...", "website": "https://...", "support": "https://... or mailto:...",
     *             "logo": "res:logo.svg"}}   optional, Plugin API 1.3.0: shown on the plugin's card (Plugins tab)
     * Settings are edited by the user in Hardware's device list and passed to open_device.
     * Layout blocks (Plugin API 1.3.0), shown in this order under the device's status; settings and remote axes no block
     * places follow at the end as without a layout; no "layout" = the panel of before:
     *   {"type": "markdown", "text": "## Wiring\nConnect **J1** to ...", "key": "state"}   key optional: set_text target
     *   {"type": "image", "src": "res:panel.png", "width": 320, "themed": false, "alt": "..."}
     *        src: "res:<name>" (the plugin's resource function) or "data:image/png;base64,..." / "data:image/svg+xml,...";
     *        width: maximum pixels (optional); themed: a monochrome SVG drawn in the text color
     *   {"type": "section", "title": "Connection"}
     *   {"type": "separator"}
     *   {"type": "setting", "key": "port"}          one of this type's settings, placed here
     *   {"type": "axis", "name": "PACK TEMP"}       the remote axis of that name (remote_axis), placed here
     *        since 1.5.0: "label" (shown instead of the name); "unit" and "marks" [{"value": -4, "name": "4 down"}, ...] = the
     *        axis is the plugin's (remote_axis with function ""): calibrated in Hardware, its value comes to on_panel_event
     * Since Plugin API 1.5.0 (ids: 1..64 of A-Z a-z 0-9 . _ -, unique in the device type; card, row and tabs hold any block):
     *   {"type": "card", "header": {"left": [...], "right": [...]}, "id": "", "text": "", "blocks": [...], "buttons": [...]}
     *        in the header, up to 8 on each side, any order: {"type": "label", "text": "Trim wheel", "id": ""} (the title; an id only to
     *        change it), {"type": "badge", "id": "state"}, {"type": "button", ...as below}. A narrow window shortens the labels
     *   {"type": "row", "columns": [[blocks], [blocks]]}
     *   {"type": "tabs", "tabs": [{"id": "wheel", "title": "Trim wheel", "blocks": [...]}]}
     *   {"type": "buttons", "buttons": [...]}       a button: {"id": "stop", "text": "STOP", "style": "primary" | "danger",
     *                                               "hold": false, "confirm": "Erase it?"}
     *   {"type": "switch" | "choice" ("choices") | "number" ("min", "max", "step", "unit") | "text" | "dataref" ("writable"),
     *        "id": "...", "label": "...", "value": ..., "help": "..."}
     *   {"type": "value" ("label", "unit", "decimals") | "status" ("text") | "progress" ("text", "{s}" = seconds left), "id": "..."}
     *   {"type": "gauge", "id": "...", "label": "...", "min": 0, "max": 1, "unit": "", "decimals": 0, "target": "its label", "marks": [...]}
     *   {"type": "notice", "id": "...", "state": "warning", "title": "...", "text": "...", "buttons": [...]}
     *   {"type": "steps", "id": "...", "steps": [{"title": "...", "text": "..."}]}
     *   {"type": "table", "id": "...", "columns": ["Input", "State"], "rowButtons": [...]}
     * A setting may have "live": true (1.5.0): its change comes to on_panel_event and the device stays open.
     * Markdown: headings, emphasis, lists, links (opened in the browser: http, https, mailto only), code, quotes,
     * tables, rules and images ("res:<name>" or data URIs; PNG or SVG, up to 3 MB each). No HTML. A block of a type this
     * Hardware does not know is skipped (newer plugins on older Hardware); a malformed one refuses the manifest.
     * Plugin API (separate from NVAN_HW_ABI_VERSION, the struct layout): MAJOR.MINOR.PATCH from 1.0.0; PATCH = datarefs
     * added, MINOR = host functions or services added, MAJOR = a change that breaks older plugins (not planned). A
     * plugin works with every product providing minPluginApi or later within the same MAJOR (or below maxPluginApi
     * when given). Hardware does not start a plugin whose range the running product does not provide ("Not compatible
     * with this version"); a malformed range refuses the manifest. Declare the API your plugin was built and tested
     * against: a newer dataref you use means a newer minimum. */
    const char *manifest_json;

    /* Creates device `device` (a handle chosen by the host, unique while the process lives) of type `type_id`
     * with the user's settings (a JSON object with one member per setting key). Since Plugin API 1.1.0 the object also
     * has the reserved member "deviceId": the device's stable id in Hardware (a short string that never changes while
     * the user keeps the device, unlike the handle), to keep the plugin's own per-device data under it. Do not declare a
     * setting with that key: Hardware replaces its value. Returns NVAN_HW_OK, or a negative
     * NVAN_HW_ERROR_* (log why). Opening must not wait for the hardware: a device whose hardware is missing opens
     * fine, reports not connected, and keeps trying from update(). */
    int32_t (*open_device)(uint32_t device, const char *type_id, const char *settings_json);

    /* Releases a device (removed, disabled or its settings changed: it is opened again with the new settings). */
    void (*close_device)(uint32_t device);

    /* Called every update interval: poll the hardware, retry lost connections, write datarefs, report status. */
    void (*update)(void);

    /* Last call: close the hardware and free everything. No host function may be called after it returns. */
    void (*shutdown)(void);

    /* Optional (NULL when no device type declares "hasConfig": true in the manifest; required when one does).
     * The user pressed the device's "Config..." button in Hardware: show the plugin's own configuration window for
     * device `device` (any toolkit, or none: open a file, start a program...), for example to choose the datarefs of
     * each button and light from host->catalog. Fire and forget: the host ignores what happens and expects no result.
     * Threading: called on a dedicated config thread, NOT the plugin thread, so it runs CONCURRENTLY with update(),
     * on_dataref() and the other functions: protect what it shares with them. It is not watched by the 3 s watchdog:
     * it may block for as long as the window is open (a modal dialog with its own message loop is fine). It must never
     * block the plugin thread waiting for the window. Requests for a device whose open_config has not returned yet
     * are not delivered. On Windows the thread is a single-threaded apartment (STA).
     * The device may be closed (and shutdown() called, then the process ends) while the window is open: check that
     * the handle is still open before using it. The plugin stores its configuration where it wants (next to the
     * library, the user's configuration folder...) and applies it itself; every host function may be called from
     * this thread. */
    void (*open_config)(uint32_t device);

    /* Optional. A subscribed dataref's value (plugin thread): `id` from subscribe; valid 0 = no data (Systems not
     * connected, unknown path): show it dark / blank. number: bool 0/1, int or float (NaN for a string dataref);
     * text: the value as text (a string dataref as is, a number formatted invariantly), never NULL, valid only during
     * the call. Called with the current value after subscribing, then on every change. */
    void (*on_dataref)(uint32_t id, int32_t valid, double number, const char *text);

    /* Optional. A new dataref catalog arrived (plugin thread): read it with host->catalog. */
    void (*on_catalog_changed)(void);

    /* Optional. Hardware's connection to Systems changed (plugin thread): 1 connected, 0 lost. When it becomes 1,
     * write the current state of switches and selectors again (a restarted Systems starts from its defaults; or do it in
     * a register_sync callback, which also runs after a state restore). */
    void (*on_systems_changed)(int32_t connected);

    /* Optional (Plugin API 1.3.0; NULL when the plugin has no resources). A named resource of the plugin, embedded in
     * the library: an image (PNG or SVG) that the manifest ("src", "logo", Markdown) or a set_text refers to as
     * "res:<name>" (1..128 of A-Z a-z 0-9 . _ - /). Returns its bytes and sets *size, or NULL when there is none. The
     * bytes must stay valid until shutdown() returns (static data). Called on the plugin thread, once per name, soon
     * after start (and when a set_text names a new one): do not block. Up to 3 MB each, 16 MB in all. An older Hardware
     * never calls it. */
    const void *(*resource)(const char *name, uint32_t *size);

    /* Optional (Plugin API 1.5.0). A press, a new value of an input or live setting, or the calibrated value of an axis with
     * marks. Plugin thread, each once, before the next update(); a "danger" button goes ahead of the others. Any other
     * press the plugin could not take within 2 s is dropped. A "danger" press it did not take because it hung goes to the
     * restarted plugin, after open_device(). A "hold" button always comes up again: when it is released or left, the window
     * loses the focus, the device closes or Hardware stops answering. Stop your motors in close_device() too. An older
     * Hardware never calls it. */
    void (*on_panel_event)(const nvan_hw_panel_event *event);
} nvan_hw_plugin_api;

/* The only export. Called once on the plugin thread. Keep `host` (it stays valid until shutdown returns) and return
 * the plugin's function table (static storage), or NULL when the plugin cannot start (log why first). */
NVAN_HW_EXPORT const nvan_hw_plugin_api *nvan_hw_plugin_entry(const nvan_hw_host_api *host);

typedef const nvan_hw_plugin_api *(*nvan_hw_plugin_entry_fn)(const nvan_hw_host_api *host);

#ifdef __cplusplus
}
#endif

#endif /* NVAN_HARDWARE_PLUGIN_H */
