using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._PS.ShellMap;

/// <summary>
/// Palmtree: describes one lobby shell-map scenario. A scenario owns a map file and the director
/// behavior that runs on it. Add new maps as prototypes; the server picks one at startup and
/// again after every round restart.
/// </summary>
[Prototype("shellMap")]
public sealed partial class ShellMapPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Map file loaded for this scenario. Kept as a string so planned scenarios can be defined
    /// before their map files exist; the server checks the file at load time.
    /// </summary>
    [DataField(required: true)]
    public string MapPath { get; private set; } = string.Empty;

    /// <summary>
    /// Director behavior to run on the loaded map.
    /// </summary>
    [DataField]
    public ShellMapDirector Director { get; private set; } = ShellMapDirector.None;

    /// <summary>
    /// Minimum ambient light applied to the whole map. Null leaves the map black outside light
    /// sources.
    /// </summary>
    [DataField]
    public Color? AmbientLight { get; private set; }

    /// <summary>
    /// Optional lobby music tracks for this scenario. One is picked at random and the selection
    /// rotates when a track ends. When empty the normal lobby playlist is used.
    /// </summary>
    [DataField]
    public List<ResPath> Music { get; private set; } = new();
}

/// <summary>
/// Selects the director that runs on a shell-map scenario.
/// </summary>
public enum ShellMapDirector : byte
{
    /// <summary>
    /// No director. The map is presentation-only.
    /// </summary>
    None,

    /// <summary>
    /// Hostile waves, friendly defenders, goals and combat voice lines.
    /// </summary>
    Defense,

    /// <summary>
    /// Passive civilians, exploration goals and beach ball games.
    /// </summary>
    Passive,
}
