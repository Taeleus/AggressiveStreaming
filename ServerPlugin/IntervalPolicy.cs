using System;

namespace AggressiveStreaming
{
    internal static class IntervalPolicy
    {
        internal const int MaximumSetting = 3600;

        internal static bool Valid(int basis, int step) =>
            basis >= 1 && basis <= MaximumSetting && step >= 0 && step <= MaximumSetting;

        internal static int Effective(int original, int basis, int step, int index, bool preserveFaster)
        {
            if (!Valid(basis, step) || index < 0)
                throw new ArgumentOutOfRangeException("Invalid interval policy or layer index");
            // Keep nonpositive values unchanged: their engine-specific sentinel semantics are unknown.
            if (original <= 0) return original;
            // Use long arithmetic so multiplication cannot overflow an int.
            int requested = (int)Math.Min(int.MaxValue, (long)basis + (long)step * index);
            return preserveFaster ? Math.Min(original, requested) : requested;
        }
    }
}
