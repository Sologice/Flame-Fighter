using System.Collections.Generic;
using UnityEngine;
using FlameFighter.Fire;

namespace FlameFighter.Water
{
    [RequireComponent(typeof(ParticleSystem))]
    public class WaterCollision : MonoBehaviour
    {
        [SerializeField] private float damagePerParticle = 5f;
        [SerializeField] private float baseBonusMultiplier = 1.75f;

        private ParticleSystem waterParticles;
        private readonly List<ParticleCollisionEvent> collisionEvents = new List<ParticleCollisionEvent>();

        private void Awake()
        {
            waterParticles = GetComponent<ParticleSystem>();
        }

        private void OnParticleCollision(GameObject other)
        {
            if (!other.TryGetComponent(out Flammable flammable) || !flammable.IsBurning) return;

            int count = waterParticles.GetCollisionEvents(other, collisionEvents);
            for (int i = 0; i < count; i++)
            {
                Vector3 hitPoint = collisionEvents[i].intersection;
                flammable.Extinguish(damagePerParticle, hitPoint, baseBonusMultiplier);

                if (!flammable.IsBurning) break;
            }
        }
    }
}