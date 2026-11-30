using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SameShore
{
    /// <summary>
    /// "That hurt" for the hatchling (QA: biting the plastic and the gull strikes needed clearer feedback). The
    /// reference is the damage indicator of games, adapted to VR comfort: a dark red tint that closes in from the
    /// edges of the view only (URP vignette, so the centre stays clear and nothing is attached to the head), rises in a
    /// quarter of a second, throbs slowly twice like a pulse (0.6 Hz, never a flicker or a flash) and fades out over a
    /// few seconds. A low, uneasy sound and moderate haptics go with it. One global volume, no extra render pass
    /// (it shares the post-processing pass with the colour grading and the comfort vignette).
    /// </summary>
    public class HurtFeedback : MonoBehaviour
    {
        static HurtFeedback _i;
        Volume _volume;
        Vignette _vig;
        ColorAdjustments _ca;
        Coroutine _run;

        /// <summary>Peak weight of the last pulse (tests: it is visible but never a full-screen veil).</summary>
        public static float LastPeak { get; private set; }
        public static float Weight => _i != null && _i._volume != null ? _i._volume.weight : 0f;
        public static int Count { get; private set; }

        static HurtFeedback I
        {
            get
            {
                if (_i == null) _i = new GameObject("~HurtFeedback").AddComponent<HurtFeedback>();
                return _i;
            }
        }

        void Awake()
        {
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 40;
            _volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _vig = profile.Add<Vignette>(true);
            _vig.color.Override(new Color(0.42f, 0.02f, 0.02f));
            _vig.intensity.Override(0.5f);
            _vig.smoothness.Override(0.75f);
            _vig.rounded.Override(true);
            _ca = profile.Add<ColorAdjustments>(true);
            _ca.saturation.Override(-25f);
            _ca.colorFilter.Override(new Color(1f, 0.88f, 0.88f));
            _volume.sharedProfile = profile;
        }

        /// <summary>
        /// strength 0..1 (plastic ~0.85, a gull strike ~0.6); seconds = how long the feeling lasts.
        /// </summary>
        public static void Pulse(float strength, float seconds, bool haptics = true, AudioClip sound = null, float soundVolume = 0.6f)
        {
            var h = I;
            if (h._run != null) h.StopCoroutine(h._run);
            h._run = h.StartCoroutine(h.Run(Mathf.Clamp01(strength), Mathf.Max(1f, seconds)));
            Count++;
            if (sound != null) AudioOneShot.Play2D(sound, soundVolume);
            if (haptics) h.StartCoroutine(Haptics(strength));
        }

        static IEnumerator Haptics(float k)
        {
            XRInput.HapticBoth(0.35f + 0.3f * k, 0.12f, 0.3f);
            yield return new WaitForSeconds(0.55f);
            XRInput.HapticBoth(0.2f + 0.2f * k, 0.1f, 0.3f);
        }

        IEnumerator Run(float k, float seconds)
        {
            float start = _volume.weight;
            LastPeak = k;
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                _volume.weight = Mathf.Lerp(start, k, Mathf.SmoothStep(0, 1, t / 0.25f));
                yield return null;
            }
            float hold = seconds * 0.45f;
            for (float t = 0; t < hold; t += Time.deltaTime)
            {
                // two slow throbs, never below 70 % of the peak (no flicker)
                _volume.weight = k * (0.85f + 0.15f * Mathf.Cos(t * Mathf.PI * 2f * 0.6f));
                yield return null;
            }
            float from = _volume.weight, fade = seconds * 0.55f;
            for (float t = 0; t < fade; t += Time.deltaTime)
            {
                _volume.weight = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0, 1, t / fade));
                yield return null;
            }
            _volume.weight = 0f;
            _run = null;
        }

        /// <summary>Clears it immediately (respawn, ending).</summary>
        public static void Clear()
        {
            if (_i == null) return;
            if (_i._run != null) _i.StopCoroutine(_i._run);
            _i._run = null;
            _i._volume.weight = 0f;
        }
    }
}
