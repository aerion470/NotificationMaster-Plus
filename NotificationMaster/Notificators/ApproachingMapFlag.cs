using ECommons.CSExtensions;
using ECommons.DalamudServices;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace NotificationMaster;

internal unsafe class ApproachingMapFlag
{
    private NotificationMaster p;
    private readonly MapFlagTracker tracker = new();

    internal static bool TryReadMarker(out uint zone, out Vector2 flag)
    {
        zone = 0;
        flag = default;
        var map = AgentMap.Instance();
        if(map == null || !map->IsFlagMarkerSet) return false;
        var marker = map->FlagMapMarker;
        zone = marker.TerritoryId;
        flag = new Vector2(marker.XFloat, marker.YFloat);
        return true;
    }

    public void Dispose()
    {
        Svc.Framework.Update -= ApproachingMapFlagWatcher;
    }

    public ApproachingMapFlag(NotificationMaster plugin)
    {
        p = plugin;
        try
        {
            Svc.Framework.Update += ApproachingMapFlagWatcher;
        }
        catch(Exception e)
        {
            PluginLog.Error($"{e.Message}\n{e.StackTrace ?? ""}");
            Setup(false, plugin);
        }
    }

    private void ApproachingMapFlagWatcher(object _)
    {
        if(!MapFlagTracker.CanWatch(p.PauseUntil > Environment.TickCount64, Utils.IsApplicationActivated,
                p.cfg.mapFlag_AlwaysExecute)
            || Svc.Objects.LocalPlayer is not { } player
            || Svc.Condition[ConditionFlag.BetweenAreas] || Svc.Condition[ConditionFlag.BetweenAreas51]
            || !TryReadMarker(out var zone, out var flag) || zone != Svc.ClientState.TerritoryType)
        {
            tracker.Reset();
            return;
        }

        var position = player.Position;
        switch(tracker.Observe(zone, flag, new Vector2(position.X, position.Z),
            p.cfg.mapFlag_TriggerDistance, p.cfg.mapFlag_TriggerOnCross, p.cfg.mapFlag_CrossDelta))
        {
            case FlagAlert.Arrived: DoNotify("You have reached your destination!"); break;
            case FlagAlert.CrossedX: DoNotify("You have crossed your destination border (X)!"); break;
            case FlagAlert.CrossedY: DoNotify("You have crossed your destination border (Y)!"); break;
        }
    }

    private void DoNotify(string s)
    {
        if(p.cfg.mapFlag_FlashTrayIcon && !Utils.IsApplicationActivated)
        {
            Native.Impl.FlashWindow();
        }
        if(p.cfg.mapFlag_AutoActivateWindow && !Utils.IsApplicationActivated) Native.Impl.Activate();
        if(p.cfg.mapFlag_ShowToastNotification)
        {
            TrayIconManager.ShowToast(s, "");
        }
        if(p.cfg.mapFlag_HttpRequestsEnable)
        {
            p.httpMaster.DoRequests(p.cfg.mapFlag_HttpRequests,
                new string[][]
                {
                }
            );
        }
        if(p.cfg.mapFlag_SoundSettings.PlaySound)
        {
            p.audioPlayer.Play(p.cfg.mapFlag_SoundSettings);
        }
    }

    internal static void Setup(bool enable, NotificationMaster p)
    {
        if(enable)
        {
            if(p.mapFlag == null)
            {
                p.mapFlag = new ApproachingMapFlag(p);
                PluginLog.Information("Enabling mapFlag module");
            }
            else
            {
                PluginLog.Information("mapFlag module already enabled");
            }
        }
        else
        {
            if(p.mapFlag != null)
            {
                p.mapFlag.Dispose();
                p.mapFlag = null;
                PluginLog.Information("Disabling mapFlag module");
            }
            else
            {
                PluginLog.Information("mapFlag module already disabled");
            }
        }
    }
}
