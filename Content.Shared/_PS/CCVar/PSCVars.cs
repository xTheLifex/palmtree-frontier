using Robust.Shared.Configuration;

namespace Content.Shared._PS.CCVar;

[CVarDefs]
public sealed partial class PSCVars
{
    /*
     *  Placement
     */

    /// <summary>
    /// Palmtree: extra X offset, in tiles, applied by the "SnapgridCenterOffset" placement mode so
    /// admins and mappers can nudge spawned entities slightly off tile centers. Zero disables it.
    /// </summary>
    public static readonly CVarDef<float> PlacementOffsetX =
        CVarDef.Create("ps.placement.offset_x", 0f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: extra Y offset, in tiles, applied by the "SnapgridCenterOffset" placement mode.
    /// </summary>
    public static readonly CVarDef<float> PlacementOffsetY =
        CVarDef.Create("ps.placement.offset_y", 0f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /*
     *  Ship combat
     */

    /// <summary>
    /// Palmtree: when false (default) ship turrets hold fire while the ship's own hull blocks the
    /// firing line - the turret pops "Prevented from firing" and the tactical console's status
    /// shows a warning naming nothing, the shipcombat log names the blocker. Set it to true to let
    /// turrets shoot through their own grid again.
    /// </summary>
    public static readonly CVarDef<bool> ShipCombatTurretsShootThroughHull =
        CVarDef.Create("ps.ship_combat.turrets_shoot_through_hull", false, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Palmtree: fixed relay draw per shield generator while it is maintaining the shields, in kW.
    /// </summary>
    public static readonly CVarDef<float> ShipCombatShieldMaintenancePower =
        CVarDef.Create("ps.ship_combat.shield_maintenance_power_kw", 10f, CVar.SERVER);

    /// <summary>
    /// Palmtree: relay draw per shield hit point restored by a regeneration pulse, in kW.
    /// </summary>
    public static readonly CVarDef<float> ShipCombatShieldRegenPowerPerHp =
        CVarDef.Create("ps.ship_combat.shield_regen_power_per_hp_kw", 0.6f, CVar.SERVER);

    /// <summary>
    /// Palmtree: transient relay draw added by each bolt shot, in kW.
    /// </summary>
    public static readonly CVarDef<float> ShipCombatWeaponBoltPower =
        CVarDef.Create("ps.ship_combat.weapon_bolt_power_kw", 2f, CVar.SERVER);

    /// <summary>
    /// Palmtree: transient relay draw added by each beam shot, in kW.
    /// </summary>
    public static readonly CVarDef<float> ShipCombatWeaponBeamPower =
        CVarDef.Create("ps.ship_combat.weapon_beam_power_kw", 4f, CVar.SERVER);

    /// <summary>
    /// Palmtree: transient relay draw added by each torpedo launch, in kW.
    /// </summary>
    public static readonly CVarDef<float> ShipCombatTorpedoLaunchPower =
        CVarDef.Create("ps.ship_combat.torpedo_launch_power_kw", 20f, CVar.SERVER);

    /// <summary>
    /// Palmtree: how long a weapon/torpedo transient relay draw lasts, in seconds.
    /// </summary>
    public static readonly CVarDef<float> ShipCombatActionPowerDuration =
        CVarDef.Create("ps.ship_combat.action_power_duration_seconds", 1f, CVar.SERVER);

    /// <summary>
    /// Palmtree: global torpedo tracking arc in degrees. A torpedo only steers towards a target that
    /// is inside this arc around its current heading. 0 (default) uses each prototype's own arc.
    /// </summary>
    public static readonly CVarDef<float> TorpedoTrackingArc =
        CVarDef.Create("ps.ship_combat.torpedo_tracking_arc", 0f, CVar.SERVER);

    /// <summary>
    /// Palmtree: how long a torpedo keeps steering before it gives up and flies straight, in seconds.
    /// Zero disables the limit.
    /// </summary>
    public static readonly CVarDef<float> TorpedoSteeringDuration =
        CVarDef.Create("ps.ship_combat.torpedo_steering_duration", 120f, CVar.SERVER);

    /*
     *  Bluespace Dock / Ship Registrar
     */

    /// <summary>
    /// Palmtree: whether the Bluespace Dock console accepts new operations.
    /// </summary>
    public static readonly CVarDef<bool> BluespaceDockEnabled =
        CVarDef.Create("ps.bluespace_dock.enabled", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Palmtree: fraction of a ship's appraised value charged to store it in the dock.
    /// </summary>
    public static readonly CVarDef<float> BluespaceDockStoreTax =
        CVarDef.Create("ps.bluespace_dock.store_tax", 0.10f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Palmtree: fraction of a stored ship's recorded value charged to pull it back out.
    /// </summary>
    public static readonly CVarDef<float> BluespaceDockRetrieveTax =
        CVarDef.Create("ps.bluespace_dock.retrieve_tax", 0.05f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Palmtree: fraction of a stored ship's recorded value paid out when selling it from the dock.
    /// </summary>
    public static readonly CVarDef<float> BluespaceDockStoredSellRate =
        CVarDef.Create("ps.bluespace_dock.stored_sell_rate", 0.95f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Palmtree: maximum number of ships a character may keep in the dock (0 = unlimited).
    /// </summary>
    public static readonly CVarDef<int> BluespaceDockMaxShips =
        CVarDef.Create("ps.bluespace_dock.max_ships", 0, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Palmtree: registration fee charged by the ship registrar console (0 = free).
    /// </summary>
    public static readonly CVarDef<int> ShipRegistrarFee =
        CVarDef.Create("ps.ship_registrar.fee", 0, CVar.SERVER | CVar.REPLICATED);

    /*
     *  Circuitry
     */

    /// <summary>
    /// Palmtree: emergency kill switch for the Lua circuitry runtime. When false, no new programs
    /// can start and any running programs are stopped on the next tick.
    /// </summary>
    public static readonly CVarDef<bool> CircuitryLuaEnabled =
        CVarDef.Create("ps.circuitry.lua.enabled", true, CVar.SERVER);

    /*
     *  Chat
     */

    /// <summary>
    /// Palmtree: pitch variation applied to all emote sounds. 0 disables pitch variation entirely;
    /// negative values are treated as 0. The default is 0.005 (0.5%) instead of the upstream
    /// prototype value of 0.125 (12.5%).
    /// </summary>
    public static readonly CVarDef<float> ChatEmotePitchVariation =
        CVarDef.Create("ps.chat.emote_pitch_variation",
            0.005f,
            CVar.SERVERONLY,
            "Pitch variation applied to emote sounds. 0 disables it.");

    /*
     *  Client
     */

    /// <summary>
    /// Palmtree: client-side tile overlays (ambient occlusion, roofs) skip views larger than this
    /// area, in tiles squared. The engine's tile enumerator recurses once per skipped tile and
    /// overflows the stack on very large views; raise this if you want the overlays on huge views.
    /// </summary>
    public static readonly CVarDef<float> TileOverlayAreaLimit =
        CVarDef.Create("ps.client.tile_overlay_area_limit", 4096f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: gain applied to jukebox audio streams. 1 is the server-provided volume; the
    /// options slider maps 0-100% onto 0-1.
    /// </summary>
    public static readonly CVarDef<float> JukeboxVolume =
        CVarDef.Create("ps.audio.jukebox_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: maximum strength written by the Bloom slider. The slider maps 0-100% onto
    /// 0-<see cref="BloomMax"/>; this is deliberately a fraction of the shader's full range, so
    /// 100% is a gentle bloom rather than the old full-strength effect.
    /// </summary>
    public const float BloomMax = 0.1f;

    /// <summary>
    /// Palmtree: strength of the optional soft bloom effect, 0-<see cref="BloomMax"/>. 0 disables
    /// it. The bloom shader samples the light render target so lights glow and bleed, without the
    /// distortion of the welding eye-damage effect. See
    /// <c>Content.Client/_PS/Graphics/BloomOverlay.cs</c>.
    /// </summary>
    public static readonly CVarDef<float> Bloom =
        CVarDef.Create("ps.client.bloom", 0f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: makes the main lobby menu translucent so the lobby background shows through.
    /// </summary>
    public static readonly CVarDef<bool> LobbyMenuTransparent =
        CVarDef.Create("ps.lobby_menu_transparent", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: blurs the lobby background behind the main menu card. CPU-side; no shader involved.
    /// </summary>
    public static readonly CVarDef<bool> LobbyMenuBlur =
        CVarDef.Create("ps.lobby_menu_blur", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: client opt-in for the live lobby shell map. The server must also have it enabled.
    /// </summary>
    public static readonly CVarDef<bool> LobbyShellMap =
        CVarDef.Create("ps.lobby_shell_map", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: accessibility option that mutes positional shell-map sounds (gunfire, voices,
    /// impacts) while keeping lobby music playing.
    /// </summary>
    public static readonly CVarDef<bool> LobbyShellMapMuteSounds =
        CVarDef.Create("ps.lobby_shell_map_mute_sounds", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: server-side presentation zoom for the live lobby shell-map camera. The camera's
    /// EyeComponent zoom is not networked, so the server sends this value to clients.
    /// </summary>
    public static readonly CVarDef<float> LobbyShellMapZoom =
        CVarDef.Create("ps.lobby_shell_map_zoom", 0.25f, CVar.SERVER | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: server-side live lobby shell map. When enabled, a separate map is loaded and shown
    /// behind the lobby UI through a hidden camera.
    /// </summary>
    public static readonly CVarDef<bool> LobbyShellMapEnabled =
        CVarDef.Create("ps.lobby_shell_map_enabled", true, CVar.SERVER | CVar.ARCHIVE);

    /// <summary>
    /// Palmtree: scenario used for the live lobby shell map. <c>Random</c> picks a random
    /// implemented scenario each round; any <see cref="ShellMapPrototype"/> id forces that map.
    /// </summary>
    public static readonly CVarDef<string> LobbyShellMapScenario =
        CVarDef.Create("ps.lobby_shell_map_scenario", "Random", CVar.SERVER | CVar.ARCHIVE);
}
