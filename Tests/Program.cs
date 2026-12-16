using System;
using AggressiveStreaming;

static void Check(int expected, int original, int basis, int step, int index, bool preserve)
{
    int actual = IntervalPolicy.Effective(original, basis, step, index, preserve);
    if (actual != expected) throw new Exception($"Expected {expected}, got {actual}");
}
Check(30, 60, 30, 1, 0, true);
Check(37, 3840, 30, 1, 7, true);
Check(1, 1, 2, 1, 0, true);
Check(2, 1, 2, 1, 0, false);
Check(9, 128, 2, 1, 7, false);
Check(0, 0, 30, 1, 2, false);
Check(-1, -1, 30, 1, 2, true);
Check(int.MaxValue, 100, 3600, 3600, int.MaxValue, false);
Check(100, 100, 3600, 3600, int.MaxValue, true);
Check(5, 200, 5, 0, 7, true);
if (IntervalPolicy.Valid(0, 1) || IntervalPolicy.Valid(1, -1) || IntervalPolicy.Valid(3601, 0))
    throw new Exception("Invalid settings accepted");
try { IntervalPolicy.Effective(10, 0, 1, 0, true); throw new Exception("Invalid setting accepted"); }
catch (ArgumentOutOfRangeException) { }
Console.WriteLine("PASS: 14 interval-policy checks");
