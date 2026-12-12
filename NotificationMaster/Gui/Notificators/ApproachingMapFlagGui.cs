namespace NotificationMaster;

internal unsafe partial class ConfigGui
{
    internal void DrawMapFlagConfig()
    {
        if(ImGui.Checkbox("Enable", ref p.cfg.mapFlag_Enable))
        {
            ApproachingMapFlag.Setup(p.cfg.mapFlag_Enable, p);
        }
        if(p.cfg.mapFlag_Enable)
        {
            if(Svc.Objects.LocalPlayer is not { } player)
                ImGui.TextDisabled("Waiting for your character.");
            else if(!ApproachingMapFlag.TryReadMarker(out var zone, out var flag))
                ImGui.TextDisabled("Set a map flag to see the remaining distance.");
            else if(zone != Svc.ClientState.TerritoryType)
                ImGui.TextWrapped("Your flag is in another area. Alerts start when you enter it.");
            else
            {
                var position = player.Position;
                var distance = Vector2.Distance(flag, new Vector2(position.X, position.Z));
                ImGui.TextUnformatted($"Flag distance   {distance:0} yalms");
                if(distance <= Math.Max(0, p.cfg.mapFlag_TriggerDistance))
                    ImGui.TextWrapped("Already in range. Leave the radius and return to trigger another arrival alert.");
            }

            ImGui.Checkbox("Execute actions even if game is active", ref p.cfg.mapFlag_AlwaysExecute);
            if(!p.cfg.mapFlag_AlwaysExecute && Utils.IsApplicationActivated)
                ImGui.TextWrapped("Watching starts when FFXIV is in the background.");
            ImGui.Separator();
            ImGui.Checkbox("Show tray notification", ref p.cfg.mapFlag_ShowToastNotification);
            ImGui.Checkbox("Flash taskbar icon", ref p.cfg.mapFlag_FlashTrayIcon);
            ImGui.Checkbox("Bring FFXIV to foreground", ref p.cfg.mapFlag_AutoActivateWindow);
            ForegroundWarning(p.cfg.mapFlag_AutoActivateWindow);
            ImGui.SetNextItemWidth(100f);
            if(ImGui.DragInt("Arrival radius (yalms)", ref p.cfg.mapFlag_TriggerDistance))
                p.cfg.mapFlag_TriggerDistance = Math.Max(0, p.cfg.mapFlag_TriggerDistance);
            ImGui.Checkbox("Also alert when crossing the flag's X or Y axis", ref p.cfg.mapFlag_TriggerOnCross);
            if(p.cfg.mapFlag_TriggerOnCross)
            {
                ImGui.SetNextItemWidth(100f);
                if(ImGui.DragInt("Axis crossing tolerance (yalms)", ref p.cfg.mapFlag_CrossDelta))
                    p.cfg.mapFlag_CrossDelta = Math.Max(0, p.cfg.mapFlag_CrossDelta);
            }
            DrawSoundSettings(ref p.cfg.mapFlag_SoundSettings);
            DrawHttpMaster(p.cfg.mapFlag_HttpRequests, ref p.cfg.mapFlag_HttpRequestsEnable,
                "None available");
        }
    }
}
