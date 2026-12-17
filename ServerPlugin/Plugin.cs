using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using PluginSdk.Commands;
using PluginSdk.Config;
using PluginSdk.Logging;
using VRage.FileSystem;
using VRage.Game.ModAPI;
using VRage.Network;
using VRage.Plugins;

namespace AggressiveStreaming
{
    public sealed class Plugin : IPlugin
    {
        private const string PatchId = "Local.AggressiveStreaming.Magnetar.790c40e3";
        internal static readonly Logger Log = Logger.Create("AggressiveStreaming");
        internal static Plugin Instance { get; private set; }
        public Settings PluginConfig { get; private set; }
        private ConfigPersistence persistence;

        private static readonly object Gate = new object();
        private Harmony harmony;
        private MethodInfo target, postfix;
        private bool installed, failed, active, preserve, verbose;
        private int updateBase, updateStep, sendBase, sendStep;
        private long calls;
        private int lastLayerCount, lastChangedCount;
        private string lastError = "none";
        private string lastTable = "No SetSyncDistance invocation observed yet.";

        public void Init(object gameInstance)
        {
            Instance = this;
            try
            {
                string path = Path.Combine(MyFileSystem.UserDataPath, "Storage", "AggressiveStreaming.Magnetar.xml");
                PluginConfig = ConfigStorage.LoadXml<Settings>(path);
                persistence = new ConfigPersistence(PluginConfig, path);
                // Freeze policy at startup. Quasar changes require a full process restart;
                // never silently claim existing per-client schedules were rebuilt.
                active = PluginConfig.Enabled;
                updateBase = PluginConfig.BaseUpdateInterval;
                updateStep = PluginConfig.UpdateIntervalStep;
                sendBase = PluginConfig.BaseSendInterval;
                sendStep = PluginConfig.SendIntervalStep;
                preserve = PluginConfig.PreserveFasterVanillaIntervals;
                verbose = PluginConfig.LogLayerDescriptors;

                // Diagnostic commands are useful even if the patch is disabled or fails.
                try { ServerCommands.Register(typeof(Plugin).Assembly, typeof(AdminCommands)); }
                catch (Exception ex) { Log.Warning("Could not register diagnostic commands: " + ex.Message); }

                if (!active) { Log.Info("Disabled by startup configuration."); return; }
                if (!IntervalPolicy.Valid(updateBase, updateStep) || !IntervalPolicy.Valid(sendBase, sendStep))
                    throw new InvalidOperationException("Invalid interval settings (base 1..3600, step 0..3600).");

                var candidates = typeof(MyLayers).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                    .Where(m => m.Name == "SetSyncDistance" && !m.ContainsGenericParameters).ToArray();
                if (candidates.Length != 1)
                    throw new InvalidOperationException("Expected one static MyLayers.SetSyncDistance; found " + candidates.Length);
                target = candidates[0];
                postfix = typeof(Plugin).GetMethod(nameof(AfterSetSyncDistance), BindingFlags.NonPublic | BindingFlags.Static);
                harmony = new Harmony(PatchId);
                // Set the flag before Harmony installs the hook; the catch path clears it.
                installed = true;
                harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                Log.Info("Patch installed: " + target + "; awaiting SetSyncDistance. " + PolicyText());
            }
            catch (Exception ex)
            {
                lock (Gate) { failed = true; installed = false; lastError = ex.Message; }
                RemoveOwnPatch();
                Log.Error("Initialization failed; interval patch inactive.", ex);
            }
        }

        public void Update() { } // No per-frame work, grid scans or packet interception.

        private static void AfterSetSyncDistance()
        {
            lock (Gate)
            {
                var plugin = Instance;
                if (plugin == null || !plugin.installed || plugin.failed || !plugin.active) return;
                plugin.calls++;
                try { plugin.Apply(); }
                catch (Exception ex)
                {
                    plugin.failed = true;
                    plugin.lastError = ex.Message;
                    Log.Error("Layer adjustment failed; further callbacks disabled. Restart to restore vanilla layers.", ex);
                }
            }
        }

        private void Apply()
        {
            var layers = MyLayers.UpdateLayerDescriptors;
            if (layers == null || layers.Count == 0)
            {
                lastLayerCount = 0; lastChangedCount = 0;
                lastTable = "SetSyncDistance returned no layer descriptors; no changes made.";
                Log.Warning(lastTable);
                return;
            }
            int count = layers.Count;
            var oldUpdate = new int[count];
            var oldSend = new int[count];
            var newUpdate = new int[count];
            var newSend = new int[count];
            var table = new StringBuilder();
            int changed = 0;
            // Prepare the full plan before altering any descriptor. Never change radii.
            for (int i = 0; i < count; i++)
            {
                var layer = layers[i];
                oldUpdate[i] = layer.UpdateInterval;
                oldSend[i] = layer.SendInterval;
                newUpdate[i] = IntervalPolicy.Effective(oldUpdate[i], updateBase, updateStep, i, preserve);
                newSend[i] = IntervalPolicy.Effective(oldSend[i], sendBase, sendStep, i, preserve);
                if (oldUpdate[i] != newUpdate[i] || oldSend[i] != newSend[i]) changed++;
                table.AppendLine($"  {i}. Radius: {layer.Radius}, UpdateInterval: {oldUpdate[i]} -> {newUpdate[i]}, SendInterval: {oldSend[i]} -> {newSend[i]}");
            }
            int attempted = -1;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    if (oldUpdate[i] == newUpdate[i] && oldSend[i] == newSend[i]) continue;
                    attempted = i;
                    var layer = layers[i];
                    layer.UpdateInterval = newUpdate[i];
                    layer.SendInterval = newSend[i];
                    layers[i] = layer;
                }
            }
            catch
            {
                // Best-effort rollback for any partial mutation, including the failing index.
                for (int i = attempted; i >= 0; i--)
                {
                    if (oldUpdate[i] == newUpdate[i] && oldSend[i] == newSend[i]) continue;
                    try
                    {
                        var layer = layers[i];
                        layer.UpdateInterval = oldUpdate[i];
                        layer.SendInterval = oldSend[i];
                        layers[i] = layer;
                    }
                    catch (Exception rollback) { Log.Error("Rollback failed for layer " + i, rollback); }
                }
                throw;
            }
            lastLayerCount = count;
            lastChangedCount = changed;
            lastTable = table.ToString().TrimEnd();
            Log.Info($"SetSyncDistance invocation #{calls}: evaluated {count} layers, changed {changed}." +
                (verbose ? Environment.NewLine + lastTable : ""));
        }

        private string PolicyText() => $"Update={updateBase}+{updateStep}*index; send={sendBase}+{sendStep}*index; preserve faster={preserve}";

        internal string Status()
        {
            lock (Gate)
            {
                string state = failed ? "FAILED" : !active ? "DISABLED" : installed ? "INSTALLED" : "NOT INSTALLED";
                bool pending = PluginConfig != null && (PluginConfig.Enabled != active ||
                    PluginConfig.BaseUpdateInterval != updateBase || PluginConfig.UpdateIntervalStep != updateStep ||
                    PluginConfig.BaseSendInterval != sendBase || PluginConfig.SendIntervalStep != sendStep ||
                    PluginConfig.PreserveFasterVanillaIntervals != preserve || PluginConfig.LogLayerDescriptors != verbose);
                return $"{state}; callbacks={calls}; last layers={lastLayerCount}; changed={lastChangedCount}; " +
                    PolicyText() + $"; restart required for settings changes={pending}; last error={lastError}.";
            }
        }

        internal string[] Layers()
        {
            lock (Gate) return lastTable.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public void Dispose()
        {
            persistence?.Dispose();
            persistence = null;
            lock (Gate)
            {
                installed = false;
                if (ReferenceEquals(Instance, this)) Instance = null;
            }
            RemoveOwnPatch();
            // Do not mutate a live replication table during shutdown. A full restart
            // without this plugin regenerates the normal engine descriptors.
        }

        private void RemoveOwnPatch()
        {
            if (harmony == null || target == null || postfix == null) return;
            try { harmony.Unpatch(target, postfix); }
            catch (Exception ex) { Log.Error("Could not remove own postfix.", ex); }
        }
    }

    [CommandRoot("astream", "Aggressive Streaming", "Replication patch diagnostics")]
    public sealed class AdminCommands : CommandModule
    {
        [Command("status", "Show active startup policy and callback status")]
        [Permission(MyPromoteLevel.Admin)]
        public string Status() => Plugin.Instance == null ? "Plugin unavailable." : Plugin.Instance.Status();

        [Command("layers", "Show the last observed original and effective layer intervals")]
        [Permission(MyPromoteLevel.Admin)]
        public string[] Layers() => Plugin.Instance == null ? new[] { "Plugin unavailable." } : Plugin.Instance.Layers();
    }
}
