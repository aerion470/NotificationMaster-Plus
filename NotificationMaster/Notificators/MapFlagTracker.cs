using System;
using System.Numerics;

namespace NotificationMaster;

internal enum FlagAlert { None, Arrived, CrossedX, CrossedY }

internal sealed class MapFlagTracker
{
    private Vector2 marker;
    private uint territory;
    private bool armed, withinRange, east, north;

    internal static bool CanWatch(bool paused, bool focused, bool alwaysExecute) =>
        !paused && (!focused || alwaysExecute);

    internal void Reset() => armed = false;

    internal FlagAlert Observe(uint zone, Vector2 flag, Vector2 location, int radius, bool notifyCross, int tolerance)
    {
        Vector2 delta = flag - location;
        float range = Math.Max(0, radius);
        bool near = delta.LengthSquared() <= range * range;
        // Establish a fresh baseline on login, focus changes, resumed alerts or
        // marker replacement. Moving the marker is not movement by the player.
        if(!armed || territory != zone || flag != marker)
        {
            armed = true;
            marker = flag;
            territory = zone;
            withinRange = near;
            east = delta.X > 0;
            north = delta.Y > 0;
            return FlagAlert.None;
        }

        bool arrived = near && !withinRange;
        bool departing = !near && withinRange;
        withinRange = near;
        tolerance = Math.Max(0, tolerance);
        bool crossedX = east ? delta.X < -tolerance : delta.X > tolerance;
        bool crossedY = north ? delta.Y < -tolerance : delta.Y > tolerance;
        if(crossedX) east = !east;
        if(crossedY) north = !north;
        if(arrived) return FlagAlert.Arrived;
        if(near || departing || !notifyCross) return FlagAlert.None;
        if(crossedX) return FlagAlert.CrossedX;
        return crossedY ? FlagAlert.CrossedY : FlagAlert.None;
    }
}
