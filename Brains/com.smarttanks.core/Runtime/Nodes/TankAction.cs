using System;
using Unity.Behavior;
using UnityEngine;

namespace SmartTanks.Nodes
{
    /// <summary>
    /// Base of the tank nodes. Every node finishes in the frame it runs: it either writes part of the tank's command and
    /// succeeds, or fails to say "not now". The graph's Start node repeats once per frame, so a Try In Order node
    /// re-decides from the top every frame and higher priority branches interrupt lower ones immediately.
    /// </summary>
    [Serializable]
    public abstract class TankAction : Unity.Behavior.Action
    {
        [NonSerialized] private Tank _tank;

        protected Tank Tank => _tank != null ? _tank : (_tank = GameObject.GetComponent<Tank>());
        protected TankContext Sensors => Tank.Sensors;
        protected ref TankCommand Command => ref Tank.Command;

        protected override Status OnStart() => Run();
        protected override Status OnUpdate() => Run();
        protected abstract Status Run();
    }
}
