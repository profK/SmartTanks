using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SmartTanks.Nodes
{
    // ------------------------------------------------------------------ checks (succeed or fail, never move the tank)

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Enemy Is Visible", description: "Succeeds when nothing but the enemy lies on the straight line to it.",
        story: "Enemy is in line of sight", category: "SmartTanks", id: "d19f868edebd409f8ea97c82c4bcd570")]
    public partial class EnemyIsVisibleAction : TankAction
    {
        protected override Status Run() => Sensors.EnemyVisible ? Status.Success : Status.Failure;
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Shell Incoming", description: "Succeeds when an enemy shell is about to hit the tank.",
        story: "A shell is heading for the tank within [Range]", category: "SmartTanks", id: "f2c614e4f27c4c339a7701ce99d191bd")]
    public partial class ShellIncomingAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Range = new BlackboardVariable<float>(7f);
        protected override Status Run() => Sensors.TryGetThreat(Range.Value, out _) ? Status.Success : Status.Failure;
    }

    // ------------------------------------------------------------------ actions

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Aim At Enemy", description: "Turns the barrel towards the enemy, optionally leading a moving target.",
        story: "Aim at the enemy within [Tolerance] degrees, leading by [Lead]", category: "SmartTanks", id: "94ccee4efd9649e5822068158d77df7e")]
    public partial class AimAtEnemyAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Tolerance = new BlackboardVariable<float>(4f);
        [SerializeReference] public BlackboardVariable<float> Lead = new BlackboardVariable<float>(0f);
        protected override Status Run()
        {
            if (!Sensors.HasEnemy) return Status.Failure;
            float angle = Sensors.AngleToLeadTarget(Lead.Value);
            Command.Turn = Mathf.Abs(angle) <= Tolerance.Value ? 0f : Mathf.Clamp(angle / 25f, -1f, 1f);
            Tank.Note("Aim");
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Fire If Aligned", description: "Fires when the barrel points at a visible enemy. Always succeeds.",
        story: "Fire when aligned within [Tolerance] degrees, leading by [Lead]", category: "SmartTanks", id: "95fb6a6d7ffe4ceaae2048102c6752ec")]
    public partial class FireIfAlignedAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Tolerance = new BlackboardVariable<float>(7f);
        [SerializeReference] public BlackboardVariable<float> Lead = new BlackboardVariable<float>(0f);
        protected override Status Run()
        {
            if (!Sensors.HasEnemy || !Tank.CanFire) return Status.Success;
            if (Mathf.Abs(Sensors.AngleToLeadTarget(Lead.Value)) > Tolerance.Value || !Sensors.EnemyVisible) return Status.Success;
            Command.Fire = true;
            Tank.Note("Fire");
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Keep Distance", description: "Closes in or backs off to stay in a band of distances from the enemy. Always succeeds.",
        story: "Keep between [Min] and [Max] from the enemy", category: "SmartTanks", id: "9882a78128df4e76b7c4fda39240f079")]
    public partial class KeepDistanceAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Min = new BlackboardVariable<float>(2f);
        [SerializeReference] public BlackboardVariable<float> Max = new BlackboardVariable<float>(4f);
        protected override Status Run()
        {
            float d = Sensors.DistanceToEnemy;
            if (d > Max.Value) { Command.Throttle = 1f; Tank.Note("Close in"); }
            else if (d < Min.Value) { Command.Throttle = -0.8f; Tank.Note("Back off"); }
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Dodge Shell", description: "Drives sideways out of the path of the incoming shell, reversing if that is the shorter turn.",
        story: "Dodge the incoming shell", category: "SmartTanks", id: "f064e3aeac3b42fe9e0fad78936c1c4d")]
    public partial class DodgeShellAction : TankAction
    {
        [NonSerialized] private int _side = 1;
        [NonSerialized] private float _lastRun = float.NegativeInfinity;
        protected override Status Run()
        {
            if (Time.time - _lastRun > 0.25f) _side = UnityEngine.Random.value < 0.5f ? -1 : 1;
            _lastRun = Time.time;

            Vector2 shell = Sensors.ThreatDirection;
            if (shell == Vector2.zero) shell = Sensors.Forward;
            Vector2 sidestep = new Vector2(-shell.y, shell.x) * _side;
            float left = Sensors.Clearance(90f, 3f), right = Sensors.Clearance(-90f, 3f);
            if (Mathf.Abs(left - right) > 0.6f) sidestep = new Vector2(-shell.y, shell.x) * (left > right ? 1 : -1);

            float angle = Vector2.SignedAngle(Sensors.Forward, sidestep);
            float throttle = 1f;
            if (Mathf.Abs(angle) > 90f) { angle = Vector2.SignedAngle(Sensors.Forward, -sidestep); throttle = -1f; }
            Command.Turn = Mathf.Clamp(angle / 20f, -1f, 1f);
            Command.Throttle = Mathf.Abs(angle) < 70f ? throttle : 0f;
            Tank.Note("Dodge");
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Avoid Walls", description: "When a wall is close or the tank is jammed, turns towards open space (backing up if needed) until the way is clear. Fails when there is nothing to avoid.",
        story: "Turn away from walls closer than [Trigger] until [Clear] is open", category: "SmartTanks", id: "bc5bbf818b474ebb8d72e8a71090acb2")]
    public partial class AvoidWallsAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Trigger = new BlackboardVariable<float>(1.2f);
        [SerializeReference] public BlackboardVariable<float> Clear = new BlackboardVariable<float>(2.2f);
        [NonSerialized] private bool _active;
        [NonSerialized] private float _turn = 1f;
        protected override Status Run()
        {
            bool stuck = Tank.StuckTime > 0.4f;
            if (!_active)
            {
                if (Sensors.Clearance(0f, Trigger.Value + 0.01f) >= Trigger.Value && !stuck) return Status.Failure;
                _active = true;
                float left = Sensors.Clearance(55f, 4f) + Sensors.Clearance(100f, 4f);
                float right = Sensors.Clearance(-55f, 4f) + Sensors.Clearance(-100f, 4f);
                _turn = Mathf.Approximately(left, right) ? (UnityEngine.Random.value < 0.5f ? -1f : 1f) : (left > right ? 1f : -1f);
            }
            else if (Sensors.Clearance(0f, Clear.Value) >= Clear.Value && !stuck)
            {
                _active = false;
                return Status.Failure;
            }
            Command.Turn = _turn;
            bool jammed = Sensors.Clearance(0f, 0.8f) < 0.8f;
            Command.Throttle = jammed && Sensors.Clearance(180f, 0.8f) >= 0.8f ? -0.6f : 0f;
            Tank.Note("Avoid wall");
            return Status.Success;
        }
    }

    /// <summary>Random meandering shared by the Wander and Search nodes.</summary>
    internal sealed class Wanderer
    {
        private float _turn, _changeIn;
        public void Step(Tank tank, float throttle)
        {
            _changeIn -= Time.deltaTime;
            if (_changeIn <= 0f)
            {
                _turn = UnityEngine.Random.value < 0.4f ? 0f : (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(0.3f, 1f);
                _changeIn = UnityEngine.Random.Range(0.4f, 1.6f);
            }
            tank.Command.Turn = _turn;
            tank.Command.Throttle = throttle;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Wander", description: "Drives forward, changing its mind about turning now and then. Always succeeds.",
        story: "Wander at throttle [Throttle]", category: "SmartTanks", id: "d77a6140169e4f559c463ebab6debc58")]
    public partial class WanderAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Throttle = new BlackboardVariable<float>(0.8f);
        [NonSerialized] private Wanderer _wanderer;
        protected override Status Run()
        {
            (_wanderer ??= new Wanderer()).Step(Tank, Throttle.Value);
            Tank.Note("Wander");
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Search For Enemy", description: "Heads towards the enemy for a while, then wanders for a while, and repeats. Always succeeds.",
        story: "Search: head for the enemy for [ChaseSeconds] at [ChaseThrottle], then wander for [WanderSeconds]", category: "SmartTanks", id: "e292564da56b466a92634b7b5231bc5a")]
    public partial class SearchForEnemyAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> ChaseSeconds = new BlackboardVariable<float>(3f);
        [SerializeReference] public BlackboardVariable<float> ChaseThrottle = new BlackboardVariable<float>(0.9f);
        [SerializeReference] public BlackboardVariable<float> WanderSeconds = new BlackboardVariable<float>(1.5f);
        [NonSerialized] private Wanderer _wanderer;
        [NonSerialized] private float _phaseStart, _lastRun = float.NegativeInfinity;
        [NonSerialized] private bool _chasing;

        protected override Status Run()
        {
            float now = Time.time;
            if (now - _lastRun > 0.25f) { _chasing = true; _phaseStart = now; } // interrupted: start over
            _lastRun = now;
            if (now - _phaseStart >= (_chasing ? ChaseSeconds.Value : WanderSeconds.Value))
            {
                _chasing = !_chasing;
                _phaseStart = now;
            }

            if (_chasing && Sensors.HasEnemy)
            {
                float angle = Sensors.AngleToEnemy;
                Command.Turn = Mathf.Abs(angle) <= 15f ? 0f : Mathf.Clamp(angle / 25f, -1f, 1f);
                Command.Throttle = ChaseThrottle.Value;
                Tank.Note("Search");
            }
            else
            {
                (_wanderer ??= new Wanderer()).Step(Tank, 0.8f);
                Tank.Note("Search (wander)");
            }
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Sweep", description: "Turns at a constant rate on the spot. A sentry uses it to scan the arena.",
        story: "Sweep at turn rate [Speed]", category: "SmartTanks", id: "d06152b85ca24aef883fc8ccda53b896")]
    public partial class SweepAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Speed = new BlackboardVariable<float>(0.5f);
        protected override Status Run()
        {
            Command.Turn = Speed.Value;
            Tank.Note("Sweep");
            return Status.Success;
        }
    }

    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Read Keyboard", description: "Drives the tank from the keyboard. Slot 0: W A S D and F or Space. Slot 1: arrow keys and Right Shift or Enter.",
        story: "Drive from the keyboard", category: "SmartTanks", id: "cb62a68abb464b0dbfa5060f0176cef6")]
    public partial class ReadKeyboardAction : TankAction
    {
        protected override Status Run()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Status.Success;
            bool first = Tank.Slot == 0;
            var left = first ? kb.aKey : kb.leftArrowKey;
            var right = first ? kb.dKey : kb.rightArrowKey;
            var up = first ? kb.wKey : kb.upArrowKey;
            var down = first ? kb.sKey : kb.downArrowKey;
            Command.Turn = (left.isPressed ? 1f : 0f) - (right.isPressed ? 1f : 0f);
            Command.Throttle = (up.isPressed ? 1f : 0f) - (down.isPressed ? 1f : 0f);
            Command.Fire = first ? kb.fKey.isPressed || kb.spaceKey.isPressed : kb.rightShiftKey.isPressed || kb.enterKey.isPressed;
            Tank.Note("Human");
            return Status.Success;
        }
    }
}
