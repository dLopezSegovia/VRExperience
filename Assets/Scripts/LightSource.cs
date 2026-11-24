using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marca una luz como "atractiva" para la tortuga (linterna, luna, luces del hotel...).
/// La tortuga (día 2) consulta GetInfluence / GetStrongestSource con su posición.
/// Si es un foco (Spot), solo influye si la tortuga está dentro del cono:
/// una linterna tirada que apunta a otro lado no afecta a la tortuga.
/// </summary>
[RequireComponent(typeof(Light))]
public class LightSource : MonoBehaviour
{
    public static readonly List<LightSource> All = new List<LightSource>();

    [SerializeField, Range(0f, 3f)] private float strength = 1f;

    private Light _light;

    /// <summary>
    /// Perceptual source: pulls the hatchling without rendering a real light (the sea/sky glow, or festoon spans
    /// whose glow is drawn with halos). Its Light component only provides range/type and stays disabled.
    /// </summary>
    [SerializeField] private bool perceptual;
    public bool Perceptual { get => perceptual; set => perceptual = value; }
    /// <summary>On/off for perceptual sources.</summary>
    public bool Lit { get; set; } = true;

    public bool IsOn => _light != null && isActiveAndEnabled && (perceptual ? Lit : _light.enabled);

    private void Awake() => _light = GetComponent<Light>();
    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    /// <summary>0 = no influye. Valores mayores = más atracción.</summary>
    public float GetInfluence(Vector3 targetPosition)
    {
        if (!IsOn) return 0f;

        Vector3 toTarget = targetPosition - transform.position;
        float distance = toTarget.magnitude;
        if (distance > _light.range) return 0f;

        // perceived brightness: inverse-square-like near the source, windowed to zero at the light's range
        float x = distance / _light.range;
        float window = (1f - x * x) * (1f - x * x);
        float d0 = _light.range * 0.35f;
        float falloff = window / (1f + (distance / d0) * (distance / d0)) * 2f;
        float cone = 1f;

        if (_light.type == LightType.Spot)
        {
            float halfAngle = _light.spotAngle * 0.5f;
            float angle = Vector3.Angle(transform.forward, toTarget);
            if (angle > halfAngle) return 0f;                 // fuera del cono
            cone = Mathf.Clamp01((1f - angle / halfAngle) * 2f); // borde suave
        }

        return strength * falloff * cone;
    }

    /// <summary>¿Es luz artificial (linterna, hotel)? La del horizonte marino es natural.</summary>
    public bool IsArtificial => artificial;
    [SerializeField] private bool artificial = true;

    public float Strength { get => strength; set => strength = value; }

    /// <summary>
    /// Suma de todas las fuentes: dirección (horizontal) ponderada por influencia.
    /// La magnitud indica cuánto tira la luz; artificialShare = parte que viene de luz artificial.
    /// </summary>
    public static Vector3 GetNetPull(Vector3 position, out float artificialShare) =>
        GetNetPull(position, Vector3.zero, out artificialShare);

    /// <summary>Largest angle (deg) the artificial lights can bend the natural (horizon) direction.</summary>
    public static float MaxArtificialDeviation = 28f;

    /// <summary>
    /// Natural light (the brighter sky over the sea) is the main reference; artificial lights add their pull, but
    /// the resulting direction can only turn away from the natural one by <see cref="MaxArtificialDeviation"/>
    /// degrees (they confuse and deviate, they do not take over). With 'facing' (the hatchling's forward), sources
    /// in front of it weigh more than those behind (they are what it sees). Magnitude = how strongly it pulls.
    /// </summary>
    public static Vector3 GetNetPull(Vector3 position, Vector3 facing, out float artificialShare)
    {
        Vector3 nat = Vector3.zero, art = Vector3.zero;
        float natW = 0f, artW = 0f;
        bool useFacing = facing.sqrMagnitude > 0.01f;
        foreach (LightSource source in All)
        {
            float value = source.GetInfluence(position);
            if (value <= 0f) continue;
            Vector3 dir = source.transform.position - position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) continue;
            // a light hanging right overhead has no direction for the hatchling: its pull fades out underneath
            // (otherwise it would circle below the bulb forever instead of being able to crawl away)
            value *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1.4f, dir.magnitude));
            if (value <= 0f) continue;
            Vector3 n = dir.normalized;
            if (useFacing) value *= Mathf.Lerp(0.45f, 1f, (Vector3.Dot(facing, n) + 1f) * 0.5f);
            if (source.artificial) { art += n * value; artW += value; }
            else { nat += n * value; natW += value; }
        }
        float total = natW + artW;
        artificialShare = total > 0f ? artW / total : 0f;
        if (nat.sqrMagnitude < 1e-6f) return art;          // no view of the horizon: only the artificial lights
        Vector3 combined = nat + art;
        if (combined.sqrMagnitude < 1e-6f) return nat;
        float angle = Mathf.Clamp(Vector3.SignedAngle(nat, combined, Vector3.up), -MaxArtificialDeviation, MaxArtificialDeviation);
        float mag = Mathf.Max(nat.magnitude, Mathf.Min(combined.magnitude, nat.magnitude * 1.6f));
        return Quaternion.Euler(0f, angle, 0f) * nat.normalized * mag;
    }

    /// <summary>Devuelve la fuente con más influencia sobre una posición (o null).</summary>
    public static LightSource GetStrongestSource(Vector3 position, out float influence)
    {
        LightSource best = null;
        influence = 0f;
        foreach (LightSource source in All)
        {
            float value = source.GetInfluence(position);
            if (value > influence)
            {
                influence = value;
                best = source;
            }
        }
        return best;
    }
}
