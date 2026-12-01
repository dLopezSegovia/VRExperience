using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static SameShore.Tests.TestInput;

namespace SameShore.Tests
{
    /// <summary>
    /// "Skip Objective" scenario (Logs/SameShoreSmokeMode.txt = "skip"). The whole Full Experience is played by skipping
    /// EVERY objective with the real gesture (K held for 4 s in Desktop Testing; the same code path as a held thumbstick
    /// click on the Quest), except one completed normally. Checks: the pill on the objectives panel, the 4 s hold (a short
    /// hold or a pause never skips, holding on never chain-skips), the skipped objective is marked skipped and NOT done,
    /// no skipped action is simulated in the human phase, dependent objectives are skipped with their prerequisite,
    /// relocations for the story, the bag still blows away, the consequences are staged for the hatchling, the hatchling's
    /// two objectives (out of the nest, to the shore) and the ending.
    /// </summary>
    public static class SkipTests
    {
        static SmokeTestRunner T;
        static ObjectiveTracker Obj => ObjectiveTracker.Instance;
        static GameManager GM => GameManager.Instance;
        static T0 F<T0>() where T0 : Object => Object.FindFirstObjectByType<T0>(FindObjectsInactive.Include);
        static ExperienceDirector D => F<ExperienceDirector>();
        static ObjectiveSkip Skip => ObjectiveSkip.Instance;
        static bool HumanReady() => GM.Current == GameState.Human && Obj.Running && ScreenFader.Instance.Alpha < 0.05f;
        static bool TurtleReady() => GM.Current == GameState.Hatchling && F<TurtleController>().enabled && ScreenFader.Instance.Alpha < 0.05f && Obj.Running;

        static IEnumerator HoldReal(Key k, float seconds)
        {
            yield return Press(k);
            yield return new WaitForSecondsRealtime(seconds);
            yield return Release();
        }

        static IEnumerator WaitSkippable(string id, float timeout = 90f)
        {
            yield return SkipStoryUntil(() => D.SkipObjectiveAvailable && Obj.Current != null && Obj.Current.Id == id, timeout);
        }

        /// <summary>Holds K for 4 s on the expected current objective and checks that exactly that one was skipped.</summary>
        static IEnumerator SkipByHold(string id, string also = null, float hold = ObjectiveSkip.HoldSeconds + 0.6f)
        {
            yield return WaitSkippable(id);
            var o = Obj.Current;
            if (o == null || o.Id != id) { T.Check($"'{id}' is the current objective, ready to skip (current: {o?.Id ?? "none"})", false); yield break; }
            int before = Skip.SkipsDone;
            yield return HoldReal(Key.K, hold);
            yield return null;
            bool alsoOk = also == null || (Obj.Get(also) != null && Obj.Get(also).State == ObjectiveState.Skipped);
            T.Check($"Hold 4 s: '{o.Title}' skipped{(also != null ? $" (with '{Obj.Get(also)?.Title}', which needs it)" : "")}; one skip, not done",
                    o.State == ObjectiveState.Skipped && Skip.SkipsDone == before + 1 && alsoOk);
        }

        /// <summary>Navigation objectives: skipping relocates the player (under a fade) where the story continues.</summary>
        static IEnumerator SkipAndRelocate(string id, float within)
        {
            yield return WaitSkippable(id);
            Vector3? target = Obj.Current != null && Obj.Current.Target != null ? Obj.Current.Target() : null;
            yield return SkipByHold(id);
            yield return new WaitForSeconds(1.4f);
            float d = target.HasValue ? Flat(PlayerRig.Head.position - target.Value) : 99f;
            T.Check($"Skipping '{id}' moves the player there for the story ({d:F2} m from the target)", d < within);
        }

        static void PanelChecks(string name)
        {
            var go = GameObject.Find(name);
            if (go == null) { T.Check($"UI '{name}' exists", false); return; }
            Transform h = PlayerRig.Head;
            float s = PlayerRig.Scale;
            float d = (go.transform.position - h.position).magnitude / s;
            float minFont = float.MaxValue;
            foreach (var t in go.GetComponentsInChildren<TextMeshPro>())
            {
                if (string.IsNullOrEmpty(t.text) || !t.gameObject.activeInHierarchy) continue;
                float lineH = t.fontSize * UITheme.LinePerUnit * t.transform.lossyScale.y / s;
                minFont = Mathf.Min(minFont, 2f * Mathf.Atan2(lineH * 0.5f, d) * Mathf.Rad2Deg);
            }
            T.Check($"UI '{name}' with the skip pill: {d:F2} m, smallest text {minFont:F2} deg, roll 0", d > 1.4f && d < 1.8f && minFont >= 0.95f && Mathf.Abs(go.transform.right.y) < 0.02f);
        }

        public static IEnumerator Run(SmokeTestRunner t)
        {
            T = t;
            ViewFolder = "Skip_Views";
            Setup();
            yield return new WaitForSeconds(2f);
            T.Check("Skip system present (ObjectiveSkip on the director)", Skip != null);
            T.Check("Nothing to skip in the main menu", !D.SkipObjectiveAvailable);

            yield return ClickButton("Full Experience");
            yield return SkipStoryUntil(HumanReady, 90f);
            yield return WaitSkippable("drink", 30f);
            var hud = Obj.HUD;

            // ---------------------------------------------------------------- the pill
            T.Check("'Skip Objective' pill shown on the objectives panel", hud.SkipAvailable && hud.SkipPill != null && hud.SkipPill.activeInHierarchy);
            PanelChecks("ObjectivesPanel");
            T.Check("Controls card explains the hold", Resources.FindObjectsOfTypeAll<TextMeshPro>().Any(x => x != null && x.text != null && x.text.Contains("skip objective")));

            // a short hold never skips; the pill fills and empties again
            var drinkObj = Obj.Current;
            yield return Press(Key.K);
            yield return new WaitForSecondsRealtime(1.6f);
            float mid = hud.SkipProgress;
            var label = hud.SkipPill.GetComponentInChildren<TextMeshPro>();
            string midLabel = label != null ? label.text : "";
            yield return AimAt(hud.PanelObject.transform.position);
            SaveView("skip_01_hold_human.png");
            yield return Release();
            yield return null;
            T.Check($"Holding fills the pill ({mid:P0} after 1.6 s, '{midLabel}')", mid > 0.25f && mid < 0.6f && midLabel.Contains("Skipping"));
            T.Check("Releasing before 4 s cancels: nothing skipped, the pill empties", drinkObj.State == ObjectiveState.Pending && Obj.Current == drinkObj && hud.SkipProgress == 0f && Skip.SkipsDone == 0);
            yield return AimAt(PlayerRig.Head.position + PlayerRig.FlatForward * 2f);

            // paused: the hold does nothing (and the old pause option is still there)
            yield return Tap(Key.P);
            yield return null;
            T.Check("Pause menu still offers 'Skip this activity' (kept)", D.Paused && FindButton("Skip this activity") != null);
            T.Check("While paused the skip pill is hidden", !hud.SkipAvailable);
            yield return HoldReal(Key.K, ObjectiveSkip.HoldSeconds + 0.6f);
            T.Check("Holding 4 s while paused never skips", drinkObj.State == ObjectiveState.Pending && Skip.SkipsDone == 0);
            yield return Tap(Key.P);
            yield return new WaitForSecondsRealtime(0.3f);

            // ---------------------------------------------------------------- afternoon
            var drink = F<BeachDrink>();
            yield return SkipByHold("drink");
            T.Check("The skipped drink was not simulated (never picked up) and is not counted as done", !drink.PickedUp && !Obj.IsDone("drink"));
            T.Check("The next objective becomes current at once", Obj.Current != null && Obj.Current.Id == "music");
            T.Check("Skip recorded in the beach log", F<BeachLog>().SkippedObjectives.Contains("Pick up your drink"));
            drink.ForceComplete();   // doing it later does not turn a skipped objective into a done one
            yield return null;
            yield return null;
            T.Check("A skipped objective stays 'skipped' (no hidden completion later)", drinkObj.State == ObjectiveState.Skipped);
            // the normal way still works next to the skip
            var music = F<MusicPlayer>();
            music.SetOn(true);
            yield return WaitFor(() => Obj.IsDone("music"), 5f);
            T.Check("Normal completion is unaffected (music turned on -> done)", Obj.IsDone("music"));
            var cans = F<CanTossGame>();
            yield return SkipByHold("cans", null, 9f);
            T.Check("Holding on after a skip never chains into the next objective (9 s hold = 1 skip)", Skip.SkipsDone == 2);
            T.Check($"Skipped can toss not simulated: {cans.Thrown} cans thrown", cans.Thrown == 0 && !cans.Done);

            // ---------------------------------------------------------------- sandcastle
            var castle = F<SandcastleSite>();
            foreach (var id in new[] { "shovel", "fill", "flip", "castle" }) yield return SkipByHold(id);
            T.Check($"Skipped castle not simulated (towers {castle.Towers}, digs {castle.Digs})", !castle.Finished && castle.Towers == 0 && castle.Digs == 0);

            // ---------------------------------------------------------------- snack
            yield return SkipAndRelocate("towel", 2.6f);
            var sandwich = F<Sandwich>();
            yield return SkipByHold("take", "eat");
            T.Check("Skipped snack not simulated (no bites)", !sandwich.Eaten && sandwich.Bites == 0);
            var bag = F<WindBag>();
            yield return SkipStoryUntil(() => bag.State == WindBag.Phase.Landed || Obj.Get("louder") != null, 40f);
            T.Check("The bag still blows away to the wet sand (the story's consequence is kept)", bag.State == WindBag.Phase.Landed || bag.State == WindBag.Phase.Flying);

            // ---------------------------------------------------------------- evening
            var fw = F<FireworksShow>();
            yield return SkipByHold("louder");
            yield return SkipByHold("fireworks", "show");
            T.Check("Skipped fireworks not simulated (none launched)", !fw.Started && F<BeachLog>().FireworksLaunched == 0);

            // ---------------------------------------------------------------- lights
            var garland = F<LightGarland>();
            foreach (var id in new[] { "reel", "umbrella" }) yield return SkipByHold(id);
            yield return SkipByHold("posts", "on");
            T.Check($"Skipped light string not simulated (hooked {garland.Hooked}, lights off)", garland.Hooked == 0 && !garland.LightsOn);

            // ---------------------------------------------------------------- flashlight, nest, photo
            var lamp = F<Flashlight>();
            yield return SkipByHold("lamp", "on");
            T.Check("Skipped flashlight not simulated (not taken, off)", !lamp.GetComponent<VRGrabbable>().WasEverGrabbed && !lamp.IsOn);
            yield return SkipAndRelocate("follow", 2.6f);
            yield return SkipAndRelocate("back", 3.2f);
            yield return SkipAndRelocate("closer", 2.4f);
            var phone = F<PhoneCamera>();
            yield return SkipByHold("phone", "shoot");
            yield return null;
            T.Check("Skipped photo not simulated (no photo, shutter disarmed)", !phone.PhotoTaken && !phone.Armed && !F<BeachLog>().PhotoTaken);
            int humanSkips = Skip.SkipsDone;

            // ---------------------------------------------------------------- the hatchling's beach
            yield return SkipStoryUntil(TurtleReady, 150f);
            T.Check("The story continues into the hatchling's night", TurtleReady());
            var log = F<BeachLog>();
            var staged = string.Join(" | ", D.Staged);
            T.Check($"Consequences staged for the hatchling: {staged}",
                    castle.Finished && garland.LightsOn && fw.Started && cans.Done && D.Staged.Count >= 5);
            T.Check($"Music staged for the hatchling (switched on, volume {music.VolumeLevel + 1})", music.Wanted && music.VolumeLevel >= 1);
            T.Check("The log says what was skipped and staged (not that the human did it)",
                    log.Summary().Contains("Skipped:") && log.Timeline.Any(e => e.what.StartsWith("staged for the hatchling")));
            T.Check("The giant still walks the night (default route) and the photo uses the default spot", F<GiantHuman>().Playing && !log.PhotoTaken && log.NightPath.Count == 0);

            // ---------------------------------------------------------------- hatchling: both objectives
            var story = F<TurtleStory>();
            var turtle = F<TurtleController>();
            var nest = F<NestController>();
            yield return WaitSkippable("nest", 20f);
            T.Check("The pill is shown in the hatchling phase too", hud.SkipAvailable && hud.SkipPill.activeInHierarchy);
            yield return Press(Key.K);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return AimAt(hud.PanelObject.transform.position);
            SaveView("skip_02_hold_hatchling.png");
            yield return Release();
            yield return AimAt(turtle.transform.position + Vector3.forward * 2f);
            yield return SkipByHold("nest");
            yield return WaitFor(() => ScreenFader.Instance.Alpha < 0.05f && D.SkipObjectiveAvailable, 10f);
            float fromNest = Flat(turtle.transform.position - nest.transform.position);
            T.Check($"Skipping 'Crawl out of the nest' places her outside it ({fromNest:F2} m), still in control", fromNest > 0.9f && turtle.enabled);
            T.Check("Next objective: Reach the Shore", Obj.Current != null && Obj.Current.Id == "ocean");
            float strength = F<TurtleVitality>().Strength;
            yield return SkipByHold("ocean");
            yield return WaitFor(() => D.EndButtonsShown, 60f);
            T.Check("Skipping 'Reach the Shore' plays the ending (relief, end screen)", D.ReliefPlayed && D.EndButtonsShown && GM.Current == GameState.End);
            T.Check("Encounters she skipped are not simulated (no plastic swallowed)", !story.BitBag && !story.BagSwallowed);
            T.Check($"Nothing she went through is undone (strength {strength:P0} kept until the ending)", strength > 0f);
            T.Check($"Total skips {Skip.SkipsDone} (human {humanSkips})", Skip.SkipsDone == humanSkips + 2);
            SaveView("skip_03_end.png");
            T.Finish();
        }
    }
}
