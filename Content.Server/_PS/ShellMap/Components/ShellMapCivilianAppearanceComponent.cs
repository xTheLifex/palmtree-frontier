using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;

namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Marks a shell-map civilian that should receive a random profile from the curated
/// <see cref="HumanoidProfilePrototype"/> pool on spawn.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapCivilianAppearanceComponent : Component
{
    /// <summary>
    /// When set, only profiles with this sex can be selected.
    /// </summary>
    [DataField]
    public Sex? RequiredSex;

    /// <summary>
    /// Replaces the profile's genitals with the nudist marker's rules: male penis/balls,
    /// female splurt breasts, and no undergarments.
    /// </summary>
    [DataField]
    public bool NudistGenitals;

    [DataField]
    public int MinGenitalSize = 1;

    [DataField]
    public int MaxGenitalSize = 5;
}
