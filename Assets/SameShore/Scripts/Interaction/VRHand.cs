using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SameShore
{
    /// <summary>
    /// One hand of the human (one per controller). Grip = grab / release (throw), trigger = use the held
    /// object, A/X = the held object's own button (torch, phone shutter). In Desktop Testing mode the right hand is
    /// driven by the mouse: E or left click grabs what is under the crosshair, the same again throws/drops it
    /// (towards the crosshair), F or right click uses it.
    ///
    /// QA (Quest 3 tests): objects can be grabbed from a distance by pointing the controller at them (cone around
    /// the controller's forward, line of sight required, the best-aligned object wins and the current choice is
    /// sticky so neighbours do not flicker). Grip pulls the object to the hand along an arc that rises over whatever
    /// is in the way (it never flies through the cooler or the chair), then it is held exactly like a direct grab.
    /// Buttons can also be pressed from a distance (point + trigger). What a hand would grab glows (Highlighter)
    /// instead of the old hover circle. In one-controller mode only the chosen hand interacts.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class VRHand : MonoBehaviour
    {
        public Hand hand = Hand.Right;
        [SerializeField] private float desktopReach = 3.2f;
        [SerializeField] private float velocityWindow = 0.09f;
        [Header("Distance grab")]
        [SerializeField] private float distanceGrabRange = 3.2f;
        [SerializeField] private float distanceGrabAngle = 12f;
        public static bool DistanceGrabEnabled = true;

        public static VRHand Left, Right;
        public static VRHand Get(Hand h) => h == Hand.Left ? Left : Right;
        /// <summary>Hands work only in the human phase (and can be paused by the story).</summary>
        public static bool Enabled = true;
        /// <summary>Text for the desktop crosshair.</summary>
        public static string DesktopPrompt;

        public VRGrabbable Held { get; private set; }
        public VRGrabbable Hovered { get; private set; }
        public bool UseHeld { get; private set; }
        public bool UseDown { get; private set; }
        public Vector3 Velocity { get; private set; }

        /// <summary>Where the hand is (controller anchor, or the desktop stand-in in front of the camera).</summary>
        public Vector3 Position => Anchor != null ? Anchor.position : Vector3.zero;
        public Quaternion Rotation => Anchor != null ? Anchor.rotation : Quaternion.identity;
        /// <summary>Approximate index fingertip (for poking buttons).</summary>
        public Vector3 Fingertip => Position + Rotation * new Vector3(hand == Hand.Left ? 0.01f : -0.01f, -0.015f, 0.07f);

        public bool Desktop => DesktopTestingMode.Active;
        public bool Tracked => Desktop ? hand == Hand.Right :
            OVRInput.IsControllerConnected(hand == Hand.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);

        Transform _desktopAnchor;
        readonly Queue<(float t, Vector3 p, Quaternion r)> _hist = new Queue<(float, Vector3, Quaternion)>();
        Quaternion _relRot;
        Vector3 _relPos;
        Vector3 _desktopThrowTarget;
        bool _desktopThrowPending;
        LineRenderer _ray;
        float _pullT = 1f, _pullDur;
        Vector3 _pullFrom, _pullCtrl;
        int _pullFrame = -1;
        Quaternion _pullFromRot;

        /// <summary>The object this hand would pull from a distance (pointing), if any.</summary>
        public VRGrabbable DistantTarget { get; private set; }
        /// <summary>A world button this hand points at (trigger presses it).</summary>
        public PokeButton AimedButton { get; private set; }
        public bool Pulling => Held != null && _pullT < 1f;
        public int DistanceGrabs { get; private set; }

        Transform Anchor
        {
            get
            {
                if (Desktop)
                {
                    if (hand == Hand.Left) return null;
                    if (_desktopAnchor == null)
                    {
                        _desktopAnchor = new GameObject("~DesktopHand").transform;
                        _desktopAnchor.hideFlags = HideFlags.DontSave;
                    }
                    Transform h = PlayerRig.Head;
                    if (h != null) _desktopAnchor.SetPositionAndRotation(h.TransformPoint(new Vector3(0.2f, -0.24f, 0.42f)), h.rotation);
                    return _desktopAnchor;
                }
                return PlayerRig.Hand(hand);
            }
        }

        void Awake()
        {
            if (hand == Hand.Left) Left = this; else Right = this;
        }

        void OnEnable() => Application.onBeforeRender += BeforeRender;
        void OnDisable() => Application.onBeforeRender -= BeforeRender;

        bool Active()
        {
            var gm = GameManager.Instance;
            return Enabled && gm != null && gm.Current == GameState.Human && PlayerRig.Head != null && Mathf.Abs(PlayerRig.Scale - 1f) < 0.01f &&
                   (Desktop || ControlScheme.HandAllowed(hand));
        }

        void Update()
        {
            UseDown = false;
            UseHeld = false;
            if (!Active())
            {
                if (Held != null) ForceRelease();
                Hovered = null;
                DistantTarget = null;
                AimedButton = null;
                ShowRay(null, Vector3.zero);
                if (hand == Hand.Right) DesktopPrompt = null;
                return;
            }
            if (Desktop) { if (hand == Hand.Right) DesktopUpdate(); return; }
            Transform a = Anchor;
            if (a == null) return;
            Track(a);

            var grip = hand == Hand.Left ? OVRInput.Button.PrimaryHandTrigger : OVRInput.Button.SecondaryHandTrigger;
            var trig = hand == Hand.Left ? OVRInput.Button.PrimaryIndexTrigger : OVRInput.Button.SecondaryIndexTrigger;
            UseDown = OVRInput.GetDown(trig);
            UseHeld = OVRInput.Get(trig);
            bool menuOpen = UIPanel.AnyInteractiveVisible;

            if (Held == null)
            {
                Hovered = FindNearest(a.position);
                DistantTarget = Hovered == null && DistanceGrabEnabled && !menuOpen ? FindDistant(a, DistantTarget) : null;
                AimedButton = Hovered == null && DistantTarget == null && !menuOpen ? FindButton(a) : null;
                VRGrabbable candidate = Hovered != null ? Hovered : DistantTarget;
                if (candidate != null) Highlighter.Request(candidate.gameObject, Highlighter.Aimed);
                if (AimedButton != null) Highlighter.Request(AimedButton.gameObject, Highlighter.Aimed);
                ShowRay(DistantTarget != null ? DistantTarget.transform : AimedButton != null ? AimedButton.transform : null,
                        DistantTarget != null ? Center(DistantTarget) : AimedButton != null ? AimedButton.transform.position : Vector3.zero);
                HoverHaptic(candidate != null ? (UnityEngine.Object)candidate : AimedButton);
                if (OVRInput.GetDown(grip))
                {
                    if (Hovered != null) Grab(Hovered);
                    else if (DistantTarget != null) PullFromDistance(DistantTarget);
                }
                else if (UseDown && AimedButton != null) AimedButton.Press(this);
            }
            else
            {
                ShowRay(null, Vector3.zero);
                DistantTarget = null;
                AimedButton = null;
                if (OVRInput.GetUp(grip)) Release(Pulling ? Vector3.zero : Velocity, Pulling ? Vector3.zero : AngularVelocity());
                else if (UseDown && !Pulling) { Held.Use(this); XRInput.Haptic(hand, 0.3f, 0.04f); }
                else if (XRInput.PrimaryDown(hand) && !Pulling) Held.Press(this);
            }
        }

        UnityEngine.Object _lastHoverHaptic;

        void HoverHaptic(UnityEngine.Object o)
        {
            if (o != null && o != _lastHoverHaptic) XRInput.Haptic(hand, 0.08f, 0.02f);
            _lastHoverHaptic = o;
        }

        void Track(Transform a)
        {
            float now = Time.time;
            _hist.Enqueue((now, a.position, a.rotation));
            while (_hist.Count > 2 && now - _hist.Peek().t > velocityWindow) _hist.Dequeue();
            var first = _hist.Peek();
            float dt = now - first.t;
            Velocity = dt > 1e-4f ? (a.position - first.p) / dt : Vector3.zero;
        }

        Vector3 AngularVelocity()
        {
            if (_hist.Count < 2) return Vector3.zero;
            var first = _hist.Peek();
            float dt = Time.time - first.t;
            if (dt < 1e-4f) return Vector3.zero;
            (Rotation * Quaternion.Inverse(first.r)).ToAngleAxis(out float ang, out Vector3 axis);
            if (ang > 180f) ang -= 360f;
            return axis * (ang * Mathf.Deg2Rad / dt);
        }

        VRGrabbable FindNearest(Vector3 p)
        {
            VRGrabbable best = null;
            float bd = float.MaxValue;
            foreach (var g in VRGrabbable.All)
            {
                if (g == null || !g.grabbingEnabled || g.IsHeld || !g.isActiveAndEnabled) continue;
                if ((g.transform.position - p).sqrMagnitude > 4f) continue;
                float d = g.DistanceTo(p);
                if (d < g.grabRadius && d < bd) { bd = d; best = g; }
            }
            return best;
        }

        static Vector3 Center(VRGrabbable g)
        {
            var cols = g.Colliders;
            if (cols != null)
                foreach (var c in cols)
                    if (c != null && c.enabled && !c.isTrigger) return c.bounds.center;
            return g.transform.position;
        }

        /// <summary>
        /// Distance grab target: inside a cone around the controller's pointing direction (narrower further away,
        /// widened by the object's own size), visible from the controller, best alignment wins. The current target
        /// gets a bonus so two cans side by side do not flicker.
        /// </summary>
        VRGrabbable FindDistant(Transform a, VRGrabbable current)
        {
            Vector3 o = a.position, d = a.forward;
            VRGrabbable best = null;
            float bestScore = float.MaxValue;
            Transform root = PlayerRig.Root;
            foreach (var g in VRGrabbable.All)
            {
                if (g == null || !g.grabbingEnabled || g.IsHeld || !g.isActiveAndEnabled || !g.distanceGrab) continue;
                Vector3 c = Center(g);
                Vector3 to = c - o;
                float dist = to.magnitude;
                if (dist > distanceGrabRange || dist < 0.12f) continue;
                float size = 0.5f * Bounds(g).size.magnitude;
                float allowed = Mathf.Lerp(distanceGrabAngle, distanceGrabAngle * 0.55f, dist / distanceGrabRange) + Mathf.Atan2(size, dist) * Mathf.Rad2Deg;
                float angle = Vector3.Angle(d, to);
                if (angle > allowed) continue;
                float score = angle / allowed + dist * 0.04f;
                if (g == current) score *= 0.7f;
                if (score >= bestScore) continue;
                if (Physics.Linecast(o, c, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    bool own = hit.rigidbody == g.Body || hit.collider.transform.IsChildOf(g.transform);
                    bool player = root != null && hit.collider.transform.IsChildOf(root);
                    if (!own && !player) continue;
                }
                best = g;
                bestScore = score;
            }
            return best;
        }

        PokeButton FindButton(Transform a)
        {
            PokeButton best = null;
            float bestAngle = float.MaxValue;
            foreach (var b in PokeButton.All)
            {
                if (b == null || !b.interactable || !b.isActiveAndEnabled) continue;
                Vector3 to = b.transform.position - a.position;
                float dist = to.magnitude;
                if (dist > distanceGrabRange || dist < 0.08f) continue;
                float angle = Vector3.Angle(a.forward, to);
                float allowed = Mathf.Lerp(9f, 5f, dist / distanceGrabRange) + Mathf.Atan2(0.05f, dist) * Mathf.Rad2Deg;
                if (angle > allowed || angle >= bestAngle) continue;
                best = b;
                bestAngle = angle;
            }
            return best;
        }

        void ShowRay(Transform target, Vector3 end)
        {
            if (target == null || Desktop)
            {
                if (_ray != null) _ray.enabled = false;
                return;
            }
            if (_ray == null)
            {
                _ray = gameObject.AddComponent<LineRenderer>();
                _ray.positionCount = 2;
                _ray.useWorldSpace = true;
                _ray.sharedMaterial = SameShoreAssets.I.uiLine;
                _ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ray.receiveShadows = false;
                _ray.widthMultiplier = 0.0025f;
                _ray.colorGradient = new Gradient
                {
                    colorKeys = new[] { new GradientColorKey(new Color(1f, 0.88f, 0.65f), 0), new GradientColorKey(new Color(1f, 0.88f, 0.65f), 1) },
                    alphaKeys = new[] { new GradientAlphaKey(0.0f, 0), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0.0f, 1) }
                };
            }
            _ray.enabled = true;
            _ray.SetPosition(0, Anchor.position);
            _ray.SetPosition(1, end);
        }

        /// <summary>Tests / desktop: the same distance pull as pointing + grip on the headset.</summary>
        public void DebugPull(VRGrabbable g) { if (Held == null && g != null) PullFromDistance(g); }

        /// <summary>The control point of the last pull's arc and whether that arc was clear of obstacles (tests).</summary>
        public bool LastPullClear { get; private set; }

        /// <summary>Grip while pointing: the object flies to the hand along an obstacle-free arc and is then held.</summary>
        void PullFromDistance(VRGrabbable g)
        {
            Vector3 from = g.transform.position;
            Quaternion fromRot = g.transform.rotation;
            Grab(g);
            HeldPose(g, out Vector3 to, out _);
            _pullFrom = from;
            _pullFromRot = fromRot;
            float dist = (to - from).magnitude;
            _pullDur = Mathf.Clamp(0.2f + dist * 0.09f, 0.22f, 0.5f);
            _pullCtrl = ArcControl(g, from, to);
            LastPullClear = ArcClear(g, from, _pullCtrl, to, Mathf.Clamp(Bounds(g).extents.magnitude, 0.03f, 0.2f), PlayerRig.Root);
            _pullT = 0f;
            DistanceGrabs++;
            g.transform.SetPositionAndRotation(from, fromRot);
            AudioOneShot.PlayAt(SameShoreAssets.I.Clip("pickup_rustle"), from, 0.4f, 0.3f, 6f, 1.25f);
        }

        /// <summary>Bezier control point high enough that the path clears the scenery between the object and the hand.</summary>
        Vector3 ArcControl(VRGrabbable g, Vector3 from, Vector3 to)
        {
            float r = Mathf.Clamp(Bounds(g).extents.magnitude, 0.03f, 0.2f);
            Transform root = PlayerRig.Root;
            for (int i = 0; i < 4; i++)
            {
                Vector3 ctrl = (from + to) * 0.5f + Vector3.up * (0.15f + 0.25f * i + 0.08f * (to - from).magnitude);
                if (ArcClear(g, from, ctrl, to, r, root)) return ctrl;
            }
            return (from + to) * 0.5f + Vector3.up * 1.1f;
        }

        static bool ArcClear(VRGrabbable g, Vector3 a, Vector3 c, Vector3 b, float r, Transform root)
        {
            // start just above where it rests (the table/cooler/sand under it is not an obstacle)
            Vector3 prev = a + Vector3.up * (r + 0.02f);
            for (int i = 1; i <= 8; i++)
            {
                Vector3 p = Bez(a, c, b, i / 8f);
                Vector3 d = p - prev;
                foreach (var h in Physics.SphereCastAll(prev, r * 0.8f, d.normalized, d.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (h.rigidbody == g.Body || h.collider.transform.IsChildOf(g.transform)) continue;
                    if (root != null && h.collider.transform.IsChildOf(root)) continue;
                    if (h.collider is TerrainCollider && i == 1) continue;
                    return false;
                }
                prev = p;
            }
            return true;
        }

        static Vector3 Bez(Vector3 a, Vector3 c, Vector3 b, float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;

        public void Grab(VRGrabbable g)
        {
            if (g == null || g.IsHeld) return;
            var other = hand == Hand.Left ? Right : Left;
            if (other != null && other.Held == g) other.ForceRelease();
            Held = g;
            _pullT = 1f;
            Transform a = Anchor;
            _relRot = Quaternion.Inverse(a.rotation) * g.transform.rotation;
            _relPos = a.InverseTransformPoint(g.transform.position);
            if (!Desktop && !g.usePose && (g.transform.position - a.position).magnitude > 0.2f)
            {
                // pulled from afar: hold it just in front of the controller, not at the distance it was grabbed from
                _relPos = new Vector3(hand == Hand.Left ? 0.02f : -0.02f, -0.02f, 0.07f + Mathf.Clamp(Bounds(g).extents.magnitude, 0f, 0.15f));
            }
            g.OnGrab(this);
            XRInput.Haptic(hand, 0.25f, 0.05f);
            Follow();
        }

        public void Release(Vector3 velocity, Vector3 angular)
        {
            var g = Held;
            if (g == null) return;
            Held = null;
            _pullT = 1f;
            g.OnRelease(this, velocity, angular);
        }

        public void ForceRelease()
        {
            if (Held != null) Release(Vector3.zero, Vector3.zero);
        }

        void LateUpdate()
        {
            if (Held != null) Follow();
        }

        void BeforeRender()
        {
            if (Held != null && !Desktop) Follow();
        }

        /// <summary>The pose the held object should have now.</summary>
        public void HeldPose(VRGrabbable g, out Vector3 pos, out Quaternion rot)
        {
            Transform a = Anchor;
            if (Desktop)
            {
                Transform h = PlayerRig.Head;
                rot = h.rotation * Quaternion.Euler(g.desktopEuler);
                pos = h.TransformPoint(g.desktopOffset);
                if (!g.usePose)
                {
                    // keep the object's own orientation around the view yaw
                    rot = Quaternion.Euler(0, h.eulerAngles.y, 0) * _relRotDesktop;
                }
                return;
            }
            if (g.usePose)
            {
                Vector3 pp = g.posePosition;
                Vector3 pe = g.poseEuler;
                if (hand == Hand.Left) { pp.x = -pp.x; pe.y = -pe.y; pe.z = -pe.z; }
                rot = a.rotation * Quaternion.Euler(pe);
                pos = a.TransformPoint(pp);
            }
            else
            {
                rot = a.rotation * _relRot;
                pos = a.TransformPoint(_relPos);
            }
        }

        void Follow()
        {
            if (Held == null || Anchor == null) return;
            HeldPose(Held, out Vector3 p, out Quaternion r);
            if (_pullT < 1f)
            {
                if (Time.frameCount != _pullFrame) { _pullFrame = Time.frameCount; _pullT = Mathf.Min(1f, _pullT + Time.deltaTime / Mathf.Max(0.05f, _pullDur)); }
                float e = _pullT * _pullT * (3f - 2f * _pullT);
                p = Bez(_pullFrom, _pullCtrl, p, e);
                r = Quaternion.Slerp(_pullFromRot, r, e);
                if (_pullT >= 1f) XRInput.Haptic(hand, 0.3f, 0.05f);
            }
            Held.transform.SetPositionAndRotation(p, r);
            Held.Body.position = p;
            Held.Body.rotation = r;
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Bounds of the object's solid colliders (no allocation, unlike scanning its renderers).</summary>
        static Bounds Bounds(VRGrabbable g)
        {
            bool any = false;
            Bounds b = new Bounds(g.transform.position, Vector3.one * 0.05f);
            var cols = g.Colliders;
            if (cols != null)
                foreach (var c in cols)
                {
                    if (c == null || !c.enabled || c.isTrigger) continue;
                    if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
                }
            return b;
        }

        // ------------------------------------------------------------------ desktop testing
        Quaternion _relRotDesktop = Quaternion.identity;

        /// <summary>Crosshair ray that ignores the player's own body/capsule and what the hand carries.</summary>
        public static bool DesktopRay(Transform h, float reach, out RaycastHit hit, Rigidbody ignore = null)
        {
            hit = default;
            Transform root = PlayerRig.Root;
            float best = float.MaxValue;
            bool found = false;
            foreach (var x in Physics.RaycastAll(h.position, h.forward, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (x.distance >= best) continue;
                if (ignore != null && x.rigidbody == ignore) continue;
                if (root != null && x.collider.transform.IsChildOf(root)) continue;
                best = x.distance;
                hit = x;
                found = true;
            }
            return found;
        }

        void DesktopUpdate()
        {
            Transform h = PlayerRig.Head;
            Track(Anchor);
            bool interact = XRInput.KeyDown(XRInput.KeyId.E) || (DesktopTestingMode.Instance != null && DesktopTestingMode.Instance.WorldClickDown);
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            bool captured = DesktopTestingMode.Instance != null && DesktopTestingMode.Instance.Captured;
            UseDown = XRInput.KeyDown(XRInput.KeyId.F) || (m != null && captured && m.rightButton.wasPressedThisFrame);
            UseHeld = XRInput.KeyHeld(XRInput.KeyId.F) || (m != null && captured && m.rightButton.isPressed);
#endif
            DesktopRay(h, desktopReach, out RaycastHit hit, Held != null ? Held.Body : null);
            VRGrabbable aimed = null;
            if (hit.collider != null && (Held == null || hit.rigidbody != Held.Body))
                aimed = hit.collider.GetComponentInParent<VRGrabbable>();
            if (aimed != null && (!aimed.grabbingEnabled || aimed.IsHeld)) aimed = null;
            Hovered = Held == null ? aimed : null;
            if (Hovered != null) Highlighter.Request(Hovered.gameObject, Highlighter.Aimed);

            if (Held == null)
            {
                DesktopPrompt = aimed != null ? "E / click: pick up " + aimed.Label : PokeButton.DesktopAimed != null ? "E / click: press " + PokeButton.DesktopAimed.Label : null;
                if (interact && aimed == null && PokeButton.DesktopAimed == null)
                    Debug.Log($"[SameShore] desktop grab: nothing grabbable under the crosshair (hit '{(hit.collider != null ? hit.collider.name : "none")}' at {hit.distance:F2} m)");
                if (interact && aimed != null)
                {
                    _relRotDesktop = Quaternion.Inverse(Quaternion.Euler(0, h.eulerAngles.y, 0)) * aimed.transform.rotation;
                    Grab(aimed);
                }
                return;
            }
            DesktopPrompt = (Held.throwable ? "E / click: throw " : "E / click: put down ") + Held.Label +
                            (Held.GetComponent<IVRUsable>() != null ? "  ·  F / right click: use" : "");
            if (UseDown) Held.Use(this);
            if (interact)
            {
                if (Held.throwable)
                {
                    // throw towards the crosshair on a natural arc (flight time grows with distance)
                    Vector3 target = hit.collider != null ? hit.point : h.position + h.forward * 4f;
                    var tt = hit.collider != null ? hit.collider.GetComponentInParent<ThrowTarget>() : null;
                    if (tt != null && tt.aimPoint != null) target = tt.aimPoint.position;
                    Vector3 from = Held.transform.position;
                    float dist = new Vector2(target.x - from.x, target.z - from.z).magnitude;
                    // a mouse click is not an arm: add the scatter of a real throw (grows with distance), so the
                    // desktop toss is a skill shot like in VR and not a guaranteed basket
                    Vector2 scatter = UnityEngine.Random.insideUnitCircle * (0.04f + 0.055f * dist);
                    target += new Vector3(scatter.x, 0f, scatter.y);
                    float tf = Mathf.Clamp(0.45f + dist * 0.16f, 0.45f, 1.3f);
                    Vector3 v = (target - from) / tf - 0.5f * Physics.gravity * tf;
                    Release(v / Mathf.Max(0.01f, Held.throwScale), Vector3.zero);
                }
                else
                {
                    Vector3 drop = hit.collider != null && hit.distance < desktopReach ? hit.point + Vector3.up * 0.05f : h.position + h.forward * 0.9f;
                    var g = Held;
                    // laid down level (tools flat on the sand), its lowest point just above the surface
                    Quaternion rot = g.usePose ? Quaternion.Euler(0, h.eulerAngles.y, 0) : g.transform.rotation;
                    g.transform.SetPositionAndRotation(drop, rot);
                    Physics.SyncTransforms();
                    float low = float.MaxValue;
                    foreach (var c in g.Colliders) if (c != null && c.enabled && !c.isTrigger) low = Mathf.Min(low, c.bounds.min.y);
                    float ground = Mathf.Max(MeshKit.GroundY(drop), hit.collider != null ? hit.point.y : drop.y - 0.05f);
                    if (low < float.MaxValue) drop.y += ground + 0.01f - low;
                    g.transform.position = drop;
                    g.Body.position = drop;
                    g.Body.rotation = rot;
                    Release(Vector3.zero, Vector3.zero);
                }
            }
        }
    }
}
