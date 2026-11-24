using UnityEngine;

namespace SameShore
{
    /// <summary>Shows its renderers only at night (DayCycle), fading their scale in: distant boat / town lights.</summary>
    public class NightOnly : MonoBehaviour
    {
        Renderer[] _renderers;
        Vector3[] _scales;
        float _k = -1f;

        void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _scales = new Vector3[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _scales[i] = _renderers[i].transform.localScale;
        }

        void Update()
        {
            var day = DayCycle.Instance;
            float target = day == null ? 1f : Mathf.Clamp01((day.Cycle - 1.35f) / 0.5f);
            if (Mathf.Abs(target - _k) < 0.002f) return;
            _k = target;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].enabled = _k > 0.01f;
                _renderers[i].transform.localScale = _scales[i] * Mathf.Max(0.01f, _k);
            }
        }
    }
}
