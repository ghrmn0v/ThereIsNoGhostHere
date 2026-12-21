// Attach to a Light. Dying-bulb flicker: mostly steady/dim, sudden dropouts, rare full blackout.
using UnityEngine;
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    public float baseIntensity = 1.0f, dimFactor = 0.55f, blackoutChance = 0.02f, checkInterval = 0.07f;
    Light l; float t, target;
    void Awake() { l = GetComponent<Light>(); target = baseIntensity; }
    void Update()
    {
        t -= Time.deltaTime;
        if (t <= 0f)
        {
            t = checkInterval * Random.Range(0.5f, 2.5f);
            float r = Random.value;
            target = r < blackoutChance ? 0f : r < 0.25f ? baseIntensity * dimFactor * Random.Range(0.3f, 1f) : baseIntensity * Random.Range(0.85f, 1f);
        }
        l.intensity = Mathf.Lerp(l.intensity, target, 0.5f);
    }
}
