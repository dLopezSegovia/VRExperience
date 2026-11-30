using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// The hatchling's music (QA: the old soundtrack felt relaxing; on land the hatchling should feel exposed,
    /// uncertain and in danger). An adaptive, non-diegetic score made of two synchronised loops of the same length
    /// (Tools/Audio/synth_audio_qa.py, own work):
    ///   base   - a low unresolved drone and an uneven heartbeat-like pulse, always on during the crawl, a little
    ///            stronger as the hatchling gets further from the nest (tension builds up the journey);
    ///   danger - tremolo minor seconds and low drums, faded in by what threatens her right now: a gull attack in
    ///            progress, the dazzle of the lights, the giant towering over her, a hit just taken.
    /// Near the human's camp the score steps back under the human's own music (diegetic, TurtleHearing). At the sea
    /// both loops fade out and a warm major swell (relief) plays. Nothing plays in the human's day, which keeps its
    /// pleasant beach soundscape: the emotional contrast between the two bodies is carried by the sound.
    /// </summary>
    public class TurtleScore : MonoBehaviour
    {
        [SerializeField] private float baseVolume = 0.34f;
        [SerializeField] private float baseVolumeNearSea = 0.46f;
        [SerializeField] private float dangerVolume = 0.5f;

        public TurtleStory story;
        public GullEncounters gulls;
        public TurtleVitality vitality;
        public TurtleHearing hearing;
        public GiantHuman giant;

        AudioSource _base, _danger, _relief;
        bool _running, _relieved;
        float _threat, _gullBoost;

        /// <summary>0..1, what the danger layer is following now (tests).</summary>
        public float Threat => _threat;
        public float BaseLevel => _base != null ? _base.volume : 0f;
        public float DangerLevel => _danger != null ? _danger.volume : 0f;
        public bool Relieved => _relieved;

        AudioSource Src(string clip, bool loop)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = SameShoreAssets.I.Clip(clip);
            a.loop = loop;
            a.spatialBlend = 0f;
            a.playOnAwake = false;
            a.volume = 0f;
            a.priority = 40;
            return a;
        }

        void Awake()
        {
            _base = Src("turtle_tension_base_loop", true);
            _danger = Src("turtle_tension_danger_loop", true);
            _relief = Src("turtle_relief", false);
        }

        /// <summary>Starts the score (the hatchling's act). Both loops start on the same sample: they stay in sync.</summary>
        public void Begin()
        {
            _running = true;
            _relieved = false;
            _threat = 0f;
            if (_base.clip != null && !_base.isPlaying)
            {
                double at = AudioSettings.dspTime + 0.1;
                _base.PlayScheduled(at);
                if (_danger.clip != null) _danger.PlayScheduled(at);
            }
        }

        public void Stop()
        {
            _running = false;
        }

        /// <summary>A gull strike or a swallowed bag: the danger layer jumps up and settles.</summary>
        public void Hit(float k = 1f) => _gullBoost = Mathf.Max(_gullBoost, k);

        /// <summary>The sea is reached: the tension resolves.</summary>
        public void Relief()
        {
            if (_relieved) return;
            _relieved = true;
            _running = false;
            if (_relief.clip != null) { _relief.volume = 0.75f; _relief.Play(); }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool turtle = gm != null && (gm.Current == GameState.Hatchling || gm.Current == GameState.End);
            float dt = Time.deltaTime;
            float wantBase = 0f, wantDanger = 0f;
            if (_running && turtle)
            {
                float progress = story != null ? Mathf.InverseLerp(17.5f, 2f, story.DistanceToSea) : 0f;
                wantBase = Mathf.Lerp(baseVolume, baseVolumeNearSea, progress);
                // what threatens her right now
                float t = 0f;
                if (gulls != null && gulls.Running) t = Mathf.Max(t, 0.85f);
                if (vitality != null) t = Mathf.Max(t, Mathf.Clamp01(vitality.Dazzle * 1.4f) * 0.7f);
                if (story != null && story.SawGiant && !story.PassedGiant) t = Mathf.Max(t, 0.75f);
                t = Mathf.Max(t, HurtFeedback.Weight);
                _gullBoost = Mathf.MoveTowards(_gullBoost, 0f, dt * 0.25f);
                t = Mathf.Max(t, _gullBoost);
                _threat = Mathf.MoveTowards(_threat, t, dt * (t > _threat ? 1.2f : 0.25f));
                wantDanger = _threat * dangerVolume;
                // the human's music near the camp takes the foreground (diegetic), the score steps back
                if (hearing != null && hearing.On) { float duck = 1f - 0.65f * Mathf.Clamp01(hearing.Presence); wantBase *= duck; wantDanger *= Mathf.Lerp(1f, duck, 0.5f); }
            }
            float fadeOut = _relieved ? 0.35f : 0.15f;
            _base.volume = Mathf.MoveTowards(_base.volume, wantBase, dt * (wantBase > _base.volume ? 0.12f : fadeOut));
            _danger.volume = Mathf.MoveTowards(_danger.volume, wantDanger, dt * (wantDanger > _danger.volume ? 0.6f : fadeOut * 1.5f));
            if (!turtle && !_running && _base.isPlaying && _base.volume <= 0.001f) { _base.Stop(); _danger.Stop(); }
        }
    }
}
