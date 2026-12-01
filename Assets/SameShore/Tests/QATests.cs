using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static SameShore.Tests.TestInput;

namespace SameShore.Tests
{
    /// <summary>
    /// QA scenario for the Quest 3 test feedback (Logs/SameShoreSmokeMode.txt = "qa"). Checks every change that can be
    /// verified without the headset and saves comparison views from both bodies in Logs/QA_Views:
    /// UI placement/orientation/size, first-person body, outlines, distance grab, pail gauge, recovery of lost objects,
    /// fader colours, flashlight switches, phone pocket and photo validation, the hatchling's objective, score, neck,
    /// gull orientation and camera clearance, the giant's neck, the plastic, the relief ending, smoke and performance.
    /// </summary>
    public static class QATests
    {
        static SmokeTestRunner T;
        static ObjectiveTracker Obj => ObjectiveTracker.Instance;
        static GameManager GM => GameManager.Instance;
        static T0 F<T0>() where T0 : Object => Object.FindFirstObjectByType<T0>();
        static ExperienceDirector Director => F<ExperienceDirector>();
        static bool HumanReady() => GM.Current == GameState.Human && Obj.Running && ScreenFader.Instance.Alpha < 0.05f;
        static bool TurtleReady() => GM.Current == GameState.Hatchling && F<TurtleController>().enabled && ScreenFader.Instance.Alpha < 0.05f && Obj.Running;

        /// <summary>Panel checks: in front of the eyes at a comfortable distance, upright (no roll), legible.</summary>
        static void PanelChecks(string name, float minDist, float maxDist)
        {
            var go = GameObject.Find(name);
            if (go == null) { T.Check($"UI '{name}' exists", false); return; }
            Transform h = PlayerRig.Head;
            float s = PlayerRig.Scale;
            float d = (go.transform.position - h.position).magnitude / s;
            float roll = Mathf.Abs(go.transform.right.y);
            float minFont = float.MaxValue;
            foreach (var t in go.GetComponentsInChildren<TextMeshPro>())
            {
                if (string.IsNullOrEmpty(t.text) || !t.gameObject.activeInHierarchy) continue;
                float lineH = t.fontSize * UITheme.LinePerUnit * t.transform.lossyScale.y / s;
                float deg = 2f * Mathf.Atan2(lineH * 0.5f, d) * Mathf.Rad2Deg;
                minFont = Mathf.Min(minFont, deg);
            }
            T.Check($"UI '{name}': {d:F2} m away, roll {Mathf.Asin(Mathf.Clamp01(roll)) * Mathf.Rad2Deg:F1} deg, smallest text {minFont:F2} deg",
                    d >= minDist && d <= maxDist && roll < 0.02f && minFont >= 0.95f);
        }

        static IEnumerator SkipUntil(System.Func<bool> cond, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!cond() && Time.realtimeSinceStartup < end)
            {
                if (Obj.Running && Obj.Current != null && ScreenFader.Instance.Alpha < 0.05f && GM.Current == GameState.Human)
                {
                    string id = Obj.Current.Id;
                    Director.RequestSkip();
                    yield return WaitFor(() => Obj.Current == null || Obj.Current.Id != id || !Obj.Running || cond(), 20f);
                }
                var sub = GameObject.Find("Subtitle");
                if (sub != null && sub.activeSelf) yield return Tap(Key.Space);
                yield return null;
            }
        }

        public static IEnumerator Run(SmokeTestRunner t)
        {
            T = t;
            ViewFolder = "QA_Views";
            Setup();
            Object.DontDestroyOnLoad(t.gameObject);

            // ================================================================ menu
            yield return new WaitForSeconds(2.5f);
            PanelChecks("StartMenu", 1.8f, 2.2f);
            SaveView("qa_01_menu.png");
            var ctl = FindButton("Controls:  " + ControlScheme.Label(ControlScheme.Mode));
            T.Check("Main menu offers the controller option (accessibility)", ctl != null);
            if (ctl != null)
            {
                var before = ControlScheme.Mode;
                ctl.Click();
                yield return null;
                T.Check($"Controls option cycles: {ControlScheme.Label(before)} -> {ControlScheme.Label(ControlScheme.Mode)}", ControlScheme.Mode != before);
                ControlScheme.Mode = ControlMode.LeftOnly;
                T.Check("Left-only mode: one hand, the left one; the right hand does not interact",
                        ControlScheme.OneHand && ControlScheme.MainHand == Hand.Left && !ControlScheme.HandAllowed(Hand.Right));
                ControlScheme.Mode = ControlMode.RightOnly;
                T.Check("Right-only mode: one hand, the right one", ControlScheme.OneHand && ControlScheme.MainHand == Hand.Right && ControlScheme.HandAllowed(Hand.Right));
                ControlScheme.Mode = ControlMode.Auto;
            }
            T.Check("Stereo scale guard installed (XR layout hook)", StereoWorldScale.Hooked);

            yield return ClickButton("Full Experience");
            yield return SkipStoryUntil(HumanReady, 90f);
            yield return Click();
            PanelChecks("ObjectivesPanel", 1.45f, 1.75f);
            var hint = GameObject.Find("Hint");
            if (hint != null && hint.activeSelf) PanelChecks("Hint", 1.5f, 1.85f);
            SaveView("qa_02_human_start_ui.png");

            // ================================================================ first-person body
            {
                var avatar = F<HumanAvatar>();
                var follow = avatar.GetComponentInChildren<SkinnedBodyFollow>();
                var body = avatar.GetComponentInChildren<SkinnedMeshRenderer>();
                T.Check($"The first-person body is drawn ({(body != null && body.sharedMesh != null ? body.sharedMesh.vertexCount : 0)} vertices, renderer {(body != null && body.enabled)})",
                        body != null && body.enabled && body.sharedMesh != null && body.sharedMesh.vertexCount > 1000);
                Transform B(string n) => follow.GetComponentsInChildren<Transform>().First(x => x.name == n);
                float upper0 = (B("Forearm.L").position - B("UpperArm.L").position).magnitude;
                yield return AimAt(PlayerRig.Head.position + PlayerRig.FlatForward * 0.5f - Vector3.up * 1.2f);
                yield return new WaitForSeconds(0.5f);
                Vector3 neck = avatar.torso.position + avatar.torso.up * avatar.torsoLength;
                float ahead = Vector3.Dot(neck - PlayerRig.Head.position, PlayerRig.FlatForward);
                float upper1 = (B("Forearm.L").position - B("UpperArm.L").position).magnitude;
                T.Check($"Looking down, the chest stays behind the eyes (neck {ahead * 100:F1} cm along the gaze)", ahead < -0.02f);
                T.Check($"Arms keep their length (upper arm {upper0:F3} -> {upper1:F3} m: no stretching)", Mathf.Abs(upper1 - upper0) < 0.005f);
                SaveView("qa_03_body_looking_down.png");
            }

            // ================================================================ outline + distance grab (afternoon)
            {
                var drink = F<BeachDrink>();
                yield return new WaitForSeconds(0.5f);
                var g = drink.GetComponent<VRGrabbable>();
                T.Check($"The objective's object glows softly (drink outline {Highlighter.ShownStrength(drink.gameObject):F2}), at most {Highlighter.MaxShown} glow at once ({Highlighter.VisibleCount})",
                        Obj.FocusObject == drink.gameObject && Highlighter.ShownStrength(drink.gameObject) > 0.2f && Highlighter.VisibleCount <= Highlighter.MaxShown);
                yield return AimAt(drink.transform.position);
                yield return new WaitForSeconds(0.3f);
                SaveView("qa_04_outline_drink.png");
                var hand = VRHand.Right;
                float d0 = (drink.transform.position - PlayerRig.Head.position).magnitude;
                hand.DebugPull(g);
                yield return new WaitForSeconds(0.7f);
                hand.HeldPose(g, out Vector3 want, out _);
                T.Check($"Distance grab: pulled from {d0:F2} m along a clear arc ({hand.LastPullClear}), now held at the hand ({(g.transform.position - want).magnitude * 100:F1} cm)",
                        hand.Held == g && (g.transform.position - want).magnitude < 0.03f);
                yield return Tap(Key.E);   // put it down
                yield return null;
            }

            // ================================================================ fader: overlapping flashes never leave it white
            {
                var f = ScreenFader.Instance;
                f.Flash(Color.white, 0.5f, 1f);
                yield return new WaitForSeconds(0.2f);
                f.Flash(new Color(0.4f, 0.02f, 0.02f), 0.3f, 0.4f);
                yield return new WaitForSeconds(1.2f);
                Color c = f.FadeColor;
                T.Check($"Overlapping flashes leave the fade colour black ({c.r:F2},{c.g:F2},{c.b:F2}) and no veil ({f.Alpha:F2}/{f.FlashAlpha:F2})",
                        c.r < 0.05f && c.g < 0.05f && c.b < 0.05f && f.FlashAlpha < 0.01f);
            }

            // ================================================================ recovery of lost objects
            {
                var ball = Object.FindObjectsByType<RecoverableItem>(FindObjectsSortMode.None).FirstOrDefault(r => r.name.Contains("Ball"));
                var sea = GameObject.Find("SeaPoint").transform;
                if (ball != null)
                {
                    var rb = ball.GetComponent<Rigidbody>();
                    Vector3 inSea = new Vector3(sea.position.x + 1f, 0.25f, sea.position.z + 3f);
                    rb.position = inSea; ball.transform.position = inSea; rb.linearVelocity = Vector3.zero;
                    yield return WaitFor(() => ball.Recoveries > 0 && (ball.transform.position - ball.Home).magnitude < 0.3f, 8f);
                    yield return new WaitForSeconds(2f);   // and it stays there
                    T.Check($"A grabbable lost in the sea comes back to its place ({ball.Recoveries} recovery, {(ball.transform.position - ball.Home).magnitude:F2} m from home)",
                            ball.Recoveries >= 1 && (ball.transform.position - ball.Home).magnitude < 0.3f);
                }
                else T.Check("Beach ball recoverable", false);
            }

            // ================================================================ sandcastle: gauge and constant amount
            yield return SkipUntil(() => Obj.Get("shovel") != null, 120f);
            {
                var site = F<SandcastleSite>();
                var pail = site.Pail;
                var shovel = F<BeachShovel>();
                var gauge = F<PailGauge>();
                yield return WalkTo(site.DigSpot.position, 1.0f, 30f);
                yield return SkipStoryUntil(HumanReady, 20f);
                yield return StoryTestsGrab(shovel.GetComponent<VRGrabbable>());
                int need = pail.ScoopsToFill;
                for (int i = 0; i < need; i++)
                {
                    yield return Tap(Key.F); yield return new WaitForSeconds(0.6f);   // dig
                    yield return Tap(Key.F); yield return new WaitForSeconds(0.6f);   // pour (no need to let go of the shovel)
                    if (i == 0)
                    {
                        yield return AimAt(pail.transform.position + Vector3.up * 0.2f);
                        yield return new WaitForSeconds(0.4f);
                        T.Check($"Pail gauge shows the progress: '{gauge.Text}'", gauge.Showing && gauge.Text.Contains("1 / " + need));
                        SaveView("qa_05_pail_gauge_partial.png");
                    }
                }
                yield return new WaitForSeconds(0.5f);
                yield return AimAt(pail.transform.position + Vector3.up * 0.2f);
                yield return new WaitForSeconds(0.4f);
                T.Check($"Bucket full after exactly {need} shovelfuls, gauge '{gauge.Text}' ({site.Pours} pours)", pail.Full && site.Pours == need && gauge.Text.Contains("FULL"));
                SaveView("qa_06_pail_gauge_full.png");
                T.Check($"Same amount of sand for every tower (ScoopsToFill {pail.ScoopsToFill} == 3)", pail.ScoopsToFill == 3);
            }

            // ================================================================ flashlight
            yield return SkipUntil(() => Obj.Get("lamp") != null, 300f);
            {
                yield return SkipStoryUntil(HumanReady, 20f);
                var lamp = F<Flashlight>();
                var use = lamp.GetComponent<FlashlightUse>();
                yield return WalkTo(lamp.transform.position, 1.2f, 30f);
                yield return StoryTestsGrab(lamp.GetComponent<VRGrabbable>());
                bool on0 = lamp.IsOn;
                use.OnPress(VRHand.Right);
                yield return null;
                T.Check($"A/X button switches the torch ({on0} -> {lamp.IsOn})", lamp.IsOn != on0);
                yield return new WaitForSeconds(1.3f);   // past the switch's cooldown
                bool on1 = lamp.IsOn;
                bool shook = use.SimulateShake(VRHand.Right);
                bool again = use.SimulateShake(VRHand.Right);
                T.Check($"Shaking switches it too ({on1} -> {lamp.IsOn}), with a cooldown (second shake ignored: {!again})", shook && lamp.IsOn != on1 && !again);
                if (!lamp.IsOn) { yield return new WaitForSeconds(1.2f); use.OnPress(VRHand.Right); }
                yield return AimAt(PlayerRig.Head.position + PlayerRig.FlatForward * 2f - Vector3.up * 0.6f);
                yield return new WaitForSeconds(0.3f);
                SaveView("qa_07_flashlight_on.png");
            }

            // ================================================================ phone: pocket, no automatic photo, validation
            yield return SkipUntil(() => Obj.Get("phone") != null, 300f);
            {
                yield return SkipStoryUntil(HumanReady, 20f);
                var phone = F<PhoneCamera>();
                var pocket = phone.GetComponent<PhonePocket>();
                var turtle = F<PhotoHatchling>();
                Transform h = PlayerRig.Head;
                Vector3 rel = phone.transform.position - h.position;
                T.Check($"The phone waits in the pocket ({-rel.y:F2} m below the eyes, {new Vector2(rel.x, rel.z).magnitude:F2} m away; hip in VR, chest in desktop testing)", pocket.InPocket && -rel.y > 0.35f && new Vector2(rel.x, rel.z).magnitude < 0.5f);
                yield return WalkTo(h.position + PlayerRig.FlatForward * 1.5f, 0.2f, 6f);
                yield return new WaitForSeconds(0.6f);
                Vector3 rel2 = phone.transform.position - PlayerRig.Head.position;
                T.Check($"Walking, the pocket goes along (phone {new Vector2(rel2.x, rel2.z).magnitude:F2} m from the body, never left floating)", new Vector2(rel2.x, rel2.z).magnitude < 0.45f);
                yield return new WaitForSeconds(1f);
                T.Check("No automatic photo", !phone.PhotoTaken && phone.Shots == 0);
                yield return StoryTestsGrab(phone.GetComponent<VRGrabbable>());
                // dropped away from the pocket: it slips back by itself
                yield return AimAt(PlayerRig.Head.position + PlayerRig.FlatForward * 1.2f - Vector3.up * 1.5f);
                yield return Tap(Key.E);
                yield return WaitFor(() => pocket.InPocket, 5f);
                T.Check($"Dropped, the phone returns to the pocket ({pocket.Returns} return)", pocket.InPocket);
                yield return StoryTestsGrab(phone.GetComponent<VRGrabbable>());
                yield return AimAt(PlayerRig.Head.position + Vector3.up * 3f + PlayerRig.FlatForward);
                yield return new WaitForSeconds(0.3f);
                yield return Tap(Key.F);
                yield return new WaitForSeconds(1.8f);
                T.Check($"A photo of the sky does not count ('{phone.LastVerdict}')", !phone.PhotoTaken && phone.InvalidShots == 1 && !F<BeachLog>().PhotoTaken);
                yield return AimAt(turtle.transform.position);
                yield return new WaitForSeconds(0.5f);
                SaveView("qa_08_phone_framing.png");
                yield return Tap(Key.F);
                yield return WaitFor(() => phone.PhotoTaken, 3f);
                T.Check($"Framed and visible: the photo of the turtle counts ('{phone.LastVerdict}')", phone.PhotoTaken && F<BeachLog>().PhotoTaken);
            }

            // ================================================================ ACT II
            yield return SkipUntil(TurtleReady, 150f);
            yield return SkipStoryUntil(TurtleReady, 120f);
            var tc = F<TurtleController>();
            var story = F<TurtleStory>();
            T.Check($"One clear goal: '{Obj.Title}' ({string.Join(", ", Obj.Objectives.Select(o => o.Title))})", Obj.Title == "REACH THE SHORE" && Obj.Get("hole") == null && Obj.Objectives.Count == 2);
            PanelChecks("ObjectivesPanel", 1.45f, 1.75f);
            var score = Director.GetComponent<TurtleScore>();
            yield return new WaitForSeconds(4f);
            T.Check($"The hatchling's score is playing (tension {score.BaseLevel:F2})", score.BaseLevel > 0.1f);
            {
                Vector3 seaP = GameObject.Find("SeaPoint").transform.position;
                Vector3 to = Vector3.ProjectOnPlane(seaP - tc.transform.position, Vector3.up);
                tc.TeleportTo(tc.transform.position, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(1.2f);
                yield return AimAt(PlayerRig.Head.position + to.normalized * 3f + Vector3.up * 0.05f);
                yield return new WaitForSeconds(0.5f);
                SaveView("qa_09_turtle_towards_the_sea.png");
            }
            // neck: look far to the side; the model's neck follows within its limits
            {
                var av = tc.GetComponentInChildren<HatchlingAvatar>();
                yield return AimAt(PlayerRig.Head.position + tc.transform.right * 1f + tc.transform.forward * 0.15f);
                yield return new WaitForSeconds(1.5f);
                Vector2 na = av.NeckAngles;
                T.Check($"Turtle neck follows the gaze within limits (yaw {na.x:F0} deg <= {av.maxNeckYaw}, pitch {na.y:F0})", Mathf.Abs(na.x) > 15f && Mathf.Abs(na.x) <= av.maxNeckYaw + 0.5f);
                yield return AimAt(PlayerRig.Head.position + tc.transform.forward * 0.3f - Vector3.up * 0.4f);
                yield return new WaitForSeconds(1f);
                SaveView("qa_10_turtle_looking_down.png");
            }

            // ================================================================ the gull: facing, sound, camera clearance
            {
                var gulls = F<GullEncounters>();
                var gull = gulls.Gull;
                Transform head = gull.GetComponentsInChildren<Transform>().First(x => x.name.StartsWith("Bone.011"));
                gulls.StartSwoop(tc);
                int samples = 0, forward = 0;
                bool shot = false;
                float veil = 0f;
                for (float k = 0; k < 12f && gulls.Running; k += Time.deltaTime)
                {
                    if (gull.Velocity.magnitude > 1.5f)
                    {
                        samples++;
                        Vector3 hl = gull.transform.InverseTransformPoint(head.position);
                        if (hl.z > 0.05f && Vector3.Dot(gull.transform.forward, gull.Velocity.normalized) > 0.3f) forward++;
                    }
                    float dist = (gull.transform.position - PlayerRig.Head.position).magnitude;
                    if (!shot && dist < 5f && dist > 2f)
                    {
                        shot = true;
                        yield return AimAt(gull.transform.position);
                        SaveView("qa_11_gull_incoming.png");
                    }
                    if (ScreenFader.Instance.Alpha > 0.3f) { Color c = ScreenFader.Instance.FadeColor; veil = Mathf.Max(veil, c.r + c.g + c.b); }
                    yield return null;
                }
                T.Check($"The gull flies head first ({forward}/{samples} flying frames with the head ahead of the body, along its velocity)", samples > 20 && forward >= samples * 0.75f);
                T.Check($"During the attack the screen never turns white (veil colour sum {veil:F2})", veil < 0.3f);
                T.Check($"The score's danger layer rose during the attack (threat {score.Threat:F2})", score.Threat > 0.2f || score.DangerLevel > 0.05f);
            }

            // ================================================================ the giant: neck attached
            {
                var giant = F<GiantHuman>();
                giant.HurryToPhotoSpot();
                yield return WaitFor(() => giant.AtPhotoSpot, 40f);
                var follow = giant.GetComponentInChildren<SkinnedBodyFollow>();
                Transform B(string n) => follow.GetComponentsInChildren<Transform>().First(x => x.name == n);
                Transform hips = B("Hips"), headB = B("Head");
                Vector3 local0 = headB.localPosition;
                Vector3 gf = giant.Feet;
                tc.TeleportTo(MeshKit.OnGround(gf + (tc.transform.position - gf).normalized * 1.2f, 0.02f), Quaternion.LookRotation(Vector3.ProjectOnPlane(gf - tc.transform.position, Vector3.up)).eulerAngles.y);
                yield return new WaitForSeconds(1.5f);
                float drift = (headB.localPosition - local0).magnitude;
                T.Check($"The giant's head stays attached to the neck (head bone moved {drift * 1000:F1} mm from its joint)", drift < 0.001f);
                yield return AimAt(headB.position);
                yield return new WaitForSeconds(0.3f);
                SaveView("qa_12_giant_from_8cm.png");
                yield return AimAt(gf + Vector3.up * 0.4f);
                SaveView("qa_13_giant_legs_from_8cm.png");
            }

            // ================================================================ plastic
            {
                var bag = F<WindBag>();
                if (bag != null && bag.gameObject.activeInHierarchy && !story.BitBag)
                {
                    Vector3 bp = bag.transform.position;
                    tc.TeleportTo(MeshKit.OnGround(bp + Vector3.back * 0.6f, 0.02f), 0f);
                    yield return Hold(4f, Key.W, () => story.BitBag);
                    if (!story.BitBag) { yield return Tap(Key.E); yield return null; }
                    yield return new WaitForSeconds(1.2f);
                    SaveView("qa_14_plastic_pain.png");
                    T.Check($"Plastic: swallowed (gone), dark red edge tint (weight {HurtFeedback.Weight:F2}, peak {HurtFeedback.LastPeak:F2} < 1: never a full veil), slowed",
                            story.BagSwallowed && !bag.gameObject.activeSelf && HurtFeedback.Weight > 0.3f && HurtFeedback.LastPeak < 1f && tc.ExternalSpeedMultiplier < 1f);
                }
                else T.Check("Plastic bag available for the bite", false);
            }

            // ================================================================ smoke + ending
            {
                var fw = F<FireworksShow>();
                var cloudR = fw.Cloud != null ? fw.Cloud.GetComponent<ParticleSystemRenderer>() : null;
                var spent = fw.transform.Find("SpentSmoke");
                T.Check($"Fireworks smoke: dedicated smoke material ({SameShoreAssets.I.smoke?.name}) on the burst clouds and the spent battery, no per-particle trails",
                        SameShoreAssets.I.smoke != null && cloudR != null && cloudR.sharedMaterial == SameShoreAssets.I.smoke &&
                        spent != null && spent.GetComponent<ParticleSystemRenderer>().sharedMaterial == SameShoreAssets.I.smoke &&
                        fw.GetComponentsInChildren<ParticleSystem>().All(p => !p.trails.enabled));
                yield return new WaitForSeconds(6f);
                var route = GameObject.Find("TurtleRoute").transform;
                Vector3 shore = route.GetChild(route.childCount - 1).position;
                tc.TeleportTo(MeshKit.OnGround(shore - Vector3.forward * 1.2f, 0.02f), 0f);
                yield return Hold(12f, Key.W, () => GM.Current == GameState.End);
                yield return WaitFor(() => Director.ReliefPlayed, 5f);
                yield return new WaitForSeconds(1f);
                SaveView("qa_15_relief_at_the_sea.png");
                T.Check($"Reaching the water: relief first (score resolves: {score.Relieved})", Director.ReliefPlayed && score.Relieved);
                yield return WaitFor(() => Director.EndingCarried, 25f);
                T.Check($"Capture: carried off ({Director.EndingLift:F1} m), the veil stays black (never white): {Director.CaptureVeilWasBlack}", Director.EndingCarried && Director.CaptureVeilWasBlack);
                yield return WaitFor(() => GameObject.Find("EndScreen") != null && GameObject.Find("EndScreen").activeSelf, 20f);
                yield return new WaitForSeconds(2f);
                T.Check("End screen: buttons wait until the text has been read", !Director.EndButtonsShown);
                yield return WaitFor(() => Director.EndButtonsShown, 15f);
                PanelChecks("EndScreen", 1.9f, 2.3f);
                SaveView("qa_16_end_screen.png");
            }

            var perf = PerfMonitor.Instance != null ? PerfMonitor.Instance.Total : default;
            Debug.Log($"[SameShoreTest] perf (Editor, no headset): avg {perf.avgMs:F1} ms, worst {perf.maxMs:F1} ms, hitches {perf.hitches}, alloc {perf.allocKBPerFrame:F2} KB/frame, GC {perf.gcs}");
            T.Check($"Managed allocations per frame stay low in play ({perf.allocKBPerFrame:F2} KB/frame avg, Editor)", perf.allocKBPerFrame < 16f);
            T.Finish();
        }

        static IEnumerator StoryTestsGrab(VRGrabbable g)
        {
            var other = VRHand.Right.Held;
            if (other != null && other != g)
            {
                yield return AimAt(MeshKit.OnGround(PlayerRig.Head.position + Vector3.Cross(Vector3.up, PlayerRig.FlatForward) * 0.5f));
                yield return Tap(Key.E);
                yield return null;
            }
            for (int attempt = 0; attempt < 3 && VRHand.Right.Held != g; attempt++)
            {
                yield return AimAt(Center(g.gameObject));
                yield return Tap(Key.E);
                yield return null;
                if (VRHand.Right.Held != g) yield return WalkTo(g.transform.position, 0.6f, 8f);
            }
            T.Check($"Picked up {g.Label}", VRHand.Right.Held == g);
        }
    }
}
