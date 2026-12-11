using Dalamud.Interface.Utility;
using ECommons.Funding;

namespace NotificationMaster;

internal partial class ConfigGui : IDisposable
{
    internal bool open = false;
    private int customMinutes = 30;
    private bool enabledOnly;
    private long lastDeadline;
    private long lastSeconds = -1;
    private string pauseStatus;
    internal NotificationMaster p;
    internal ConfigGui(NotificationMaster p)
    {
        this.p = p;
        Svc.PluginInterface.UiBuilder.Draw += Draw;
        PatreonBanner.IsOfficialPlugin = () => true;
    }

    public void Dispose()
    {
        Svc.PluginInterface.UiBuilder.Draw -= Draw;
    }

    internal void Draw()
    {
        if(!open && !p.cfg.ShowPauseOverlay) return;
        var now = Environment.TickCount64;
        var deadline = p.PauseUntil;
        var seconds = deadline <= now ? 0L : deadline == long.MaxValue ? -1L : (deadline - now + 999) / 1000;
        if(seconds != lastSeconds || deadline != lastDeadline)
        {
            lastDeadline = deadline;
            lastSeconds = seconds;
            pauseStatus = PauseTimer.Status(now, deadline);
        }
        if(pauseStatus != null && p.cfg.ShowPauseOverlay)
        {
            var text = $"NotificationMaster+   {pauseStatus}";
            ImGuiHelpers.ForceNextWindowMainViewport();
            var dims = ImGui.CalcTextSize(text);
            ImGuiHelpers.SetNextWindowPosRelativeMainViewport(new Vector2(ImGuiHelpers.MainViewport.Size.X / 2 - dims.X / 2, 10f));
            ImGui.Begin("NotificationMasterPauseWarning", ImGuiWindowFlags.NoNav
            | ImGuiWindowFlags.NoFocusOnAppearing
            | ImGuiWindowFlags.NoTitleBar
            | ImGuiWindowFlags.NoBackground
            | ImGuiWindowFlags.AlwaysAutoResize
            | ImGuiWindowFlags.NoInputs);
            ImGui.TextColored(ImGuiColors.DalamudOrange, text);
            ImGui.End();
        }
        if(open)
        {

            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, new Vector2(650f, 200f));
            ImGui.SetNextWindowSize(new Vector2(830, 500) * ImGuiHelpers.GlobalScale, ImGuiCond.FirstUseEver);
            if(ImGui.Begin("NotificationMaster+###NotificationMaster configuration", ref open))
            {
                DrawQuickControls();
                ImGui.Separator();
                if(ImGui.Checkbox("Show pause warning over the game", ref p.cfg.ShowPauseOverlay))
                    p.cfg.Save();
                if(p.fileSelector.IsSelecting())
                {
                    ImGui.Text("Awaiting file selection...");
                }
                else
                {
                    PatreonBanner.DrawRight();
                    if(ImGui.BeginTabBar("##NMtabs", ImGuiTabBarFlags.FittingPolicyScroll))
                    {
                        DrawTab("GP replenish", DrawGpNotify, p.cfg.gp_Enable);
                        DrawTab("Cutscene ending", DrawCutsceneConfig, p.cfg.cutscene_Enable);
                        DrawTab("Chat message", DrawChatMessageGui, p.cfg.chatMessage_Enable);
                        DrawTab("Duty pop", DrawCfPopConfig, p.cfg.cfPop_Enable);
                        DrawTab("Connection error", DrawLoginErrorConfig, p.cfg.loginError_Enable);
                        DrawTab("Approaching map flag", DrawMapFlagConfig, p.cfg.mapFlag_Enable);
                        DrawTab("Mob pulled", DrawMobPulledConfig, p.cfg.mobPulled_Enable);
                        DrawTab("PartyFinder", DrawPartyFinderConfig, p.cfg.partyFinder_Enable);
                        DrawTab("Fish Notify", DrawFishBiteConfig, p.cfg.fishBite_Enable);
                        PatreonBanner.RightTransparentTab();
                        ImGui.EndTabBar();
                    }
                }
            }
            ImGui.End();
            if(!open)
            {
                p.cfg.Save();
                Notify.Success("Configuration saved");
            }
            ImGui.PopStyleVar();
        }
    }

    private static void ContinueRow(string label)
    {
        float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        float next = ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X;
        float width = ImGui.CalcTextSize(label).X + 2 * ImGui.GetStyle().FramePadding.X;
        if(next + width <= right) ImGui.SameLine();
    }

    private void DrawQuickControls()
    {
        var c = p.cfg;
        int enabled = (c.gp_Enable ? 1 : 0) + (c.cutscene_Enable ? 1 : 0) + (c.chatMessage_Enable ? 1 : 0)
            + (c.cfPop_Enable ? 1 : 0) + (c.loginError_Enable ? 1 : 0) + (c.mapFlag_Enable ? 1 : 0)
            + (c.mobPulled_Enable ? 1 : 0) + (c.partyFinder_Enable ? 1 : 0) + (c.fishBite_Enable ? 1 : 0);
        if(enabled == 0) enabledOnly = false;
        ImGui.AlignTextToFramePadding();
        if(pauseStatus != null)
        {
            ImGui.TextColored(ImGuiColors.DalamudOrange, pauseStatus);
            ContinueRow("Resume");
            if(ImGui.Button("Resume")) p.Resume();
        }
        else
        {
            if(enabled != 0) ImGui.TextColored(ImGuiColors.HealerGreen, "Notifications on");
            else ImGui.TextDisabled("No alerts enabled");
        }
        var label = pauseStatus == null ? "Pause" : "Change pause";
        ContinueRow(label);
        if(ImGui.Button(label)) ImGui.OpenPopup("##pause-options");
        if(ImGui.BeginPopup("##pause-options"))
        {
            ImGui.TextDisabled("Pause from now");
            if(ImGui.MenuItem("5 minutes")) p.Pause(5);
            if(ImGui.MenuItem("15 minutes")) p.Pause(15);
            if(ImGui.MenuItem("1 hour")) p.Pause(60);
            if(ImGui.MenuItem("Until plugin reload")) p.Pause(null);
            ImGui.Separator();
            ImGui.SetNextItemWidth(8 * ImGui.GetFontSize());
            ImGui.InputInt("Minutes", ref customMinutes);
            ImGui.BeginDisabled(customMinutes <= 0);
            if(ImGui.Button("Start timer"))
            {
                p.Pause((uint)customMinutes);
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndDisabled();
            ImGui.EndPopup();
        }
        ContinueRow("9 / 9 enabled");
        ImGui.TextDisabled($"{enabled} / 9 enabled");
        ContinueRow("   Enabled only");
        ImGui.BeginDisabled(enabled == 0);
        ImGui.Checkbox("Enabled only", ref enabledOnly);
        ImGui.EndDisabled();
    }

    private void DrawTab(string name, Action function, bool enabled)
    {
        if(enabledOnly && !enabled) return;
        var colored = false;
        if(enabled)
        {
            colored = true;
            ImGui.PushStyleColor(ImGuiCol.Text, ImGuiColors.HealerGreen);
        }
        if(ImGui.BeginTabItem(name))
        {
            if(colored) ImGui.PopStyleColor();
            ImGui.BeginChild($"##{name}-child");
            function();
            ImGui.EndChild();
            ImGui.EndTabItem();
        }
        else
        {
            if(colored) ImGui.PopStyleColor();
        }
    }

    private void ForegroundWarning(bool display)
    {
        if(display)
        {
            ImGui.TextWrapped("Windows may prevent FFXIV from taking focus. Enable taskbar flashing as a backup.");
        }
    }
}
