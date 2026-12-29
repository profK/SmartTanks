using System.Collections.Generic;
using UnityEngine;

namespace SmartTanks
{
    /// <summary>
    /// A shell that ricochets off walls. It moves by sweeping a circle each physics step, so it never tunnels through
    /// thin walls. It can hit its own tank after a ricochet, as in the original game.
    /// </summary>
    public sealed class Bullet : MonoBehaviour
    {
        public static float Speed => GameTuning.Current.bulletSpeed;
        public const float Radius = 0.11f;
        public static float Lifetime => GameTuning.Current.bulletLifetime;
        public static int MaxBounces => GameTuning.Current.maxBounces;
        private const float OwnerGraceSeconds = 0.15f;

        public static readonly List<Bullet> Active = new List<Bullet>();
        private static readonly List<RaycastHit2D> Hits = new List<RaycastHit2D>(8);

        public Tank Owner { get; private set; }
        public Vector2 Direction { get; private set; }
        public Vector2 Velocity => Direction * Speed;
        public Vector2 Position => transform.position;
        public int Bounces { get; private set; }
        private float _age;

        public static Bullet Spawn(Tank owner, Vector2 position, Vector2 direction)
        {
            var go = new GameObject("Bullet");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (Radius * 2f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Circle;
            sr.color = Color.Lerp(owner.TankColor, Color.white, 0.55f);
            sr.sortingOrder = 5;
            var bullet = go.AddComponent<Bullet>();
            bullet.Owner = owner;
            bullet.Direction = direction.normalized;
            return bullet;
        }

        public static int CountOwnedBy(Tank tank)
        {
            int n = 0;
            foreach (Bullet b in Active) if (b.Owner == tank) n++;
            return n;
        }

        public static void ClearAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--) if (Active[i] != null) Destroy(Active[i].gameObject);
            Active.Clear();
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private void FixedUpdate()
        {
            _age += Time.fixedDeltaTime;
            if (_age > Lifetime) { Destroy(gameObject); return; }

            Vector2 pos = transform.position;
            float remaining = Speed * Time.fixedDeltaTime;
            var filter = new ContactFilter2D { useTriggers = false };

            for (int step = 0; step < 4 && remaining > 1e-4f; step++)
            {
                Hits.Clear();
                Physics2D.CircleCast(pos, Radius, Direction, filter, Hits, remaining);
                Hits.Sort((a, b) => a.distance.CompareTo(b.distance));

                RaycastHit2D? wall = null;
                foreach (RaycastHit2D hit in Hits)
                {
                    Tank tank = hit.collider.GetComponentInParent<Tank>();
                    if (tank == null) { wall = hit; break; }
                    if (tank == Owner && _age < OwnerGraceSeconds) continue;
                    if (tank.TakeHit(Owner))
                    {
                        Destroy(gameObject);
                        return;
                    }
                    // A spinning tank is harmless and invulnerable: the shell passes through.
                }

                if (wall == null) { pos += Direction * remaining; break; }

                RaycastHit2D w = wall.Value;
                remaining -= w.distance;
                pos = w.centroid + w.normal * 0.002f;
                Direction = Vector2.Reflect(Direction, w.normal).normalized;
                Bounces++;
                Sfx.Play(Sfx.Kind.Bounce);
                if (Bounces > MaxBounces) { Destroy(gameObject); return; }
            }
            transform.position = pos;
        }
    }
}
