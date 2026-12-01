using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// "Skip Objective" (pre-test addition). Hold a thumbstick click on either Touch Plus controller (or K in Desktop
    /// Testing) for <see cref="HoldSeconds"/> to skip the CURRENT objective, in the human and the hatchling phase.
    ///   - A short click still toggles the objectives panel (it toggles on release, see XRInput.ObjectivesToggleDown),
    ///     so nothing that existed changes. The clicked stick must be centred: walking or crawling with a hard push
    ///     that clicks the stick never counts.
    ///   - Progress is shown on the "Skip Objective" pill of the objectives panel (which opens if it was hidden), with
    ///     a soft tick and a haptic pulse every second, and a confirmation when the skip happens.
    ///   - After a skip the button must be released before another skip can start (no chain skipping by holding).
    ///   - Releasing early, pausing, a cinematic or a fade cancel the hold.
    /// The skip itself is done by ExperienceDirector.SkipCurrentObjective (it never simulates the skipped action).
    /// </summary>
    public class ObjectiveSkip : MonoBehaviour
    {
        public const float HoldSeconds = 4f;

        public static ObjectiveSkip Instance { get; private set; }

        public ExperienceDirector director;
        public ObjectiveTracker tracker;

        /// <summary>The current objective can be skipped now (pill shown).</summary>
        public bool Available { get; private set; }
        /// <summary>0..1 of the hold.</summary>
        public float Progress { get; private set; }
        /// <summary>Skips performed in this session (tests, log).</summary>
        public int SkipsDone { get; private set; }

        bool _needRelease;
        int _lastSecond;

        void Awake() => Instance = this;

        void Update()
        {
            if (director == null || tracker == null) return;
            float held = XRInput.SkipHoldSeconds;
            Available = director.SkipObjectiveAvailable;
            if (tracker.HUD != null) tracker.HUD.SkipAvailable = Available;

            if (held <= 0f) _needRelease = false;
            else if (!Available) _needRelease = true;   // a hold that started (or ran) while unavailable never counts

            // the first moments of a click are the objectives tap: the hold only shows once it is clearly a hold
            float p = Available && !_needRelease && held > XRInput.StickTapMax ? Mathf.Clamp01(held / HoldSeconds) : 0f;
            if (p > 0f && Progress <= 0f)
            {
                // make sure the player sees what is filling
                if (tracker.HUD != null && !tracker.HUD.Visible) tracker.HUD.Visible = true;
                _lastSecond = 0;
            }
            Progress = p;
            if (tracker.HUD != null) tracker.HUD.SkipProgress = p;
            if (p <= 0f) return;

            int second = Mathf.FloorToInt(held);
            if (second > _lastSecond && second < HoldSeconds)
            {
                _lastSecond = second;
                AudioOneShot.Play2D(SameShoreAssets.I.Clip("ui_tick"), 0.25f + 0.08f * second);
                XRInput.HapticBoth(0.12f + 0.08f * second, 0.05f);
            }
            if (held >= HoldSeconds)
            {
                _needRelease = true;
                Progress = 0f;
                if (tracker.HUD != null) tracker.HUD.SkipProgress = 0f;
                if (director.SkipCurrentObjective())
                {
                    SkipsDone++;
                    AudioOneShot.Play2D(SameShoreAssets.I.click, 0.6f);
                    XRInput.HapticBoth(0.45f, 0.12f);
                }
            }
        }
    }
}
