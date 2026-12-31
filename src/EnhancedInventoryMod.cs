using Triforge.Api;

namespace EnhancedInventory;

/// <summary>
/// Replaces the item menu: Start opens a ring of the items, over the darkened game; turn it to choose
/// the item for Y (each bottle on its own), with Link's equipment, pendants, crystals and counters beside it; L / R
/// turn to the other mods' inventory pages.
/// Built on the modding API only (Player, Game.Items, Game.Items.Mods, the HD screens). Its options (the mods' menu): the
/// ring on or off (the game's own menu then), the animations' speed, how dark the game gets, the equipment's column.
/// </summary>
public sealed class EnhancedInventoryMod : Mod
{
    public override string Id => "EnhancedInventory";
    public override string Name => "Enhanced inventory"; // Catalogue metadata stays English in this UI-only prototype.
    public override Version Version => new(1, 3, 0);
    public override string Author => "Triforge";
    public override string Website => "https://github.com/Lejiww/Triforge-EnhancedInventory";
    public override string Description =>
        "Start opens a ring of your items: turn it to choose the item for Y (each bottle apart), see your " +
        "equipment, pendants and crystals; L / R turn to the other mods' inventory pages. Replaces the game's item menu.";

    internal static ModContext Log;   // (for its screens, which have no mod at hand: its log)
    private static ModSettings s_settings;

    private static string[] SpeedNames => new[] { PrototypeText.Get("Normal"), PrototypeText.Get("Fast"), PrototypeText.Get("None") };
    private static readonly float[] kSpeedTimes = { 1f, 0.5f, 0.0001f };

    /// <summary>The ring replaces the game's item menu (else Start opens the game's own).</summary>
    internal static bool Enabled { get => s_settings.Get("Enabled", true); set => s_settings.Set("Enabled", value); }

    private static int Speed { get => Math.Clamp(s_settings.Get("Animations", 0), 0, SpeedNames.Length - 1); set => s_settings.Set("Animations", value); }

    /// <summary>The animations' lengths times this (opening, closing, turning the pages): 1, 0.5 or almost 0.</summary>
    internal static float AnimationTime => kSpeedTimes[Speed];

    /// <summary>How dark the game gets behind the ring, in percent.</summary>
    internal static int Darkness { get => Math.Clamp(s_settings.Get("Darkness", 62), 30, 90); set => s_settings.Set("Darkness", value); }

    /// <summary>Link's equipment, pendants, crystals and counters beside the ring.</summary>
    internal static bool ShowEquipment { get => s_settings.Get("Equipment", true); set => s_settings.Set("Equipment", value); }

    // Its part on the server: none - its item ring is each player's own screen: the server decides nothing of it.
    public override void LoadServer(ModServer server) { }

    public override void Load(ModContext ctx)
    {
        Log = ctx;
        s_settings = ctx.Settings;
        PrototypeText.Initialize(ctx);
        ctx.AddMenu(PrototypeText.Get("Enhanced inventory"), BuildMenu);
        // Start, when the game would open its menu: the ring instead (the game never sees that press).
        Game.Events.Input.Read.Subscribe(e =>
        {
            if (!Enabled || (e.Pressed & Buttons.Start) == 0 || !Game.Link.CanOpenMenu || Game.Ui.Screens.IsOpen)
                return;
            e.Held &= ~Buttons.Start;
            Game.Ui.Screens.Open(new RingScreen());
        });
    }

    private static ModMenu BuildMenu() => new ModMenu(PrototypeText.Get("Enhanced inventory"), PrototypeText.Get("The ring of items"))
        .Toggle(PrototypeText.Get("Ring of items"), () => Enabled, v => Enabled = v,
            help: PrototypeText.Get("On: Start opens the ring. Off: Start opens the game's own item menu (the other mods' inventory pages are still there, turned with L / R)."))
        .Choice(PrototypeText.Get("Animations"), SpeedNames, () => Speed, i => Speed = i,
            help: PrototypeText.Get("How fast the ring opens and closes and the pages slide: normal, twice as fast, or at once."),
            enabled: () => Enabled)
        .Slider(PrototypeText.Get("Darkness"), 30, 90, () => Darkness, v => Darkness = v, step: 4, format: v => $"{v} %",
            help: PrototypeText.Get("How dark the game gets behind the ring."), enabled: () => Enabled)
        .Toggle(PrototypeText.Get("Equipment beside the ring"), () => ShowEquipment, v => ShowEquipment = v,
            help: PrototypeText.Get("Link's equipment, pendants, crystals, rupees, bombs, arrows, keys and pieces of heart beside the ring."),
            enabled: () => Enabled);
}
