using System.Diagnostics;

namespace PlayMates.Net
{
    /// <summary>Monotonic seconds since the process started timing; safe to read from any thread.</summary>
    public static class NetClock
    {
        public static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    }
}
