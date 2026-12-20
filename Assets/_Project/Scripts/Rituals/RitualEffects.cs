using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    internal static class RitualEffects
    {
        internal static void SetTint(Renderer renderer, Color color)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            renderer.SetPropertyBlock(properties);
        }

        internal static ParticleSystem CreateParticles(GameObject target, Material material, Color color, float rate)
        {
            var particles = target.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.startColor = color;
            main.startLifetime = .55f;
            main.startSpeed = .75f;
            main.startSize = .10f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = particles.emission;
            emission.rateOverTime = rate;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .16f;
            shape.angle = 23f;
            target.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            if (material != null)
            {
                var renderer = target.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                SetTint(renderer, color);
            }
            return particles;
        }
    }
}
