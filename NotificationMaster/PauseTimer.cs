using System;

namespace NotificationMaster;

internal static class PauseTimer
{
    internal static long Deadline(long now, uint? minutes) =>
        minutes.HasValue ? now + minutes.Value * 60_000L : long.MaxValue;

    internal static string Status(long now, long deadline)
    {
        if(deadline <= now) return null;
        if(deadline == long.MaxValue) return "Paused until plugin reload";
        // Round up so an active pause never reads 00:00:00.
        long seconds = (deadline - now + 999) / 1000;
        return $"Paused   {seconds / 3600:D2}:{seconds / 60 % 60:D2}:{seconds % 60:D2}";
    }
}
