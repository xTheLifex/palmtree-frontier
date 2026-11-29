using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server._PS.ShellMap.Components;
using Robust.Shared.GameObjects;

namespace Content.Server._PS.ShellMap.HTN;

/// <summary>
/// Picks the shell-map goal assigned to this NPC and hands it to <c>MoveToOperator</c>. The goal
/// branch is planned after the normal combat branches, so the NPC stops to fight enemies on the
/// way and resumes the goal once no targets are visible.
/// </summary>
public sealed partial class ShellMapPickGoalOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;

    public override Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(
        NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        if (!_entManager.TryGetComponent<ShellMapGoalComponent>(owner, out var goal) || goal.Reached)
            return Task.FromResult<(bool, Dictionary<string, object>?)>((false, null));

        var xform = _entManager.GetComponent<TransformComponent>(owner);
        if (xform.Coordinates.TryDistance(_entManager, goal.Target, out var distance) && distance <= 1f)
        {
            goal.Reached = true;
            return Task.FromResult<(bool, Dictionary<string, object>?)>((false, null));
        }

        return Task.FromResult<(bool, Dictionary<string, object>?)>((true, new Dictionary<string, object>
        {
            { "TargetCoordinates", goal.Target },
        }));
    }
}
