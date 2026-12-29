using System.Collections.Generic;
using UnityEngine;

namespace SmartTanks
{
    /// <summary>
    /// What a tank's behavior graph can see: the enemy, walls and incoming shells. All sensing is done with physics
    /// queries, so brains react to the real arena rather than to hidden state.
    /// </summary>
    public sealed class TankContext
    {
        private const float SensorRadius = 0.3f;
        private static readonly List<RaycastHit2D> Hits = new List<RaycastHit2D>(8);

        public Tank Self { get; }
        public Tank Enemy => Self.Enemy;
        /// <summary>Heading of the shell found by the last successful <see cref="TryGetThreat"/>.</summary>
        public Vector2 ThreatDirection { get; private set; }

        public TankContext(Tank self) { Self = self; }

        public Vector2 Position => Self.Position;
        public Vector2 Forward => Self.Forward;
        public bool HasEnemy => Enemy != null;

        public float DistanceToEnemy => HasEnemy ? Vector2.Distance(Position, Enemy.Position) : float.PositiveInfinity;

        /// <summary>Signed angle in degrees from the tank's heading to the enemy. Positive means the enemy is to the left.</summary>
        public float AngleToEnemy => HasEnemy ? Vector2.SignedAngle(Forward, Enemy.Position - Position) : 0f;

        /// <summary>Signed angle to where the enemy will be when a shell fired now would arrive (first order lead).</summary>
        public float AngleToLeadTarget(float leadFactor)
        {
            if (!HasEnemy) return 0f;
            float travel = DistanceToEnemy / Bullet.Speed * leadFactor;
            Vector2 target = Enemy.Position + Enemy.Velocity * travel;
            return Vector2.SignedAngle(Forward, target - Position);
        }

        /// <summary>True when nothing but the enemy lies on the straight line to the enemy.</summary>
        public bool EnemyVisible
        {
            get
            {
                if (!HasEnemy) return false;
                Vector2 to = Enemy.Position - Position;
                Hits.Clear();
                Physics2D.Raycast(Position, to.normalized, new ContactFilter2D { useTriggers = false }, Hits, to.magnitude + 0.5f);
                Hits.Sort((a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit2D h in Hits)
                {
                    if (h.collider.attachedRigidbody == Self.Body) continue;
                    return h.collider.attachedRigidbody == Enemy.Body;
                }
                return false;
            }
        }

        /// <summary>Distance to the nearest wall in the direction rotated by <paramref name="angleDegrees"/> from the heading.</summary>
        public float Clearance(float angleDegrees, float max)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, angleDegrees) * Forward;
            Hits.Clear();
            Physics2D.CircleCast(Position, SensorRadius, dir, new ContactFilter2D { useTriggers = false }, Hits, max);
            Hits.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit2D h in Hits)
            {
                if (h.collider.attachedRigidbody != null) continue; // tanks are not walls
                return h.distance;
            }
            return max;
        }

        /// <summary>Finds the most urgent shell heading towards this tank.</summary>
        public bool TryGetThreat(float range, out Bullet threat)
        {
            threat = null;
            float soonest = float.PositiveInfinity;
            foreach (Bullet b in Bullet.Active)
            {
                if (b.Owner == Self && b.Bounces == 0) continue; // own shells only matter after a ricochet
                Vector2 r = Position - b.Position;
                float closing = Vector2.Dot(r, b.Direction);
                if (closing <= 0f || closing > range) continue;
                float miss = Mathf.Abs(b.Direction.x * r.y - b.Direction.y * r.x);
                if (miss > 0.9f) continue;
                float time = closing / Bullet.Speed;
                if (time < soonest) { soonest = time; threat = b; }
            }
            if (threat != null) ThreatDirection = threat.Direction;
            return threat != null;
        }
    }
}
