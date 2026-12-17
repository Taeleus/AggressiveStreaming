# Aggressive Streaming — Magnetar 0.1.0-dev

Aggressive Streaming improves distance-based entity replication in Space Engineers dedicated servers running Magnetar. By reducing replication update and send intervals, it helps distant grids appear sooner within the configured sync range. The plugin is entirely server-side: no Torch or NLog dependency, client plugin, or Workshop mod is required.

Distributed publicly through [TaeHub](https://github.com/Taeleus/TaeHub). Based on the original `TorchAggressiveStreaming` patch by **Alioth Merak**, adapted to Magnetar by **Taeleus** and published with Alioth's permission.

## Install in Quasar

1. In Quasar, open **Configs**, expand **Developer**, and find **Plugin hubs**.
2. Add GitHub repository `Taeleus/TaeHub`, branch `main`, hub name `TaeHub`. The public repository requires no token for ordinary downloads.
3. In the active server profile's **Plugins** tab, refresh the catalog and enable **Aggressive Streaming (Magnetar)**. Remove any local dev-folder override with the same plugin ID if migrating an existing installation.
4. Save the profile and restart the dedicated server. Magnetar retrieves and compiles the commit pinned by TaeHub. No manual DLL build is required.
5. Check the server logs for `Patch installed` and `SetSyncDistance invocation #1`. A successful install log alone does not establish that the patch ran.
6. As an admin, run `!astream status` and `!astream layers`. A positive callback count and a descriptor table confirm the postfix executed. `changed=0` can mean vanilla values were already at or below the requested caps, or the method ran again with unchanged descriptors. Check the table.

For development only, clone the `dev` branch and register its root manifest as a local dev folder. Regular deployments should use TaeHub.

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

## Validation and performance testing

- Compare the log table against the baseline descriptor values. Capture the original and modified values for all layers, including radius.
- Test with one client and a known stationary grid, using repeated approaches with identical speed, direction, view settings and grid size. Compare first radar contact, first visible grid distance, and latency after entering the expected range. Reconnect or restart consistently between trials to avoid cached replication differences.
- Repeat with several clients, a large ship and a populated combat scene. Record sim speed, CPU, bandwidth, ping, and client hitching. The patch itself has no per-tick work, but faster game replication can be expensive.
- A successful postfix is not proof the live per-client replication scheduler used the adjusted descriptors or that this resolves the rendering problem. If there is no improvement, collect startup logs and verify when per-client layers are constructed against the installed game assemblies.

Rollback: disable the plugin in the active profile and restart the server. Do not expect disabling or changing config during a running session to restore the engine's existing replication schedules.

## Developer notes

Uses Magnetar's documented IPlugin lifecycle, PluginSdk configuration/logging/commands, and a single Harmony postfix on the unique static `VRage.Network.MyLayers.SetSyncDistance` method. It checks the target before installing, validates settings, computes a full interval plan before writing, attempts rollback after a partial write failure, and stops further callbacks on errors. It does not call the patched method itself. Diagnostics record the last observed table. No background worker or game-loop scans.

Source layout: `ServerPlugin/` is the only manifest source directory. `Tests/` contains an optional standalone .NET 10 console test project for the interval policy; run `dotnet run --project Tests/IntervalPolicyTests.csproj`. It is not compiled by Magnetar. The test project does not simulate the game scheduler.

Qualification: the server operator reports the plugin resolved the observed streaming issue on a live Magnetar server and that configuration settings now persist across restarts. These are successful operational checks, not controlled benchmarks. Broad game-version compatibility, multiplayer load performance and the standalone C# policy test suite have not been independently verified. The release remains a development version.

## Configuration persistence update

On regular servers, configuration changes delivered by Quasar through SDK property setters are now saved immediately to the existing local XML file using ConfigStorage. Startup logs identify the file path; edits log `Configuration saved to ...`. Failed saves are logged and retried on the next change or orderly disposal. In canonical managed mode, the deployment owns configuration and the plugin does not write local XML. Existing values that were lost before this update must be entered again. Test by changing a setting, confirming the save log, restarting, and checking the value. This change does not alter plugin IDs, defaults, or operational policy. Restart persistence was confirmed by the server operator; independent automated testing remains outstanding.
