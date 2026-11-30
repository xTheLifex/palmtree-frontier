using System;
using System.Collections.Generic;
using System.Linq;
using Content.Server._PS.ShellMap.Components;
using Content.Server.Humanoid;
using Content.Shared._PS.Interactions;
using Content.Shared._PS.Organs;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._PS.ShellMap;

/// <summary>
/// Applies curated <see cref="HumanoidProfilePrototype"/> variants to shell-map civilians once,
/// when they spawn. The profiles are derived from the server population but are deliberate
/// variants with shifted palettes, different markings and sizes.
/// </summary>
public sealed class ShellMapCivilianAppearanceSystem : EntitySystem
{
    [Dependency] private readonly HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly MetaDataSystem _metaData = default!;

    private readonly Dictionary<string, List<HumanoidProfilePrototype>> _profilesBySpecies = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ShellMapCivilianAppearanceComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<ShellMapCivilianAppearanceComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<HumanoidAppearanceComponent>(ent.Owner, out var humanoid))
            return;

        var candidates = GetProfiles(humanoid.Species);
        if (ent.Comp.RequiredSex is { } requiredSex)
            candidates = candidates.Where(candidate => candidate.Profile.Sex == requiredSex).ToList();

        if (candidates.Count == 0)
        {
            var fallback = HumanoidCharacterProfile.RandomWithSpecies(humanoid.Species);
            _humanoid.LoadProfile(ent.Owner, fallback, humanoid);
            _metaData.SetEntityName(ent.Owner, fallback.Name);
            return;
        }

        var selected = _random.Pick(candidates);
        var profile = selected.Profile;

        if (ent.Comp.NudistGenitals)
        {
            var sex = ent.Comp.RequiredSex ?? humanoid.Sex;
            profile = profile
                .WithSex(sex)
                .WithGender(sex == Sex.Male ? Gender.Male : Gender.Female)
                .WithGenitals(BuildNudistGenitals(ent.Comp, humanoid.Species));
        }

        _humanoid.LoadProfile(ent.Owner, profile, humanoid);
        _metaData.SetEntityName(ent.Owner, profile.Name);
    }

    private GenitalOrganSettings BuildNudistGenitals(
        ShellMapCivilianAppearanceComponent component,
        ProtoId<SpeciesPrototype> species)
    {
        var settings = new GenitalOrganSettings
        {
            SemenVolume = _random.Next(30, 150),
        };

        if (component.RequiredSex == Sex.Male)
        {
            var knotted = species.Id is "Vulpkanin" or "Anthromorph";
            AddNudistOrgan(settings, knotted ? "PenisTipknotted" : "PenisHuman", GenitalType.Penis,
                component.MinGenitalSize, component.MaxGenitalSize);
            AddNudistOrgan(settings, knotted ? "BallsSheath" : "BallsSingle", GenitalType.Balls,
                component.MinGenitalSize, component.MaxGenitalSize);
        }
        else if (component.RequiredSex == Sex.Female)
        {
            AddNudistOrgan(settings, "VaginaHuman", GenitalType.Vagina, 1, 1);
            AddNudistOrgan(settings, "BreastsSplurt", GenitalType.Breasts,
                Math.Max(5, component.MinGenitalSize), Math.Min(12, component.MaxGenitalSize));
            AddNudistOrgan(settings, "ButtStandard", GenitalType.Butt, 1, 1);
        }

        return settings;
    }

    private void AddNudistOrgan(
        GenitalOrganSettings settings,
        string prototype,
        GenitalType type,
        int minSize,
        int maxSize)
    {
        if (!_prototypes.TryIndex<GenitalOrganPrototype>(prototype, out var catalog) ||
            catalog.Sizes.Count == 0)
        {
            return;
        }

        var min = Math.Clamp(minSize, 1, catalog.Sizes.Count);
        var max = Math.Clamp(maxSize, min, catalog.Sizes.Count);

        settings.Organs.Add(new GenitalOrganData
        {
            Type = type,
            Prototype = prototype,
            Size = _random.Next(min, max + 1),
            Visibility = GenitalVisibility.NeverHidden,
        });
    }

    private List<HumanoidProfilePrototype> GetProfiles(ProtoId<SpeciesPrototype> species)
    {
        if (_profilesBySpecies.TryGetValue(species.Id, out var cached))
            return cached;

        var profiles = _prototypes
            .EnumeratePrototypes<HumanoidProfilePrototype>()
            .Where(profile => profile.Profile.Species == species)
            .ToList();

        _profilesBySpecies[species.Id] = profiles;
        return profiles;
    }
}
