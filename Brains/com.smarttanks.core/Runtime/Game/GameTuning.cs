using System;
using UnityEngine;

namespace SmartTanks
{
    /// <summary>
    /// Game play numbers exposed on the GameManager prefab. <see cref="Current"/> is what tanks and shells read; the
    /// GameManager sets it on Awake. Defaults match the original feel, so it also works with no manager.
    /// </summary>
    [Serializable]
    public sealed class GameTuning
    {
        public static GameTuning Current = new GameTuning();

        [Header("Tanks")]
        [Min(0f)] public float tankMoveSpeed = 4.5f;
        [Range(0.1f, 1f)] public float reverseSpeedFactor = 0.7f;
        [Tooltip("Degrees per second.")]
        [Min(0f)] public float tankTurnSpeed = 170f;

        [Header("When a tank is hit")]
        [Min(0f)] public float hitSpinSeconds = 1.2f;
        [Tooltip("Degrees per second.")]
        public float hitSpinSpeed = 600f;

        [Header("Shells")]
        [Min(0.1f)] public float bulletSpeed = 9f;
        [Min(0.1f)] public float bulletLifetime = 3f;
        [Tooltip("Wall bounces before a shell disappears.")]
        [Min(0)] public int maxBounces = 4;
        [Min(0f)] public float fireCooldown = 0.35f;
        [Min(1)] public int maxLiveBullets = 3;
    }
}
