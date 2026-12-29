using System;
using System.Collections.Generic;
using Unity.Behavior;
using UnityEngine;

namespace SmartTanks
{
    /// <summary>What a brain asks the tank to do this tick.</summary>
    public struct TankCommand
    {
        /// <summary>-1 (clockwise) to +1 (counter clockwise).</summary>
        public float Turn;
        /// <summary>-1 (reverse) to +1 (forward).</summary>
        public float Throttle;
        public bool Fire;
    }

    /// <summary>
    /// A tank. It has no idea who drives it: a Unity Behavior graph (its brain) runs on a <see cref="BehaviorGraphAgent"/>
    /// every frame and writes a <see cref="TankCommand"/>, which the tank carries out each physics step.
    /// Swap brains by assigning a different graph with <see cref="SetBrain"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)] // reset the command before the agent's graph runs
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Tank : MonoBehaviour
    {
        // Tunable from the GameManager prefab; see GameTuning.
        public static float MoveSpeed => GameTuning.Current.tankMoveSpeed;
        public static float ReverseFactor => GameTuning.Current.reverseSpeedFactor;
        public static float TurnSpeed => GameTuning.Current.tankTurnSpeed;
        public static float SpinSeconds => GameTuning.Current.hitSpinSeconds;
        public static float SpinSpeed => GameTuning.Current.hitSpinSpeed;
        public static float FireCooldown => GameTuning.Current.fireCooldown;
        public static int MaxLiveBullets => GameTuning.Current.maxLiveBullets;
        public const float MuzzleDistance = 0.62f;

        /// <summary>Raised when a tank is hit: (scorer, victim). The scorer is the opponent after a self hit.</summary>
        public static event Action<Tank, Tank> Scored;

        public int Slot { get; private set; }
        public Color TankColor { get; private set; }
        public Tank Enemy { get; set; }
        public int Score { get; set; }
        /// <summary>The behavior graph asset currently driving this tank.</summary>
        public BehaviorGraph Brain { get; private set; }
        public TankContext Sensors { get; private set; }
        /// <summary>Written by the graph's nodes each frame; applied in the next physics step.</summary>
        public TankCommand Command;
        public Rigidbody2D Body { get; private set; }
        public Vector2 Position => Body.position;
        public Vector2 Forward => Quaternion.Euler(0f, 0f, Body.rotation) * Vector2.up;
        public Vector2 Velocity => Body.linearVelocity;
        public bool IsSpinning => _spinLeft > 0f;
        public float StuckTime { get; private set; }
        public bool CanFire => !IsSpinning && _cooldownLeft <= 0f && Bullet.CountOwnedBy(this) < MaxLiveBullets;
        /// <summary>Names of the action nodes that ran this frame, for the HUD.</summary>
        public string ActiveAction => _notesShown.Count == 0 ? "-" : string.Join("+", _notesShown);

        private BehaviorGraphAgent _agent;
        private readonly List<string> _notes = new List<string>(), _notesShown = new List<string>();
        private bool _fireLatch;
        private float _spinLeft, _cooldownLeft;
        private int _spinSign = 1;

        public static Tank Create(int slot, Color color, Vector2 position, float rotationDegrees)
        {
            var go = new GameObject("Tank " + (slot + 1));
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotationDegrees));
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Tank;
            sr.color = color;
            sr.sortingOrder = 10;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.82f, 0.9f);
            box.offset = new Vector2(0f, -0.03f);

            var tank = go.AddComponent<Tank>();
            tank.Slot = slot;
            tank.TankColor = color;
            tank.Body = rb;
            tank.Sensors = new TankContext(tank);
            tank._agent = go.AddComponent<BehaviorGraphAgent>();
            return tank;
        }

        /// <summary>Puts a different graph in charge. The agent instantiates it fresh, so no node state carries over.</summary>
        public void SetBrain(BehaviorGraph brain)
        {
            Brain = brain;
            Command = default;
            _agent.Graph = brain;
        }

        /// <summary>Called by action nodes so the HUD can show what the tank is doing.</summary>
        public void Note(string action) => _notes.Add(action);

        private void Update()
        {
            _fireLatch |= Command.Fire; // the graph ran last frame; a physics step may not have happened since
            Command = default;
            _notesShown.Clear();
            _notesShown.AddRange(_notes);
            _notes.Clear();
        }

        public void ResetTo(Vector2 position, float rotationDegrees)
        {
            Body.position = position;
            Body.rotation = rotationDegrees;
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;
            _spinLeft = 0f;
            _cooldownLeft = 0f;
            StuckTime = 0f;
            if (Brain != null) SetBrain(Brain);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            _cooldownLeft = Mathf.Max(0f, _cooldownLeft - dt);

            if (_spinLeft > 0f)
            {
                _spinLeft -= dt;
                _fireLatch = false;
                Body.linearVelocity = Vector2.zero;
                Body.angularVelocity = SpinSpeed * _spinSign;
                return;
            }

            float turn = Mathf.Clamp(Command.Turn, -1f, 1f);
            float throttle = Mathf.Clamp(Command.Throttle, -1f, 1f);
            Body.angularVelocity = turn * TurnSpeed;
            Body.linearVelocity = Forward * (throttle * MoveSpeed * (throttle < 0f ? ReverseFactor : 1f));
            if (_fireLatch) { _fireLatch = false; TryFire(); }

            bool trying = Mathf.Abs(throttle) > 0.3f;
            StuckTime = trying && Body.linearVelocity.magnitude < MoveSpeed * Mathf.Abs(throttle) * 0.3f ? StuckTime + dt : 0f;
        }

        public bool TryFire()
        {
            if (!CanFire) return false;
            _cooldownLeft = FireCooldown;
            Bullet.Spawn(this, Position + Forward * MuzzleDistance, Forward);
            Sfx.Play(Sfx.Kind.Fire);
            return true;
        }

        /// <summary>Returns false if the tank is spinning out and the shell should fly on.</summary>
        public bool TakeHit(Tank shooter)
        {
            if (IsSpinning) return false;
            _spinLeft = SpinSeconds;
            _spinSign = UnityEngine.Random.value < 0.5f ? -1 : 1;
            Sfx.Play(Sfx.Kind.Hit);
            Tank scorer = shooter == this ? Enemy : shooter;
            if (scorer != null) scorer.Score++;
            Scored?.Invoke(scorer, this);
            return true;
        }
    }
}
