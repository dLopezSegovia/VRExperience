using System;
using System.Collections.Generic;
using UnityEngine;

namespace SameShore
{
    /// <summary>Skipped: the player held "Skip Objective". It is NOT done: nothing was simulated, its world check is no
    /// longer evaluated and the narrative reads the real state of the scene.</summary>
    public enum ObjectiveState { Pending, Done, Left, Skipped }

    /// <summary>One objective, evaluated against the real state of the scene every frame.</summary>
    public class Objective
    {
        public string Id;
        public string Title;
        public Func<bool> Check;
        /// <summary>Where the spatial marker should point (null = no marker).</summary>
        public Func<Vector3?> Target;
        /// <summary>Optional progress text, e.g. "3/8".</summary>
        public Func<string> Progress;
        /// <summary>Short contextual explanation shown the first time the player gets close to the target.</summary>
        public string Tip;
        public float TipRadius = 3.2f;
        /// <summary>Sticky objectives stay done (journey steps); non-sticky ones mirror the world (flashlight on/off).</summary>
        public bool Sticky;
        /// <summary>Optional: no marker/arrow (e.g. the hatchling has to find the sea by itself).</summary>
        public bool HideMarker;
        /// <summary>Optional: the object to outline as "relevant" (otherwise the interactable closest to Target).</summary>
        public Func<GameObject> Focus;
        /// <summary>"Skip Objective" allowed on this objective (default yes).</summary>
        public bool Skippable = true;
        /// <summary>Id of an objective this one cannot be done without (e.g. "Switch it on" needs "Take your
        /// flashlight"). If that one is skipped while this one is still pending, this one is skipped with it.</summary>
        public string Requires;
        /// <summary>Optional: what the narrative needs when this objective is skipped (only relocations under a fade,
        /// e.g. to the nest for the hatching; never the action itself).</summary>
        public Action OnSkip;

        public bool Resolved => State == ObjectiveState.Done || State == ObjectiveState.Skipped || State == ObjectiveState.Left;

        public ObjectiveState State { get; internal set; }
        public float StateChangedAt { get; internal set; }
        internal bool TipShown;
    }

    /// <summary>
    /// Tracks the current list of objectives (human: "YOUR OBJECTIVES", hatchling: "YOUR JOURNEY"),
    /// drives the world-space HUD and the spatial marker, and raises events for the narrative.
    /// Objectives are presented in order (the first unfinished one is the current one) but the
    /// player can complete them in any order or leave them unfinished.
    /// </summary>
    public class ObjectiveTracker : MonoBehaviour
    {
        public static ObjectiveTracker Instance { get; private set; }

        public string Title { get; private set; }
        public IReadOnlyList<Objective> Objectives => _list;
        public Objective Current { get; private set; }
        public bool Running { get; private set; }

        public event Action<Objective> Completed;
        public event Action<Objective> Reopened;
        public event Action<Objective, string> TipRequested;
        /// <summary>An objective was skipped by the player (the list holds it and any that depended on it).</summary>
        public event Action<Objective, List<Objective>> Skipped;

        readonly List<Objective> _list = new List<Objective>();
        ObjectiveHUD _hud;
        ObjectiveMarker _marker;

        void Awake()
        {
            Instance = this;
            _hud = new GameObject("ObjectivesHUD").AddComponent<ObjectiveHUD>();
            _marker = new GameObject("ObjectiveMarker").AddComponent<ObjectiveMarker>();
        }

        public ObjectiveHUD HUD => _hud;

        public void Begin(string title, IEnumerable<Objective> objectives)
        {
            Title = title;
            _list.Clear();
            _list.AddRange(objectives);
            foreach (var o in _list) { o.State = ObjectiveState.Pending; o.StateChangedAt = Time.time; o.TipShown = false; }
            Running = true;
            _hud.Build(title, _list);
            _hud.Visible = true;
        }

        public void Stop(bool hide = true)
        {
            Running = false;
            Current = null;
            _marker.SetTarget(null);
            if (hide) _hud.Visible = false;
        }

        public Objective Get(string id) => _list.Find(o => o.Id == id);
        public bool IsDone(string id) => Get(id)?.State == ObjectiveState.Done;
        public bool IsSkipped(string id) => Get(id)?.State == ObjectiveState.Skipped;
        /// <summary>Done or skipped (or left behind): the director can move on.</summary>
        public bool IsResolved(string id) { var o = Get(id); return o == null || o.Resolved; }
        /// <summary>Every objective in the list is done or skipped.</summary>
        public bool AllResolved => Running && _list.Count > 0 && _list.TrueForAll(o => o.Resolved);
        public int SkippedCount => _list.FindAll(o => o.State == ObjectiveState.Skipped).Count;

        /// <summary>The current objective can be skipped right now.</summary>
        public bool CanSkipCurrent => Running && Current != null && Current.Skippable && Current.State == ObjectiveState.Pending;

        /// <summary>
        /// "Skip Objective": marks the current objective as skipped (never as done: no completion sound, no world change)
        /// and, with it, the pending objectives that require it. The next pending one becomes current immediately.
        /// Returns the skipped objective, or null if nothing could be skipped.
        /// </summary>
        public Objective SkipCurrent()
        {
            if (!CanSkipCurrent) return null;
            var o = Current;
            var all = new List<Objective> { o };
            Set(o, ObjectiveState.Skipped);
            // cascade: objectives that cannot happen without this one
            bool more = true;
            while (more)
            {
                more = false;
                foreach (var x in _list)
                {
                    if (x.State != ObjectiveState.Pending || string.IsNullOrEmpty(x.Requires)) continue;
                    var req = Get(x.Requires);
                    if (req != null && req.State == ObjectiveState.Skipped) { Set(x, ObjectiveState.Skipped); all.Add(x); more = true; }
                }
            }
            Current = _list.Find(x => x.State == ObjectiveState.Pending);
            _hud.SetCurrent(Current, null);
            _hud.Refresh(_list);
            AudioOneShot.Play2D(SameShoreAssets.I.objectiveLeft, 0.4f);
            foreach (var x in all)
            {
                try { x.OnSkip?.Invoke(); }
                catch (Exception e) { Debug.LogWarning($"[SameShore] objective '{x.Id}' skip action failed: {e.Message}"); }
            }
            Skipped?.Invoke(o, all);
            return o;
        }

        /// <summary>The player moves on: everything still pending is marked as left behind.</summary>
        public void MarkPendingAsLeft()
        {
            bool any = false;
            foreach (var o in _list)
            {
                if (o.State != ObjectiveState.Pending) continue;
                Set(o, ObjectiveState.Left);
                any = true;
            }
            if (any) AudioOneShot.Play2D(SameShoreAssets.I.objectiveLeft, 0.5f);
        }

        /// <summary>Completes an objective that has no world check (e.g. "Return to the nest").</summary>
        public void ForceComplete(string id)
        {
            var o = Get(id);
            if (o != null && o.State != ObjectiveState.Done) Complete(o);
        }

        void Update()
        {
            if (!Running) return;
            foreach (var o in _list)
            {
                if (o.Check == null || o.State == ObjectiveState.Left || o.State == ObjectiveState.Skipped) continue;
                bool done = SafeCheck(o);
                if (done && o.State == ObjectiveState.Pending) Complete(o);
                else if (!done && o.State == ObjectiveState.Done && !o.Sticky)
                {
                    Set(o, ObjectiveState.Pending);
                    Reopened?.Invoke(o);
                }
            }
            Current = _list.Find(o => o.State == ObjectiveState.Pending);
            Vector3? target = Current != null && !Current.HideMarker && Current.Target != null ? Current.Target() : null;
            _marker.SetTarget(target);
            _hud.SetCurrent(Current, target);
            _hud.Refresh(_list);
            HighlightFocus(target);

            if (Current != null && !Current.TipShown && !string.IsNullOrEmpty(Current.Tip) && target.HasValue && PlayerRig.Head != null)
            {
                Vector3 d = target.Value - PlayerRig.Head.position;
                d.y = 0;
                if (d.magnitude < Current.TipRadius * PlayerRig.Scale)
                {
                    Current.TipShown = true;
                    TipRequested?.Invoke(Current, Current.Tip);
                }
            }
        }

        /// <summary>
        /// QA: the object the current objective is about glows softly (Highlighter "relevant"); what a hand is about to
        /// grab glows brighter (VRHand). Explicit Focus first, otherwise the interactable right at the objective's target.
        /// </summary>
        void HighlightFocus(Vector3? target)
        {
            if (Current == null) return;
            GameObject focus = null;
            if (Current.Focus != null)
            {
                try { focus = Current.Focus(); } catch { focus = null; }
            }
            if (focus == null && target.HasValue)
            {
                float best = 0.45f * PlayerRig.Scale;
                foreach (var g in VRGrabbable.All)
                {
                    if (g == null || !g.grabbingEnabled || g.IsHeld || !g.isActiveAndEnabled) continue;
                    float d = (g.transform.position - target.Value).magnitude;
                    if (d < best) { best = d; focus = g.gameObject; }
                }
                foreach (var b in PokeButton.All)
                {
                    if (b == null || !b.interactable || !b.isActiveAndEnabled) continue;
                    float d = (b.transform.position - target.Value).magnitude;
                    if (d < best) { best = d; focus = b.gameObject; }
                }
            }
            if (focus != null) Highlighter.Request(focus, Highlighter.Relevant);
            FocusObject = focus;
        }

        /// <summary>The object highlighted for the current objective (tests).</summary>
        public GameObject FocusObject { get; private set; }

        static bool SafeCheck(Objective o)
        {
            try { return o.Check(); }
            catch (Exception e) { Debug.LogWarning($"[SameShore] objective '{o.Id}' check failed: {e.Message}"); return false; }
        }

        void Complete(Objective o)
        {
            Set(o, ObjectiveState.Done);
            AudioOneShot.Play2D(SameShoreAssets.I.objectiveDone, 0.55f);
            XRInput.HapticBoth(0.25f, 0.08f);
            Completed?.Invoke(o);
        }

        void Set(Objective o, ObjectiveState s)
        {
            o.State = s;
            o.StateChangedAt = Time.time;
            _hud.Animate(o);
        }
    }
}
