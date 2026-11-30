using System.Collections;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// VR-safe fade: a sphere around the head drawn on top of everything. All player
    /// relocations happen while fully faded, so the camera never jumps in view.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        [SerializeField] private Color color = Color.black;
        [SerializeField] private float radius = 0.4f;

        public float Alpha { get; private set; }
        Material _mat;
        GameObject _sphere;

        void Awake()
        {
            Instance = this;
        }

        void EnsureSphere()
        {
            if (_sphere != null) return;
            Transform head = PlayerRig.Head;
            if (head == null) return;
            _sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sphere.name = "~FadeSphere";
            Destroy(_sphere.GetComponent<Collider>());
            _sphere.transform.SetParent(head, false);
            _sphere.transform.localScale = Vector3.one * radius * 2f;
            var r = _sphere.GetComponent<MeshRenderer>();
            _mat = new Material(SameShoreAssets.I.fade);
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Apply(Alpha);
        }

        /// <summary>Fade colour (black by default; deep teal under the final wave).</summary>
        public void SetColor(Color c)
        {
            color = c;
            Apply(Alpha);
        }

        public void SetImmediate(float a)
        {
            EnsureSphere();
            Apply(a);
        }

        /// <summary>Sets the veil immediately (driven frame by frame by a sequence).</summary>
        public void SetAlphaDirect(float a)
        {
            EnsureSphere();
            Apply(Mathf.Clamp01(a));
        }

        public Coroutine FadeTo(float target, float seconds) => StartCoroutine(Run(target, seconds));

        IEnumerator Run(float target, float seconds)
        {
            EnsureSphere();
            float start = Alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                Apply(Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, t / seconds)));
                yield return null;
            }
            Apply(target);
        }

        /// <summary>
        /// Brief coloured flash (a gull strike, a camera flash) on its own layer over the fade. QA fix: the old version
        /// swapped the fade colour and restored "the previous one" at the end, so two overlapping flashes (e.g. the
        /// giant's white photo flash and a gull strike) left the fade colour WHITE for good, and every later fade
        /// (checkpoint, recalibration, the gull's capture) went to a full white screen. Now the fade colour is never
        /// touched by a flash, and concurrent flashes simply take the strongest value.
        /// </summary>
        public void Flash(Color c, float peak, float seconds) => StartCoroutine(RunFlash(c, peak, seconds));

        Color _flashColor;
        float _flashAlpha;
        int _flashes;

        IEnumerator RunFlash(Color c, float peak, float seconds)
        {
            EnsureSphere();
            _flashes++;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float a = peak * (1f - t / seconds);
                if (a >= _flashAlpha || _flashes == 1) { _flashColor = c; _flashAlpha = a; }
                Apply(Alpha);
                yield return null;
            }
            _flashes--;
            if (_flashes <= 0) { _flashes = 0; _flashAlpha = 0f; }
            Apply(Alpha);
        }

        /// <summary>Current flash veil (tests: comfort of the glare).</summary>
        public float FlashAlpha => _flashAlpha;
        public Color FadeColor => color;

        void Apply(float a)
        {
            Alpha = a;
            if (_mat == null) return;
            // flash composited over the fade ("over" operator), so the fade colour itself never changes
            float fa = Mathf.Clamp01(_flashAlpha);
            float outA = fa + a * (1f - fa);
            Color c = outA > 1e-4f ? (_flashColor * fa + color * a * (1f - fa)) / outA : color;
            c.a = outA;
            _mat.SetColor("_Color", c);
            _sphere.SetActive(outA > 0.001f);
        }
    }
}
