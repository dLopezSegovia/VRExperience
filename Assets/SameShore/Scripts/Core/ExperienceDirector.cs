using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SameShore
{
    public enum ExperienceMode { Full, HumanOnly, TurtleOnly }

    /// <summary>
    /// Narrative director (storyboard v2).
    ///   ACT I  - THE HUMAN: A PERFECT DAY AT THE BEACH. Afternoon on the chair (drink, music, can toss),
    ///            sandcastle (the dug hole stays), snack (the wrapper blows away), sunset (music up, fireworks),
    ///            night (light string from the umbrella to the nest), flashlight and hatching nest, the photo.
    ///   ACT II - THE TURTLE: A JOURNEY TO SURVIVE. The same night, a few minutes earlier, 8 cm above the sand:
    ///            the cans, the hole, the lights, the gulls, the "jellyfish", the giant and the flash, the sea.
    ///   ENDING - the wave, darkness, a gull. SAME SHORE.
    /// Both bodies share one scene, so everything the human left behind is physically there for the hatchling;
    /// BeachLog keeps the timeline (music, fireworks, the human's night walk and the photo) for the replay.
    /// Every relocation of the player happens under a full fade.
    /// </summary>
    public class ExperienceDirector : MonoBehaviour
    {
        /// <summary>Set before reloading the scene to skip the menu.</summary>
        public static ExperienceMode? PendingMode;

        [Header("Systems")]
        [SerializeField] private PlayerPhaseSwitcher phaseSwitcher;
        [SerializeField] private TurtleController turtle;
        [SerializeField] private HumanController human;
        [SerializeField] private HumanSeat seat;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private PerceptionController perception;
        [SerializeField] private AmbientAudio ambient;
        [SerializeField] private ObjectiveTracker objectives;
        [SerializeField] private FinalWave finalWave;
        [SerializeField] private NestController nest;
        [SerializeField] private TurtleFX turtleFX;
        [SerializeField] private DayCycle day;
        [SerializeField] private BeachLog log;
        [SerializeField] private TurtleStory turtleStory;
        [SerializeField] private GullEncounters gulls;

        [Header("Act I")]
        [SerializeField] private Transform chairSeat;
        [SerializeField] private Transform towel;
        [SerializeField] private BeachDrink drink;
        [SerializeField] private MusicPlayer music;
        [SerializeField] private CanTossGame canToss;
        [SerializeField] private SandcastleSite castle;
        [SerializeField] private VRGrabbable shovel;
        [SerializeField] private Sandwich sandwich;
        [SerializeField] private WindBag bag;
        [SerializeField] private FireworksShow fireworks;
        [SerializeField] private LightGarland garland;
        [SerializeField] private Flashlight flashlight;
        [SerializeField] private PhoneCamera phone;
        [SerializeField] private PhotoHatchling photoTurtle;
        [SerializeField] private Transform photoTurtleStart;

        [Header("Places")]
        [SerializeField] private Transform humanStart;
        [SerializeField] private Transform sea;

        [Header("Timing")]
        [SerializeField] private float fadeSeconds = 1.2f;
        [SerializeField] private float idleTipSeconds = 40f;

        public ExperienceMode Mode { get; private set; }
        public bool Paused { get; private set; }
        public string Scene { get; private set; } = "";

        UIPanel _menu, _subtitle, _end, _hint, _pause;
        TextMeshPro _subText, _endTitle, _endBody, _hintText;
        bool _busy, _skip, _ending;
        float _hintUntil;
        Action _skipAction;

        // ================================================================== startup
        TurtleScore score;

        void Start()
        {
            BuildUI();
            // QA: the hatchling's adaptive score (tension on land, danger layer, relief at the sea)
            score = gameObject.AddComponent<TurtleScore>();
            score.story = turtleStory;
            score.gulls = gulls;
            score.vitality = FindFirstObjectByType<TurtleVitality>();
            score.hearing = FindFirstObjectByType<TurtleHearing>();
            score.giant = FindFirstObjectByType<GiantHuman>();
            if (gulls != null) gulls.score = score;
            turtle.ReachedGoal += () => { if (!_ending) StartCoroutine(Ending()); };
            turtle.Message += m => ShowHint(m, 5f);
            if (turtleStory != null) turtleStory.Message += ShowHint;
            if (gulls != null) gulls.Message += ShowHint;
            objectives.TipRequested += (o, tip) => ShowHint(tip, 8f);
            objectives.Skipped += OnObjectiveSkipped;
            var skipper = gameObject.AddComponent<ObjectiveSkip>();
            skipper.director = this;
            skipper.tracker = objectives;
            if (canToss != null) canToss.CanResolved += (c, scored) =>
                ShowHint(scored ? "<b>Nice shot!</b>" : "<b>Missed!</b>  <size=80%>Never mind, it's just a can.</size>", 2.6f);
            if (phone != null) phone.gameObject.SetActive(false);
            if (photoTurtle != null) photoTurtle.gameObject.SetActive(false);

            fader.SetImmediate(1f);
            if (PendingMode.HasValue)
            {
                var m = PendingMode.Value;
                PendingMode = null;
                StartCoroutine(Begin(m));
            }
            else StartCoroutine(ShowMenu());
        }

        void Update()
        {
            if (_hint != null && _hint.gameObject.activeSelf && Time.unscaledTime > _hintUntil) _hint.Hide();
            PauseInput();
        }

        // ================================================================== menu
        IEnumerator ShowMenu()
        {
            GameManager.Instance.SetState(GameState.Intro);
            UIPanel.SetWorldDepthTest(true);
            human.SetActive(false);
            day.Set(0.15f);
            yield return null;
            human.PlaceAt(humanStart);
            ambient.Apply(Perception.Human, 0.1f);
            _menu.Show();
            _menu.Follow.Snap();
            yield return fader.FadeTo(0f, fadeSeconds * 1.5f);
        }

        void Choose(ExperienceMode mode)
        {
            if (_busy) return;
            StartCoroutine(Begin(mode));
        }

        IEnumerator Begin(ExperienceMode mode)
        {
            _busy = true;
            Mode = mode;
            _menu.Hide();
            if (fader.Alpha < 0.99f) yield return fader.FadeTo(1f, fadeSeconds);
            if (mode == ExperienceMode.TurtleOnly)
            {
                ApplyDefaultBeach();
                day.Set(2f);
                yield return TurtleAct(false);
            }
            else yield return HumanAct();
            _busy = false;
        }

        /// <summary>Turtle-only start: the beach as a typical day would have left it.</summary>
        public void ApplyDefaultBeach()
        {
            if (log != null) log.UsedDefaults = true;
            canToss?.ForceComplete();
            castle?.ForceComplete();
            if (sandwich != null) sandwich.ForceComplete();
            if (bag != null) bag.ForceLanded();
            if (music != null) { music.SetOn(true); music.SetVolumeLevel(2); }
            fireworks?.ForceComplete();
            garland?.ForceComplete();
        }

        // ================================================================== ACT I - the human
        IEnumerator HumanAct()
        {
            GameManager.Instance.SetState(GameState.Human);
            UIPanel.SetWorldDepthTest(true);
            perception.Apply(Perception.Human, true);
            ambient.Apply(Perception.Human, 0.5f);
            day.Set(0f);
            human.PlaceAt(humanStart);
            human.SetActive(true);
            seat.Sit(chairSeat);
            // each activity's objects wake up with its scene (no fireworks in the afternoon)
            Allow(shovel, false); Allow(castle.Pail.Grab, false); Allow(sandwich.GetComponent<VRGrabbable>(), false);
            Allow(garland.Reel, false); Allow(flashlight.GetComponent<VRGrabbable>(), false);
            fireworks.Button.GetComponent<PokeButton>().interactable = false;
            yield return new WaitForSeconds(0.5f);
            AudioOneShot.Play2D(SameShoreAssets.Pick(SameShoreAssets.I.gullCalls), 0.2f);
            StartCoroutine(FadeRoutine(0f, 3f));
            yield return Subtitle("A perfect day at the beach.", 3.2f, false);
            yield return Subtitle("Relax and enjoy your afternoon.", 2.8f, false);
            ShowHint(DesktopTestingMode.Active
                ? "<b>Look</b> mouse  ·  <b>Grab / throw / press</b> E or left click\n<b>Use</b> what you hold: F or right click  ·  <b>Pause</b> Esc"
                : "<b>Grab</b> grip (also aim at far objects)  ·  <b>Use / press</b> trigger or touch\n<b>Objectives</b> click a stick  ·  <b>Pause</b> menu button or hold B / Y", 10f);

            // ---- scenes 1-2: drink, music, can toss (seated)
            Scene = "afternoon";
            canToss.Active = true;
            objectives.Begin("TODAY'S PLANS", new List<Objective>
            {
                new Objective { Id = "drink", Title = "Pick up your drink", Sticky = true, Check = () => drink.PickedUp,
                                Target = () => drink.transform.position, Tip = "Reach for the bottle and squeeze the grip button.\nBring it to your mouth for a sip." },
                new Objective { Id = "music", Title = "Turn on the music", Check = () => music.IsOn,
                                Target = () => music.transform.position, Tip = "Touch the play button on the speaker (or point and pull the trigger)." },
                new Objective { Id = "cans", Title = "Try the can toss challenge", Sticky = true, Check = () => canToss.Done,
                                Progress = () => $"{canToss.Thrown}/{canToss.Total} thrown", Target = () => NextCan(),
                                Tip = "Three empty cans, one bin.\nGrab a can and throw it - let go of the grip mid-swing." },
            });
            yield return Step(() => objectives.IsDone("drink") && objectives.IsDone("music") && canToss.Done,
                              () => { drink.ForceComplete(); if (!music.IsOn) music.SetOn(true); canToss.ForceComplete(); });
            yield return new WaitForSeconds(1.6f);
            // honest summary: a skipped can toss is not reported as played
            if (canToss.Done) ShowHint($"CAN TOSS - {canToss.Scored} of {canToss.Total} in the bin.\nTime to stretch your legs.", 4f);
            else if (canToss.Thrown > 0) ShowHint($"CAN TOSS - {canToss.Scored} of {canToss.Thrown} thrown in the bin.\nTime to stretch your legs.", 4f);
            else ShowHint("Time to stretch your legs.", 3f);
            yield return fader.FadeTo(1f, 0.5f);
            seat.Stand();
            yield return new WaitForSeconds(0.2f);
            yield return fader.FadeTo(0f, 0.6f);

            // ---- scene 3: sandcastle
            Scene = "sandcastle";
            Allow(shovel, true); Allow(castle.Pail.Grab, true);
            yield return Subtitle("Time to build a sandcastle!", 2.6f, false);
            var pail = castle.Pail;
            objectives.Begin("TODAY'S PLANS", new List<Objective>
            {
                new Objective { Id = "shovel", Title = "Pick up the shovel", Sticky = true, Check = () => shovel.WasEverGrabbed,
                                Target = () => shovel.transform.position, Tip = "The shovel and the bucket are waiting by the castle spot." },
                new Objective { Id = "fill", Title = "Dig sand and fill the bucket", Check = () => castle.Finished || pail.Full || pail.Scoops == 0 && castle.Towers > 0 && castle.Towers >= castle.TowersNeeded,
                                Progress = () => castle.Finished ? "" : $"{pail.Scoops}/{pail.ScoopsToFill}",
                                Target = () => shovel.GetComponent<BeachShovel>().Loaded ? pail.transform.position : castle.DigSpot.position,
                                Tip = "Push the shovel into the sand by the castle spot to scoop,\nthen tip it over the bucket. (The trigger also works.)" },
                new Objective { Id = "flip", Title = "Turn it over on the sand and lift it", Check = () => castle.Finished || castle.Towers > 0 && pail.Scoops == 0,
                                Target = () => pail.Grab.IsHeld ? castle.Plot.position : pail.transform.position,
                                Tip = "Hold the full bucket upside down over the marked spot, let it go,\nthen grab it again and lift it. (Or press the trigger while holding it.)" },
                new Objective { Id = "castle", Title = "Finish your castle", Sticky = true, Check = () => castle.Finished,
                                Progress = () => $"{castle.Towers}/{castle.TowersNeeded} towers", Target = () => castle.Plot.position },
            });
            yield return Step(() => castle.Finished, () => castle.ForceComplete(), null);
            if (castle.Finished) ShowHint("What a castle!", 3f);
            yield return new WaitForSeconds(2.5f);
            if (shovel.IsHeld) shovel.Holder.ForceRelease();
            if (pail.Grab.IsHeld) pail.Grab.Holder.ForceRelease();

            // ---- scene 4: snack
            Scene = "snack";
            Allow(sandwich.GetComponent<VRGrabbable>(), true);
            yield return Subtitle("Time for a snack!", 2.4f, false);
            objectives.Begin("TODAY'S PLANS", new List<Objective>
            {
                new Objective { Id = "towel", Title = "Go back to your towel", Sticky = true, Check = () => Near(towel.position, 1.8f), Target = () => towel.position,
                                OnSkip = () => TeleportNear(towel.position) },
                new Objective { Id = "take", Title = "Take the sandwich from your beach bag", Sticky = true, Check = () => sandwich.PickedUp,
                                Target = () => sandwich.transform.position, Tip = "It's in the beach bag next to the towel." },
                new Objective { Id = "eat", Title = "Eat your snack", Sticky = true, Check = () => sandwich.Eaten, Requires = "take",
                                Progress = () => $"{sandwich.Bites}/{sandwich.BitesNeeded} bites", Target = () => sandwich.isActiveAndEnabled ? sandwich.transform.position : (Vector3?)null,
                                Tip = "Bring the sandwich to your mouth to take a bite." },
            });
            yield return Step(() => sandwich.Eaten, () => sandwich.ForceComplete(), null);
            yield return new WaitForSeconds(1.2f);
            yield return bag.BlowAway();
            yield return new WaitForSeconds(0.6f);
            ShowHint("<i>Oh well... it's just a bag.</i>", 4f);
            yield return new WaitForSeconds(3.5f);

            // ---- scene 5: evening entertainment
            Scene = "evening";
            fireworks.Button.GetComponent<PokeButton>().interactable = true;
            day.TransitionTo(1f, 35f);
            yield return Subtitle("Let's enjoy the evening!", 2.6f, false);
            objectives.Begin("TODAY'S PLANS", new List<Objective>
            {
                new Objective { Id = "louder", Title = "Turn up the music", Sticky = true, Check = () => music.IsOn && music.VolumeLevel >= 1,
                                Target = () => music.transform.position, Tip = "Press the volume button on the speaker." },
                new Objective { Id = "fireworks", Title = "Launch the fireworks", Sticky = true, Check = () => fireworks.Started,
                                Target = () => fireworks.Button.position, Tip = "The fireworks are set up in the roped-off area by the water.\nPress the red button on the launcher." },
                new Objective { Id = "show", Title = "Enjoy the show", Sticky = true, Check = () => fireworks.Finished, HideMarker = true, Requires = "fireworks" },
            });
            yield return Step(() => fireworks.Finished, () => { if (!music.IsOn) music.SetOn(true); music.SetVolumeLevel(1); fireworks.ForceComplete(); }, null);

            // ---- scene 6: night, the light string
            Scene = "lights";
            Allow(garland.Reel, true);
            day.TransitionTo(2f, 14f);
            yield return new WaitForSeconds(2f);
            yield return Subtitle("Let's decorate the beach with lights!", 2.8f, false);
            objectives.Begin("TODAY'S PLANS", new List<Objective>
            {
                new Objective { Id = "reel", Title = "Pick up the string of lights", Sticky = true, Check = () => garland.Reel == null || garland.Reel.WasEverGrabbed || garland.Hooked > 0,
                                Target = () => garland.Reel != null ? garland.Reel.transform.position : (Vector3?)null, Tip = "The reel of lights is by the umbrella." },
                new Objective { Id = "umbrella", Title = "Clip it to the umbrella", Sticky = true, Check = () => garland.Hooked >= 1,
                                Target = () => garland.Hooks[0].position, Tip = "Bring the reel to the hook on the umbrella pole." },
                new Objective { Id = "posts", Title = "Clip it to every post", Sticky = true, Check = () => garland.Complete,
                                Progress = () => $"{Mathf.Max(0, garland.Hooked - 1)}/{garland.HooksTotal - 1}",
                                Target = () => garland.NextHook != null ? garland.NextHook.position : (Vector3?)null,
                                Tip = "Walk to the glowing hook on the next post and touch it with the reel." },
                new Objective { Id = "on", Title = "Switch on the lights", Sticky = true, Check = () => garland.LightsOn, HideMarker = true, Requires = "posts" },
            });
            yield return Step(() => garland.LightsOn, () => garland.ForceComplete(), null);
            yield return new WaitForSeconds(1.5f);
            if (garland.LightsOn) ShowHint("Beautiful.", 3f);

            // ---- scene 7: the flashlight and the nest
            Scene = "flashlight";
            Allow(flashlight.GetComponent<VRGrabbable>(), true);
            var lampGrab = flashlight.GetComponent<VRGrabbable>();
            Vector3 nestPos = nest.transform.position;
            Vector3 lastHook = garland.Hooks[garland.Hooks.Length - 1].position;
            objectives.Begin("TONIGHT", new List<Objective>
            {
                new Objective { Id = "lamp", Title = "Take your flashlight", Sticky = true, Check = () => lampGrab.WasEverGrabbed,
                                Target = () => flashlight.transform.position, Tip = "It's dark away from the lights.\nYour flashlight is on the towel." },
                new Objective { Id = "on", Title = "Switch it on", Sticky = true, Check = () => flashlight.IsOn, HideMarker = true, Requires = "lamp",
                                Tip = "Pull the trigger while you hold it." },
                new Objective { Id = "follow", Title = "Follow the lights to the end of the string", Sticky = true,
                                Check = () => Near(lastHook, 2.2f) || Near(nestPos, 2.4f), Target = () => lastHook,
                                OnSkip = () => { _nightWalkBroken = true; TeleportNear(lastHook); } },
            });
            yield return Step(() => objectives.IsDone("lamp"), () =>
            {
                var hand = VRHand.Right != null ? VRHand.Right : VRHand.Left;
                if (hand != null && hand.Held == null) hand.Grab(lampGrab);
                if (!flashlight.IsOn) flashlight.Toggle();
            }, () => objectives.IsResolved("lamp"));
            log.StartNightRecording();
            yield return Step(() => objectives.IsDone("follow"), () => TeleportNear(lastHook), () => objectives.IsResolved("follow"));
            yield return nest.HatchSequence();
            yield return Subtitle("Wow... baby turtles!", 3f, false);
            yield return new WaitForSeconds(1f);
            objectives.Begin("TONIGHT", new List<Objective>
            {
                new Objective { Id = "back", Title = "Return to your towel", Sticky = true, Check = () => Near(towel.position, 3.2f), Target = () => towel.position,
                                OnSkip = () => { _nightWalkBroken = true; TeleportNear(towel.position); } },
            });
            yield return Step(() => objectives.IsDone("back"), () => TeleportNear(towel.position), null);

            // ---- scene 8: the photo
            Scene = "photo";
            photoTurtle.gameObject.SetActive(true);
            photoTurtle.transform.SetPositionAndRotation(photoTurtleStart.position, photoTurtleStart.rotation);
            photoTurtle.StartCrawl(0f);
            ShowHint("Look! A little turtle, heading for the sea.", 5f);
            objectives.Begin("TONIGHT", new List<Objective>
            {
                new Objective { Id = "closer", Title = "Get closer to the little turtle", Sticky = true, Check = () => Near(photoTurtle.transform.position, 1.7f),
                                Target = () => photoTurtle.transform.position,
                                OnSkip = () => { _nightWalkBroken = true; TeleportNear(photoTurtle.transform.position); } },
            });
            yield return Step(() => objectives.IsDone("closer"), () => TeleportNear(photoTurtle.transform.position), null);
            photoTurtle.Freeze(true);
            yield return Subtitle("What a perfect photo!", 2.4f, false);
            phone.gameObject.SetActive(true);
            phone.Subject = photoTurtle.transform;
            phone.Armed = true;
            var pocket = phone.GetComponent<PhonePocket>();
            if (pocket != null) pocket.Activate(); else PlacePhoneInPocket();
            var phoneGrab = phone.GetComponent<VRGrabbable>();
            Action<bool, string> judged = (ok, msg) => ShowHint(msg, ok ? 3f : 5f);
            phone.Judged += judged;
            string side = ControlScheme.OneHand && ControlScheme.MainHand == Hand.Left ? "left" : "right";
            string shutter = DesktopTestingMode.Active ? "F / right click" : "A / X (or the trigger)";
            objectives.Begin("TONIGHT", new List<Objective>
            {
                new Objective { Id = "phone", Title = "Take your phone out of your pocket", Sticky = true, Check = () => phoneGrab.WasEverGrabbed,
                                Target = () => phone.transform.position, Tip = $"It's in your pocket, by your {side} hip.\nReach down and grab it." },
                new Objective { Id = "shoot", Title = "Take the photo", Sticky = true, Check = () => phone.PhotoTaken, HideMarker = true, Requires = "phone",
                                Focus = () => photoTurtle.gameObject,
                                Tip = $"Point the phone at the little turtle so she is on the screen,\nthen press {shutter} to take the photo." },
            });
            yield return Step(() => phone.PhotoTaken, () => phone.Shoot(), null);
            if (!phone.PhotoTaken) phone.Armed = false;   // skipped: no photo now, and none by accident in the fade
            phone.Judged -= judged;
            if (pocket != null) pocket.Deactivate();
            yield return new WaitForSeconds(1.8f);
            log.StopNightRecording();
            objectives.Stop();
            human.SetActive(false);
            yield return fader.FadeTo(1f, 2.5f);
            photoTurtle.gameObject.SetActive(false);
            yield return Subtitle("For you, it was just another perfect day.", 6.5f, true);
            yield return new WaitForSeconds(1.8f);
            yield return Subtitle("But what was it like for her?", 6f, true);

            if (Mode == ExperienceMode.HumanOnly)
            {
                ShowEnd("A perfect day", log.Summary(),
                        ("Continue as the hatchling", () => StartCoroutine(ContinueAsTurtle())),
                        ("Play the day again", () => Reload(ExperienceMode.HumanOnly)),
                        ("Main menu", () => Reload(null)));
                yield break;
            }
            yield return TurtleAct(true);
        }

        IEnumerator ContinueAsTurtle()
        {
            _end.Hide();
            Mode = ExperienceMode.Full;
            yield return TurtleAct(true);
        }

        /// <summary>
        /// Waits for an activity to be completed. Never stuck: the current objective's tip comes back after a
        /// while without progress, the pause menu offers "Skip this activity" (skip action: completes it), and the
        /// "Skip Objective" hold skips objectives one by one. The step also ends once every objective it waits for is
        /// done or skipped (<paramref name="resolved"/>; default: the whole current list).
        /// </summary>
        IEnumerator Step(Func<bool> done, Action skip, Func<bool> resolved = null)
        {
            _skipAction = skip;
            Objective last = null;
            float since = Time.time;
            while (!done() && !(resolved != null ? resolved() : objectives.AllResolved))
            {
                if (_skip)
                {
                    _skip = false;
                    skip?.Invoke();
                    yield return null;
                    continue;
                }
                if (objectives.Current != last) { last = objectives.Current; since = Time.time; }
                else if (last != null && !string.IsNullOrEmpty(last.Tip) && Time.time - since > idleTipSeconds)
                {
                    since = Time.time;
                    ShowHint(last.Tip + (DesktopTestingMode.Active
                        ? "\n<size=75%>(Stuck? Hold K for 4 s to skip this objective.)</size>"
                        : "\n<size=75%>(Stuck? Hold a stick click for 4 s to skip this objective.)</size>"), 8f);
                }
                yield return null;
            }
            _skipAction = null;
        }

        static void Allow(VRGrabbable g, bool on)
        {
            if (g != null) g.grabbingEnabled = on;
        }

        Vector3? NextCan()
        {
            foreach (var c in canToss.Cans)
                if (!c.Thrown) return c.transform.position;
            return null;
        }

        static bool Near(Vector3 p, float r)
        {
            if (PlayerRig.Head == null) return false;
            Vector3 d = PlayerRig.Head.position - p;
            d.y = 0;
            return d.magnitude < r;
        }

        void TeleportNear(Vector3 p)
        {
            StartCoroutine(TeleportRoutine(p));
        }

        IEnumerator TeleportRoutine(Vector3 p)
        {
            yield return fader.FadeTo(1f, 0.4f);
            Vector3 from = PlayerRig.Head.position;
            Vector3 dir = Vector3.ProjectOnPlane(p - from, Vector3.up).normalized;
            var loco = FindFirstObjectByType<SmoothLocomotion>();
            Vector3 spot = MeshKit.OnGround(p - dir * 1.2f);
            loco.PlaceAt(spot, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            yield return fader.FadeTo(0f, 0.5f);
        }

        void PlacePhoneInPocket()
        {
            Transform h = PlayerRig.Head;
            Vector3 p = h.position + PlayerRig.FlatForward * 0.35f + Vector3.Cross(Vector3.up, PlayerRig.FlatForward) * 0.12f - Vector3.up * 0.55f;
            var rb = phone.GetComponent<Rigidbody>();
            rb.isKinematic = true;   // floats at hand height until grabbed (taken out of the pocket)
            phone.transform.SetPositionAndRotation(p, Quaternion.LookRotation(PlayerRig.FlatForward, Vector3.up));
            rb.position = p;
        }

        // ================================================================== ACT II - the hatchling
        IEnumerator TurtleAct(bool fromHuman)
        {
            GameManager.Instance.SetState(GameState.Transition);
            human.SetActive(false);
            if (fromHuman) StageSkippedConsequences();
            if (flashlight != null) flashlight.gameObject.SetActive(false);   // it is in the giant's hand
            if (phone != null) phone.gameObject.SetActive(false);
            if (photoTurtle != null) photoTurtle.gameObject.SetActive(false);
            day.Set(2f);
            ambient.Apply(Perception.Hatchling, 2.5f);
            if (fader.Alpha < 0.99f) yield return fader.FadeTo(1f, fadeSeconds);
            // beneath the sand: the fireworks were felt more than heard
            if (log.FireworksLaunched > 0) StartCoroutine(UndergroundRumbles());
            AudioOneShot.Play2D(SameShoreAssets.I.nestScratching, 0.7f);
            yield return Subtitle("Earlier that evening, beneath the sand...", 4.2f, true);
            AudioOneShot.Play2D(SameShoreAssets.I.turtleBreath, 0.8f);
            yield return Subtitle("The same night.\nA few minutes before the photo.", 4.2f, true);
            yield return EnterTurtle(true);
        }

        IEnumerator UndergroundRumbles()
        {
            for (int i = 0; i < 3; i++)
            {
                AudioOneShot.Play2D(SameShoreAssets.I.Clip("firework_rumble"), 0.55f);
                XRInput.HapticBoth(0.35f, 0.4f, 0.15f);
                yield return new WaitForSeconds(UnityEngine.Random.Range(1.4f, 2.2f));
            }
        }

        IEnumerator EnterTurtle(bool emerge)
        {
            GameManager.Instance.SetState(GameState.Hatchling);   // PlayerPhaseSwitcher shrinks the rig into the nest
            UIPanel.SetWorldDepthTest(false);   // no hands, the sand is centimetres from the eyes: panels drawn on top
            turtle.enabled = false;
            turtleFX.ClearTracks();
            perception.Body = turtle.transform;
            perception.Apply(Perception.Hatchling, false);
            ambient.Apply(Perception.Hatchling, 2f);
            Vector3 spawn = phaseSwitcher.TurtleSpawn.position;
            float yaw = phaseSwitcher.TurtleSpawn.eulerAngles.y;
            const float buried = 0.03f;
            if (emerge)
            {
                perception.CloseEyes();
                turtle.TeleportTo(spawn - Vector3.up * buried, yaw);
            }
            turtleStory.Begin();
            score.Begin();
            HurtFeedback.Clear();
            yield return new WaitForSeconds(0.4f);
            StartCoroutine(FadeRoutine(0f, 3f));
            if (emerge)
            {
                perception.OpenEyes(3.5f);
                AudioOneShot.Play2D(SameShoreAssets.I.nestScratching, 0.9f);
                var cc = turtle.GetComponent<CharacterController>();
                cc.enabled = false;
                Vector3 from = turtle.transform.position, to = spawn;
                for (float t = 0; t < 3f; t += Time.deltaTime)
                {
                    turtle.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, t / 3f));
                    yield return null;
                }
                turtle.transform.position = to;
                cc.enabled = true;
            }
            else yield return new WaitForSeconds(2.5f);
            turtle.Begin();
            var journey = turtleStory.BuildObjectives();
            foreach (var o in journey)
            {
                if (o.Id == "nest") o.OnSkip = () => StartCoroutine(SkipOutOfNest());
                else if (o.Id == "ocean") o.OnSkip = () => StartCoroutine(SkipToShore());
            }
            objectives.Begin("REACH THE SHORE", journey);
            ShowHint(DesktopTestingMode.Active
                ? "<b>W</b> crawl  ·  <b>S</b> back  ·  <b>A / D</b> turn your body slowly\n<b>Space</b> sudden burst  ·  mouse: look around"
                : "<b>Stick forward</b>: crawl  ·  <b>back</b>: reverse  ·  <b>left / right</b>: turn slowly\n<b>A / X</b>: sudden burst  ·  look around freely", 10f);
        }

        IEnumerator RespawnAtCheckpoint(string message)
        {
            if (_busy || _ending || _skipping) yield break;
            _busy = true;
            turtle.enabled = false;
            fader.SetColor(Color.black);
            ShowHint(message, 4f);
            yield return fader.FadeTo(1f, fadeSeconds);
            Vector3 cp = turtleStory.CheckpointPosition();
            float yaw = sea != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(sea.position - cp, Vector3.up)).eulerAngles.y : 0f;
            turtle.TeleportTo(cp, yaw);
            turtleFX.ClearTracks();
            yield return new WaitForSeconds(0.3f);
            yield return fader.FadeTo(0f, fadeSeconds);
            turtle.Resume();
            _busy = false;
        }

        // ================================================================== "Skip Objective"
        [Header("Skip Objective")]
        [Tooltip("When the human skipped an objective, the hatchling still meets its consequence (the cans, the hole, the " +
                 "music, the fireworks, the light string), staged as on the default beach of the Turtle Experience. " +
                 "Off: the hatchling's beach keeps exactly what the human really did.")]
        [SerializeField] private bool stageSkippedConsequences = true;

        readonly HashSet<string> _skippedKeys = new HashSet<string>();
        bool _nightWalkBroken, _skipping;

        /// <summary>Objectives skipped in this run, as "scene/id" (tests, staging).</summary>
        public IReadOnlyCollection<string> SkippedObjectives => _skippedKeys;
        /// <summary>What was staged for the hatchling because the human skipped it (tests, report).</summary>
        public readonly List<string> Staged = new List<string>();

        /// <summary>The "Skip Objective" hold may run now: an objective is current and no menu, cinematic or fade is on.</summary>
        public bool SkipObjectiveAvailable
        {
            get
            {
                if (objectives == null || !objectives.CanSkipCurrent || Paused || _ending || _skipping) return false;
                if (objectives.HUD == null || objectives.HUD.Suppressed || fader == null || fader.Alpha > 0.5f) return false;
                var gm = GameManager.Instance;
                if (gm == null) return false;
                if (gm.Current == GameState.Human) return Scene != "";
                if (gm.Current == GameState.Hatchling) return !_busy && turtle != null && turtle.enabled;
                return false;
            }
        }

        /// <summary>Skips the current objective (hold of 4 s, see ObjectiveSkip). Never performs the skipped action.</summary>
        public bool SkipCurrentObjective()
        {
            if (!SkipObjectiveAvailable) return false;
            return objectives.SkipCurrent() != null;
        }

        void OnObjectiveSkipped(Objective o, List<Objective> all)
        {
            bool turtlePhase = GameManager.Instance != null && GameManager.Instance.Current == GameState.Hatchling;
            string scene = turtlePhase ? "hatchling" : Scene;
            foreach (var x in all)
            {
                _skippedKeys.Add(scene + "/" + x.Id);
                if (log != null)
                {
                    log.SkippedObjectives.Add(x.Title);
                    log.Record($"objective skipped by the player: {x.Title}", PlayerRig.Head != null ? PlayerRig.Head.position : Vector3.zero);
                }
            }
            string more = all.Count > 1 ? $"\n<size=80%>Also skipped: {string.Join(", ", all.GetRange(1, all.Count - 1).ConvertAll(x => x.Title))}</size>" : "";
            ShowHint($"<b>Objective skipped</b>  <size=85%>{o.Title}</size>{more}", 2.5f);
        }

        bool WasSkipped(string scene, params string[] ids)
        {
            foreach (var id in ids) if (_skippedKeys.Contains(scene + "/" + id)) return true;
            return false;
        }

        /// <summary>
        /// Under the black transition into the hatchling's night ("a few minutes earlier"): the human's skipped
        /// activities still leave their consequence on her beach, as on the Turtle Experience's default beach. Only for
        /// activities the player SKIPPED and left unfinished; what they really did (or chose not to do) is kept as is.
        /// The human phase itself never showed the skipped action happening.
        /// </summary>
        void StageSkippedConsequences()
        {
            // the replayed night walk: a skipped walk (relocation) would make the giant jump, so the usual route is used
            if (_nightWalkBroken || WasSkipped("flashlight", "lamp", "on"))
            {
                if (log != null) log.NightPath.Clear();
                Staged.Add("night walk: default route with the flashlight");
            }
            if (stageSkippedConsequences && _skippedKeys.Count > 0)
            {
                if (WasSkipped("afternoon", "cans") && !canToss.Done) { canToss.ForceComplete(); Staged.Add("cans left on the sand"); }
                if ((WasSkipped("afternoon", "music") || WasSkipped("evening", "louder")) && music != null && (!music.IsOn || music.VolumeLevel < 1))
                {
                    music.SetOn(true);
                    music.SetVolumeLevel(Mathf.Max(1, music.VolumeLevel));
                    Staged.Add("music playing at the camp");
                }
                if (WasSkipped("sandcastle", "shovel", "fill", "flip", "castle") && !castle.Finished) { castle.ForceComplete(); Staged.Add("the castle and its hole"); }
                if (WasSkipped("evening", "fireworks", "show") && !fireworks.Started) { fireworks.ForceComplete(); Staged.Add("the fireworks (felt underground)"); }
                if (WasSkipped("lights", "reel", "umbrella", "posts", "on") && !garland.LightsOn) { garland.ForceComplete(); Staged.Add("the light string, lit"); }
            }
            if (log != null)
                foreach (var s in Staged) log.Record("staged for the hatchling (skipped by the human): " + s, Vector3.zero);
        }

        /// <summary>Skipped "Crawl out of the nest": under a short fade she is placed just outside it, facing the sea.</summary>
        IEnumerator SkipOutOfNest()
        {
            _skipping = true;
            yield return fader.FadeTo(1f, 0.4f);
            Vector3 n = nest != null ? nest.transform.position : turtle.transform.position;
            Vector3 dir = sea != null ? Vector3.ProjectOnPlane(sea.position - n, Vector3.up).normalized : Vector3.forward;
            Vector3 p = MeshKit.OnGround(n + dir * 1.2f, 0.02f);
            turtle.TeleportTo(p, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            turtleFX.ClearTracks();
            yield return new WaitForSeconds(0.2f);
            yield return fader.FadeTo(0f, 0.5f);
            _skipping = false;
        }

        /// <summary>
        /// Skipped "Reach the Shore": the next step is the ending. Under a fade she is placed on the wet sand at the
        /// shoreline and the ending plays exactly as when she gets there (the wave, the relief, the gull). Nothing she
        /// went through is undone (strength, the swallowed plastic, the dazzle stay as they were).
        /// </summary>
        IEnumerator SkipToShore()
        {
            _skipping = true;
            fader.SetColor(Color.black);
            yield return fader.FadeTo(1f, 0.6f);
            turtle.enabled = false;
            Vector3 shore = sea != null ? sea.position : turtle.transform.position;
            Vector3 p = MeshKit.OnGround(new Vector3(shore.x, 0f, shore.z - 0.3f), 0.02f);
            turtle.TeleportTo(p, 0f);
            turtleFX.ClearTracks();
            if (log != null) log.Record("the hatchling's crawl to the sea was skipped", p);
            yield return new WaitForSeconds(0.25f);
            StartCoroutine(FadeRoutine(0f, 0.8f));
            if (GameManager.Instance != null) GameManager.Instance.SetState(GameState.End);
            _skipping = false;
            if (!_ending) StartCoroutine(Ending());
        }

        // ================================================================== ending
        /// <summary>True when the last ending played the gull carrying her away (tests).</summary>
        public bool EndingCarried { get; private set; }
        /// <summary>Highest the hatchling was lifted during the ending (tests).</summary>
        public float EndingLift { get; private set; }
        /// <summary>The relief beat at the water was played (tests).</summary>
        public bool ReliefPlayed { get; private set; }
        /// <summary>Highest screen veil and whether it was ever not black during the capture (tests: the white screen).</summary>
        public float CaptureVeilPeak { get; private set; }
        public bool CaptureVeilWasBlack { get; private set; } = true;

        [Header("Ending")]
        [Tooltip("The team's ending: after the relief of reaching the water, a gull takes her (one in a thousand survives). Off = she swims away.")]
        [SerializeField] private bool gullTakesHerAtEnd = true;
        [SerializeField] private float reliefSeconds = 4.2f;

        /// <summary>
        /// QA: reaching the water must feel like relief and achievement. The wave washes over her, the tension in the
        /// score resolves into a warm swell, the danger and pain tints clear, a soft swell in the hands, and a short line.
        /// </summary>
        IEnumerator ReliefBeat(Coroutine wave)
        {
            ReliefPlayed = true;
            if (score != null) score.Relief();
            HurtFeedback.Clear();
            XRInput.HapticBoth(0.12f, 0.6f, 0.2f);
            ambient.Duck(0.25f, 1.5f);
            yield return Subtitle("The sea.\nYou made it.", reliefSeconds - 1.6f, false);
        }

        /// <summary>
        /// After the relief, the gull: it swoops in from the sea (in front of her, visible), passes over her eyes and
        /// takes her from above and behind, then climbs away over the water. QA fixes: the bird never passes through
        /// the camera (its body sits ~30 cm above and behind the eyes, and Seagull hides it if it ever gets within
        /// 20 cm), so the view can never fill with white feathers; the veil is explicitly black. Comfort: no rotation
        /// of the view, one smooth eased climb, wing beats felt in the hands, wind rising, darkening to black.
        /// </summary>
        IEnumerator GullTakesHer(Seagull gull)
        {
            Transform body = turtle.transform;
            Vector3 p = body.position;
            Vector3 seaDir = sea != null ? Vector3.ProjectOnPlane(sea.position - p, Vector3.up) : Vector3.forward;
            if (seaDir.sqrMagnitude < 0.01f) seaDir = Vector3.forward;
            seaDir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, seaDir);
            Vector3 grip = Vector3.up * 0.3f - seaDir * 0.1f;   // where the bird holds her: above and behind the eyes
            fader.SetColor(Color.black);

            // 1) out of the night sky over the waves, straight at her: heard, then seen, its shadow racing in
            gull.TeleportTo(p + seaDir * 9f + side * 1.5f + Vector3.up * 4.5f);
            gull.Screech();
            if (score != null) score.Hit(0.8f);
            yield return new WaitForSeconds(0.6f);
            bool arrived = false;
            gull.Dive(p + grip, () => arrived = true);
            AudioOneShot.PlayAt(SameShoreAssets.I.Clip("wings_fast"), gull.transform.position, 0.9f, 0.6f, 30f);
            for (float t = 0; t < 4f && !arrived; t += Time.deltaTime)
            {
                float d = (gull.transform.position - p).magnitude;
                if (Mathf.Repeat(t, Mathf.Lerp(0.12f, 0.4f, d / 8f)) < Time.deltaTime) XRInput.HapticBoth(Mathf.Lerp(0.3f, 0.05f, d / 8f), 0.04f, 0.3f);
                yield return null;
            }

            // 2) the grab: talons on the shell, the sand drops away
            AudioOneShot.Play2D(SameShoreAssets.I.Clip("gull_strike"), 0.85f);
            HurtFeedback.Pulse(0.55f, 2.5f, false);
            XRInput.HapticBoth(0.7f, 0.25f);
            var cc = body.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            gull.Carry(body, grip);
            ambient.Duck(0.5f, 2.5f);
            var wind = gameObject.AddComponent<AudioSource>();
            wind.clip = SameShoreAssets.I.Clip("wind_loop");
            wind.loop = true;
            wind.spatialBlend = 0f;
            wind.volume = 0f;
            wind.ignoreListenerVolume = true;
            if (wind.clip != null) wind.Play();

            // 3) carried off over the water: one smooth climb (eased), the view darkens progressively
            Vector3 from = body.position;
            Vector3 to = from + seaDir * 4f + side * 0.8f + Vector3.up * 3f;
            const float seconds = 3.8f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                float e = k * k * (3f - 2f * k);
                body.position = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(t * 9f) * 0.01f * k;   // wing beats
                EndingLift = Mathf.Max(EndingLift, body.position.y - from.y);
                fader.SetAlphaDirect(Mathf.SmoothStep(0f, 0.75f, k));
                wind.volume = Mathf.Lerp(0f, 0.6f, e);
                // each downstroke felt in both hands (synchronised with the 'wing beats' of the climb)
                if (Mathf.Repeat(t, 0.7f) < Time.deltaTime) XRInput.HapticBoth(0.22f, 0.07f, 0.4f);
                TrackVeil();
                yield return null;
            }
            finalWave.Clear();
            yield return fader.FadeTo(1f, 0.8f);
            TrackVeil();
            for (float t = 0; t < 1f; t += Time.deltaTime) { wind.volume = Mathf.Lerp(0.6f, 0f, t); yield return null; }
            Destroy(wind);
            ambient.Duck(0f, 1.2f);
            PlayInDark(SameShoreAssets.Pick(SameShoreAssets.I.gullCalls), 0.4f, 0.9f);
            yield return new WaitForSeconds(1.5f);
        }

        void TrackVeil()
        {
            if (fader == null) return;
            CaptureVeilPeak = Mathf.Max(CaptureVeilPeak, fader.Alpha);
            Color c = fader.FadeColor;
            if (fader.Alpha > 0.2f && (c.r > 0.2f || c.g > 0.2f || c.b > 0.2f)) CaptureVeilWasBlack = false;
        }

        IEnumerator Ending()
        {
            _ending = true;
            _busy = true;
            turtleStory.Stop();
            if (gulls != null) gulls.Stop();
            objectives.HUD.Suppressed = true;
            ShowHint("", 0.01f);
            objectives.Stop();
            var gull = gullTakesHerAtEnd && gulls != null ? gulls.Gull : null;
            // the wave reaches her: relief first
            Coroutine wave = StartCoroutine(finalWave.Play(turtle.transform, sea, ambient, gull == null));
            yield return ReliefBeat(wave);
            if (gull != null) yield return GullTakesHer(gull);
            else
            {
                yield return wave;
                yield return new WaitForSeconds(1.6f);
                finalWave.StopUnderwater();
                ambient.Duck(0f, 1.2f);
                yield return new WaitForSeconds(1.3f);
            }
            EndingCarried = gull != null;
            yield return new WaitForSeconds(3.2f);
            PlayInDark(SameShoreAssets.I.endingPad, 0.45f, 1f);
            ShowEnd("SAME SHORE",
                    "<size=120%>One beach. Two bodies. Two very different worlds.</size>\n\n" +
                    "<color=#c9d6e2>What seemed harmless to one became a struggle for the other.</color>",
                    ("Experience it again", () => Reload(ExperienceMode.Full)),
                    ("Main menu", () => Reload(null)));
            _busy = false;
        }

        static void PlayInDark(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            var go = new GameObject("~sfxDark");
            var a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.volume = volume;
            a.pitch = pitch;
            a.spatialBlend = 0;
            a.ignoreListenerVolume = true;   // the world is silent, only this is heard
            a.Play();
            Destroy(go, clip.length / pitch + 0.2f);
        }

        void Reload(ExperienceMode? mode) => StartCoroutine(ReloadRoutine(mode));

        IEnumerator ReloadRoutine(ExperienceMode? mode)
        {
            ClosePause();
            if (_end != null) _end.Hide();
            Time.timeScale = 1f;
            fader.SetColor(Color.black);
            yield return fader.FadeTo(1f, fadeSeconds);
            PendingMode = mode;
            AudioListener.volume = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().buildIndex : 0);
        }

        IEnumerator FadeRoutine(float to, float seconds)
        {
            yield return fader.FadeTo(to, seconds);
        }

        // ================================================================== pause menu
        void PauseInput()
        {
            bool pressed = XRInput.PauseDown || XRInput.KeyDown(XRInput.KeyId.P) ||
                           (DesktopTestingMode.Active && XRInput.KeyDown(XRInput.KeyId.Escape));
            if (!pressed) return;
            var s = GameManager.Instance.Current;
            if (Paused) ClosePause();
            else if ((s == GameState.Human || s == GameState.Hatchling) && !_ending) OpenPause();
        }

        void OpenPause()
        {
            Paused = true;
            Time.timeScale = 0f;
            _pause.ClearButtons();
            bool turtlePhase = GameManager.Instance.Current == GameState.Hatchling;
            var items = new List<(string label, string sub, Action a, XRInput.KeyId key)>
            {
                ("Resume", null, ClosePause, XRInput.KeyId.Digit1),
                (objectives.HUD.Visible ? "Hide objectives" : "Show objectives", null, () => { objectives.HUD.Visible = !objectives.HUD.Visible; ClosePause(); }, XRInput.KeyId.Digit2),
            };
            if (turtlePhase)
            {
                items.Add(("Back to the last checkpoint", "If you are lost or stuck", () => { ClosePause(); StartCoroutine(RespawnAtCheckpoint("Back on the path.")); }, XRInput.KeyId.Digit3));
                items.Add(("Restart the hatchling's journey", "From the nest, same beach", () => Reload(ExperienceMode.TurtleOnly), XRInput.KeyId.R));
            }
            else
            {
                if (_skipAction != null) items.Add(("Skip this activity", "Complete it automatically", () => { _skip = true; ClosePause(); }, XRInput.KeyId.Digit3));
                items.Add(("Restart the day", "The beach is reset", () => Reload(Mode == ExperienceMode.HumanOnly ? ExperienceMode.HumanOnly : ExperienceMode.Full), XRInput.KeyId.R));
            }
            items.Add(("Main menu", null, () => Reload(null), XRInput.KeyId.M));
            const float bh = 0.105f, gap = 0.022f;
            float h = 0.2f + items.Count * (bh + gap) + 0.11f;
            _pause.SetSize(new Vector2(0.86f, h));
            _pauseTitle.transform.localPosition = new Vector3(0, h * 0.5f - 0.09f, -0.001f);
            _pauseRule.transform.localPosition = new Vector3(0, h * 0.5f - 0.155f, -0.0005f);
            float y = h * 0.5f - 0.2f - bh * 0.5f;
            foreach (var it in items)
            {
                _pause.AddButton(it.label, it.sub, new Vector2(0, y), new Vector2(0.72f, bh), it.a, it.key);
                y -= bh + gap;
            }
            UIButton ctl = null;
            ctl = _pause.AddButton(ControlsLabel(), null, new Vector2(0, y - 0.005f), new Vector2(0.72f, 0.075f), () => { CycleControls(); ctl.SetLabel(ControlsLabel()); });
            _pause.Show();
            _pause.Follow.Snap();
            var card = FindFirstObjectByType<ControlsHint>();
            if (card != null) card.Dismiss();
        }

        void ClosePause()
        {
            if (!Paused) return;
            Paused = false;
            Time.timeScale = 1f;
            _pause.Hide();
        }

        static string ControlsLabel() => "Controls:  " + ControlScheme.Label(ControlScheme.Mode);
        static void CycleControls() => ControlScheme.Mode = ControlScheme.Next(ControlScheme.Mode);

        /// <summary>Tests / tools: request the skip of the current activity.</summary>
        public void RequestSkip() => _skip = true;

        // ================================================================== UI
        // Every panel is world-locked (lazy yaw follow at most), upright, at 1.6-2.1 m, sized from the angle its text
        // subtends (UITheme.FontFor). Durations never go under a comfortable reading time.
        const float MenuDist = 2.0f, SubDist = 1.8f, StoryDist = 2.0f, HintDist = 1.7f, EndDist = 2.1f, PauseDist = 1.6f;

        TextMeshPro _pauseTitle;
        GameObject _pauseRule, _hintAccent;
        GameObject[] _endButtons = new GameObject[0];

        /// <summary>Comfortable reading time for a line of text (s): ~3.3 words per second plus a settle time.</summary>
        public static float ReadingTime(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            string plain = System.Text.RegularExpressions.Regex.Replace(text, "<.*?>", "");
            int words = plain.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
            return 1.4f + words * 0.3f;
        }

        IEnumerator Subtitle(string text, float seconds, bool centered)
        {
            seconds = Mathf.Max(seconds, ReadingTime(text));
            _subText.text = text;
            _subText.fontSize = centered ? UITheme.FontFor(2.5f, StoryDist) : UITheme.FontFor(2.0f, SubDist);
            _subText.fontStyle = centered ? FontStyles.Italic : FontStyles.Normal;
            _subText.ForceMeshUpdate();
            float h = Mathf.Max(0.2f, _subText.preferredHeight + 0.09f);
            _subtitle.SetSize(new Vector2(1.6f, h));
            _subtitle.SetBackground(centered ? new Color(0, 0, 0, 0f) : new Color(0.02f, 0.03f, 0.05f, 0.55f));
            _subtitle.Follow.heightOffset = centered ? 0f : -0.14f;
            _subtitle.Follow.distance = centered ? StoryDist : SubDist;
            _subText.alpha = 0;
            _subtitle.Show();
            _subtitle.Follow.Snap();
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { _subText.alpha = t / 0.8f; yield return null; }
            _subText.alpha = 1;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (XRInput.KeyDown(XRInput.KeyId.Space) || (centered && t > 1.5f && XRInput.AnyTriggerDown)) break;
                yield return null;
            }
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { _subText.alpha = 1 - t / 0.8f; yield return null; }
            _subtitle.Hide();
        }

        void ShowEnd(string title, string body, params (string label, Action action)[] buttons)
        {
            StartCoroutine(ShowEndRoutine(title, body, buttons));
        }

        /// <summary>The end screen fades in line by line; the buttons only appear once it has had time to be read.</summary>
        IEnumerator ShowEndRoutine(string title, string body, (string label, Action action)[] buttons)
        {
            var st = GameManager.Instance.Current;
            UIPanel.SetWorldDepthTest(st != GameState.Hatchling && st != GameState.End);
            _endTitle.text = title;
            _endBody.text = body;
            _end.ClearButtons();
            float w = 0.5f, gap = 0.05f;
            float x0 = -(buttons.Length - 1) * (w + gap) * 0.5f;
            XRInput.KeyId[] keys = { XRInput.KeyId.Digit1, XRInput.KeyId.Digit2, XRInput.KeyId.Digit3 };
            var made = new List<GameObject>();
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                made.Add(_end.AddButton(b.label, null, new Vector2(x0 + i * (w + gap), -0.4f), new Vector2(w, 0.13f), () => b.action(), keys[i]).gameObject);
            }
            _endButtons = made.ToArray();
            foreach (var g in _endButtons) g.SetActive(false);
            _endTitle.alpha = 0f;
            _endBody.alpha = 0f;
            _end.Show();
            _end.Follow.Snap();
            if (_hint != null) _hint.Hide();
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { _endTitle.alpha = t / 1.6f; yield return null; }
            _endTitle.alpha = 1f;
            for (float t = 0; t < 2.2f; t += Time.deltaTime) { _endBody.alpha = t / 2.2f; yield return null; }
            _endBody.alpha = 1f;
            // time to read it calmly before anything asks for a choice
            yield return new WaitForSeconds(Mathf.Clamp(ReadingTime(body) * 0.6f, 3f, 7f));
            foreach (var g in _endButtons) if (g != null) g.SetActive(true);
        }

        /// <summary>True once the end screen's buttons are available (tests).</summary>
        public bool EndButtonsShown => _end != null && _end.gameObject.activeSelf && _endButtons.Length > 0 && _endButtons[0] != null && _endButtons[0].activeSelf;

        public void ShowHint(string text) => ShowHint(text, 6f);

        public void ShowHint(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) { _hint.Hide(); return; }
            seconds = Mathf.Max(seconds, ReadingTime(text));
            _hintText.text = text;
            _hintText.ForceMeshUpdate();
            float h = Mathf.Max(0.14f, _hintText.preferredHeight + 0.08f);
            _hint.SetSize(new Vector2(1.2f, h));
            bool turtle = GameManager.Instance != null && GameManager.Instance.Current == GameState.Hatchling;
            _hintAccent.GetComponent<MeshRenderer>().sharedMaterial.color = UITheme.AccentFor(turtle);
            _hintAccent.transform.localPosition = new Vector3(-0.6f + 0.022f, 0, -0.0006f);
            _hintAccent.transform.localScale = new Vector3(1f, h - 0.05f, 1f);
            bool wasOn = _hint.gameObject.activeSelf;
            _hint.Show();
            if (!wasOn) _hint.Follow.Snap();
            _hintUntil = Time.unscaledTime + seconds;
        }

        void BuildUI()
        {
            Color title = UITheme.Title;
            Color accent = UITheme.Accent;

            // ---- start menu (2 m, ~42 x 31 deg)
            _menu = UIPanel.Create("StartMenu", new Vector2(1.5f, 1.12f), MenuDist);
            _menu.Follow.follow = false;
            var kicker = _menu.AddText("ONE BEACH,  TWO BODIES", UITheme.FontFor(1.3f, MenuDist), new Vector2(0, 0.45f), new Vector2(1.4f, 0.07f), accent, FontStyles.Bold);
            kicker.characterSpacing = 18f;
            _menu.AddText("SAME SHORE", UITheme.FontFor(5.2f, MenuDist), new Vector2(0, 0.325f), new Vector2(1.4f, 0.2f), title, FontStyles.Bold).characterSpacing = 6f;
            _menu.AddRule(new Vector2(0, 0.225f), 0.24f, accent, 0.005f);
            _menu.AddText("Spend a perfect day at the beach. Then live the same night as a newborn sea turtle.",
                          UITheme.FontFor(1.6f, MenuDist), new Vector2(0, 0.14f), new Vector2(1.25f, 0.13f), UITheme.Body);
            _menu.AddButton("Full Experience", "The human's day, then the hatchling's night", new Vector2(0, -0.045f), new Vector2(0.92f, 0.17f),
                            () => Choose(ExperienceMode.Full), XRInput.KeyId.Digit1);
            _menu.AddButton("Human Experience", "A day at the beach", new Vector2(-0.235f, -0.235f), new Vector2(0.45f, 0.15f),
                            () => Choose(ExperienceMode.HumanOnly), XRInput.KeyId.Digit2);
            _menu.AddButton("Turtle Experience", "Start in the nest", new Vector2(0.235f, -0.235f), new Vector2(0.45f, 0.15f),
                            () => Choose(ExperienceMode.TurtleOnly), XRInput.KeyId.Digit3);
            UIButton ctl = null;
            ctl = _menu.AddButton(ControlsLabel(), null, new Vector2(0, -0.39f), new Vector2(0.92f, 0.095f), () => { CycleControls(); ctl.SetLabel(ControlsLabel()); });
            _menu.AddText(DesktopTestingMode.Active ? "Desktop testing: click a button with the mouse (or press 1 / 2 / 3)"
                                                    : "Point with a controller and pull the trigger (or press A / X)", UITheme.FontFor(1.15f, MenuDist),
                          new Vector2(0, -0.495f), new Vector2(1.3f, 0.05f), UITheme.Muted);

            // ---- subtitles and story cards
            _subtitle = UIPanel.Create("Subtitle", new Vector2(1.6f, 0.24f), SubDist, new Color(0.02f, 0.03f, 0.05f, 0.55f), false);
            _subtitle.Follow.follow = true;
            _subtitle.Follow.followAngle = 22f;
            _subText = _subtitle.AddText("", UITheme.FontFor(2.0f, SubDist), Vector2.zero, new Vector2(1.5f, 0.4f), title);

            // ---- end screen
            _end = UIPanel.Create("EndScreen", new Vector2(1.75f, 1.2f), EndDist);
            _end.Follow.follow = false;
            _endTitle = _end.AddText("", UITheme.FontFor(4.6f, EndDist), new Vector2(0, 0.43f), new Vector2(1.6f, 0.2f), title, FontStyles.Bold);
            _endTitle.characterSpacing = 8f;
            _end.AddRule(new Vector2(0, 0.315f), 0.24f, accent, 0.005f);
            _endBody = _end.AddText("", UITheme.FontFor(1.9f, EndDist), new Vector2(0, 0.04f), new Vector2(1.55f, 0.5f), UITheme.Body);
            // attribution required by the CC BY-NC(-SA) 3D models (see CREDITS.md)
            _end.AddText("Models: \"Model 50A - Hawksbill Sea Turtle\" by DigitalLife3D (CC BY-NC 4.0) · \"Seagull\" by kenchoo (CC BY-NC-SA 4.0) · human by RigModels.com · Poly Haven (CC0)",
                         UITheme.FontFor(1.0f, EndDist), new Vector2(0, -0.54f), new Vector2(1.66f, 0.06f), UITheme.Muted);

            // ---- pause
            _pause = UIPanel.Create("PauseMenu", new Vector2(0.86f, 1.1f), PauseDist);
            _pause.Follow.follow = false;
            _pauseTitle = _pause.AddText("PAUSED", UITheme.FontFor(2.6f, PauseDist), new Vector2(0, 0.45f), new Vector2(0.8f, 0.1f), title, FontStyles.Bold);
            _pauseTitle.characterSpacing = 10f;
            _pauseRule = _pause.AddRule(new Vector2(0, 0.39f), 0.18f, accent, 0.004f);

            // ---- hints: under the line of sight (-12 deg), never in the middle of the view or in the hands' way
            _hint = UIPanel.Create("Hint", new Vector2(1.2f, 0.3f), HintDist, UITheme.PanelSoft);
            _hint.Follow.heightOffset = -0.36f;
            _hint.Follow.followAngle = 26f;
            _hintText = _hint.AddText("", UITheme.FontFor(1.75f, HintDist), new Vector2(0.02f, 0), new Vector2(1.08f, 0.5f), UITheme.Body);
            _hintAccent = UIPanel.Shape("Accent", _hint.transform, Vector3.zero, UIMesh.RoundedRect(new Vector2(0.008f, 1f), 0.004f, 2), accent, 3);
        }
    }
}
