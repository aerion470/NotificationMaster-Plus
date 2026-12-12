using Dalamud.Game.Command;
using ECommons.Configuration;
using ECommons.EzIpcManager;
using NotificationMaster.Notificators;
using NotificationMasterAPI;

namespace NotificationMaster;

public class NotificationMaster : IDalamudPlugin
{
    internal bool IsDisposed = false;
    internal Configuration cfg;
    internal ConfigGui configGui;

    internal GpNotify gpNotify = null;
    internal CutsceneEnded cutsceneEnded = null;
    internal ChatMessage chatMessage = null;
    internal CfPop cfPop = null;
    internal LoginError loginError = null;
    internal ApproachingMapFlag mapFlag = null;
    internal MobPulled mobPulled = null;
    internal PartyFinder partyFinder = null;
    internal FishBite fishBite = null;

    internal HttpMaster httpMaster;
    public ThreadUpdateActivatedState ThreadUpdActivated;
    internal AudioSelector fileSelector = new();
    internal AudioPlayer audioPlayer;

    internal long PauseUntil = 0;
    internal static NotificationMaster P;

    internal IPC IPC;
    internal NotificationMasterApi NotificationMasterApi;

    [EzIPC("AutoDuty.IsStopped", false)] internal Func<bool> AutoDutyIsStopped;

    public string Name => "NotificationMaster";

    public NotificationMaster(IDalamudPluginInterface pluginInterface)
    {
        P = this;
        ECommonsMain.Init(pluginInterface, this, Module.DalamudReflector);
        EzConfig.PluginConfigDirectoryOverride = "NotificationMaster";
        new TickScheduler(() =>
        {
            EzConfig.Migrate<Configuration>();
            cfg = EzConfig.Init<Configuration>();
            cfg.Initialize(Svc.PluginInterface);
            httpMaster = new();
            ThreadUpdActivated = new();
            audioPlayer = new(this);

            configGui = new(this);
            Svc.PluginInterface.UiBuilder.OpenConfigUi += OpenWindow;
            Svc.PluginInterface.UiBuilder.OpenMainUi += OpenWindow;

            if(cfg.gp_Enable) GpNotify.Setup(true, this);
            if(cfg.cutscene_Enable) CutsceneEnded.Setup(true, this);
            if(cfg.chatMessage_Enable) ChatMessage.Setup(true, this);
            if(cfg.cfPop_Enable) CfPop.Setup(true, this);
            if(cfg.loginError_Enable) LoginError.Setup(true, this);
            if(cfg.mapFlag_Enable) ApproachingMapFlag.Setup(true, this);
            if(cfg.mobPulled_Enable) MobPulled.Setup(true, this);
            if(cfg.partyFinder_Enable) PartyFinder.Setup(true, this);
            if(cfg.fishBite_Enable) FishBite.Setup(true, this);

            if(Svc.PluginInterface.Reason == PluginLoadReason.Installer)
            {
                configGui.open = true;
                Notify.Warning(
                    "You have installed NotificationMaster plugin. By default, it has no modules enabled. \n" +
                    "A settings window has been opened: please configure the plugin.");
            }
            Svc.Commands.AddHandler("/pnotify", new CommandInfo(OnCommand)
            {
                HelpMessage = "open/close configuration\n" +
                "/pnotify pause|shutup|s [minutes] - pause until the timer ends or the plugin reloads\n" +
                "/pnotify resume|r - resume plugin operation"
            });
            IPC = new();
            NotificationMasterApi = new(Svc.PluginInterface);
            EzIPC.Init(this);
        });
    }

    private void OpenWindow() => configGui.open = true;

    internal void Pause(uint? minutes)
    {
        PauseUntil = PauseTimer.Deadline(Environment.TickCount64, minutes);
        audioPlayer?.Stop();
        httpMaster?.DiscardPending();
    }

    internal void Resume() => PauseUntil = 0;

    private void OnCommand(string command, string arguments)
    {
        var args = arguments.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if(args.Length == 0)
        {
            if(configGui.open) cfg.Save();
            configGui.open = !configGui.open;
            return;
        }

        switch(args[0].ToLowerInvariant())
        {
            case "pause":
            case "shutup":
            case "s":
                if(args.Length == 1)
                {
                    Pause(null);
                    Notify.Success("Notifications paused until plugin reload");
                }
                else if(args.Length == 2 && uint.TryParse(args[1], out var minutes))
                {
                    if(minutes == 0)
                    {
                        Resume();
                        Notify.Success("Notifications resumed");
                        return;
                    }
                    Pause(minutes);
                    Notify.Success($"Notifications paused for {minutes} min");
                }
                else
                {
                    Notify.Error("Enter a whole number of minutes, e.g. /pnotify pause 15");
                }
                break;
            case "resume":
            case "r":
                Resume();
                Notify.Success("Notifications resumed");
                break;
            default:
                Notify.Error("Use /pnotify, /pnotify pause [minutes] or /pnotify resume");
                break;
        }
    }

    public void Dispose()
    {
        Svc.PluginInterface.UiBuilder.OpenMainUi -= OpenWindow;
        Svc.PluginInterface.UiBuilder.OpenConfigUi -= OpenWindow;
        TrayIconManager.DestroyIcon();
        GpNotify.Setup(false, this);
        CutsceneEnded.Setup(false, this);
        ChatMessage.Setup(false, this);
        CfPop.Setup(false, this);
        LoginError.Setup(false, this);
        ApproachingMapFlag.Setup(false, this);
        MobPulled.Setup(false, this);
        FishBite.Setup(false, this);
        ThreadUpdActivated.Dispose();
        httpMaster?.Dispose();
        audioPlayer.Dispose();
        cfg.Save();
        configGui.Dispose();
        Svc.Commands.RemoveHandler("/pnotify");
        IsDisposed = true;
        ECommonsMain.Dispose();
        P = null;
    }
}
