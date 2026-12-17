# Aggressive Streaming — Magnetar 0.1.0-dev

Local server-only adaptation of the `TorchAggressiveStreaming` snippet provided by Alioth Merak. No Torch or NLog dependency, no client plugin, no hub submission. Keep for local use unless the original author grants redistribution permission.

## Install in Quasar

1. Download and extract the dev branch ZIP or clone this repository with `git clone -b dev https://github.com/Taeleus/AggressiveStreaming.git` into a permanent folder on the dedicated server VM.
2. In Quasar's plugin sources, select **Add dev folder...** and select the extracted repository folder (the one containing `AggressiveStreaming.xml`). If prompted, select that manifest.
3. Enable **Aggressive Streaming (Magnetar)** in the server's active profile; save. Take a world backup before the first test.
4. Restart the dedicated server when convenient. Magnetar compiles the source on startup. No manual DLL build is required.
5. Check the server logs for `Patch installed` and `SetSyncDistance invocation #1` from AggressiveStreaming. A successful install log alone does not establish that the patch ran.
6. As an admin, run `!astream status` and `!astream layers`. A positive callback count and a descriptor table confirm the postfix executed. `changed=0` may mean the vanilla values were already at or below the requested caps, or that the method ran again with unchanged descriptors. Check the table.

The plugin does not modify view distance, sync distance, radar limits, render LODs or physics. It changes the generated replication descriptor intervals only. It does not force a rebuild of existing per-client schedulers. If the callback count is zero after the world loads, the hook may have missed the relevant initialization or the game may use a different path; do not assume the plugin is working.

## Configuration

Quasar discovers the plugin's `PluginConfig` property. All settings are snapshotted at process start; restart to apply changes. Standalone Magnetar uses `Storage/AggressiveStreaming.Magnetar.xml` in its game data folder. Managed deployments should use Quasar rather than edit the local XML.

| Setting | Default |
|---|---:|
| Enabled | true |
| BaseUpdateInterval | 30 |
| UpdateIntervalStep | 1 |
| BaseSendInterval | 2 |
| SendIntervalStep | 1 |
| PreserveFasterVanillaIntervals | true |
| LogLayerDescriptors | true |

The requested update/send values for layer i are `base + step * i`. By default each positive vanilla interval is capped using the smaller value; this avoids accidentally slowing near-field replication. Set `PreserveFasterVanillaIntervals=false` and restart to reproduce Alioth's exact 30+i/2+i behavior for positive intervals. Nonpositive engine values are preserved in both modes because their meaning is unverified. Radii never change.

Suggested profiles (not performance-qualified):

| Profile | Update base / step | Send base / step |
|---|---|---|
| Initial / original-style | 30 / 1 | 2 / 1 |
| Update-only diagnostic | 30 / 1 | 3600 / 0 |
| Less aggressive | 60 / 5 | 10 / 2 |

For the update-only profile keep `PreserveFasterVanillaIntervals=true`; the send cap of 3600 should leave normal positive send intervals <=3600 alone. Confirm in the log. No preset guarantees a given render distance or network performance.

## Validation on the 28 km server

- Compare the log table against the baseline descriptor values. Capture the original and modified values for all layers, including radius.
- Test with one client and a known stationary grid, using repeated approaches with identical speed, direction, view settings and grid size. Compare first radar contact, first visible grid distance, and latency after entering the expected range. Reconnect or restart consistently between trials to avoid cached replication differences.
- Repeat with several clients, a large ship and a populated combat scene. Record sim speed, CPU, bandwidth, ping, and client hitching. The patch itself has no per-tick work, but faster game replication can be expensive.
- A successful postfix is not proof the live per-client replication scheduler used the adjusted descriptors or that this resolves the rendering problem. If there is no improvement, collect startup logs and verify when per-client layers are constructed against the installed game assemblies.

Rollback: disable the plugin in the active profile and restart the server. Do not expect disabling or changing config during a running session to restore the engine's existing replication schedules.

## Developer notes

Uses Magnetar's documented IPlugin lifecycle, PluginSdk configuration/logging/commands, and a single Harmony postfix on the unique static `VRage.Network.MyLayers.SetSyncDistance` method. It checks the target before installing, validates settings, computes a full interval plan before writing, attempts rollback after a partial write failure, and stops further callbacks on errors. It does not call the patched method itself. Diagnostics record the last observed table. No background worker or game-loop scans.

Source layout: `ServerPlugin/` is the only manifest source directory. `Tests/` contains an optional standalone .NET 10 console test project for the interval policy; run `dotnet run --project Tests/IntervalPolicyTests.csproj`. It is not compiled by Magnetar. The test project does not simulate the game scheduler.

Qualification: source reviewed against the supplied snippet and Magnetar SDK patterns; no installed game assemblies, .NET SDK, or live server were available in the authoring environment. Neither the optional C# test project nor the game plugin has been compiled or runtime-tested there. First deployment is a development test, not a stable release.

## Configuration persistence update

On regular servers, configuration changes delivered by Quasar through SDK property setters are now saved immediately to the existing local XML file using ConfigStorage. Startup logs identify the file path; edits log `Configuration saved to ...`. Failed saves are logged and retried on the next change or orderly disposal. In canonical managed mode, the deployment owns configuration and the plugin does not write local XML. Existing values that were lost before this update must be entered again. Test by changing a setting, confirming the save log, restarting, and checking the value. This change does not alter plugin IDs, defaults, or operational policy. Compilation and restart persistence require validation on the installed server.
