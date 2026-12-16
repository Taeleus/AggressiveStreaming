using PluginSdk.Config;

namespace AggressiveStreaming
{
    public sealed class Settings : PluginConfig
    {
        private bool enabled = true, preserve = true, log = true;
        private int baseUpdate = 30, updateStep = 1, baseSend = 2, sendStep = 1;

        [BoolOption("Enable replication interval patch; restart required")]
        public bool Enabled { get => enabled; set => SetField(ref enabled, value); }

        [IntOption(1, 3600, "Base update interval in scheduler ticks; restart required")]
        public int BaseUpdateInterval { get => baseUpdate; set => SetField(ref baseUpdate, value); }

        [IntOption(0, 3600, "Update interval increase per layer; restart required")]
        public int UpdateIntervalStep { get => updateStep; set => SetField(ref updateStep, value); }

        [IntOption(1, 3600, "Base send interval in scheduler ticks; restart required")]
        public int BaseSendInterval { get => baseSend; set => SetField(ref baseSend, value); }

        [IntOption(0, 3600, "Send interval increase per layer; restart required")]
        public int SendIntervalStep { get => sendStep; set => SetField(ref sendStep, value); }

        [BoolOption("Do not slow down any vanilla interval that is already faster; restart required")]
        public bool PreserveFasterVanillaIntervals { get => preserve; set => SetField(ref preserve, value); }

        [BoolOption("Log original and effective layer descriptors when sync distance is set; restart required")]
        public bool LogLayerDescriptors { get => log; set => SetField(ref log, value); }
    }
}
