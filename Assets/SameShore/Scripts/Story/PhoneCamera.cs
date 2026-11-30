using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SameShore
{
    // =====================================================================================================
    // Scene 8: the phone
    // =====================================================================================================

    /// <summary>
    /// The phone: held up, its screen shows the live camera preview (low-res render texture, only while held).
    /// QA (Quest 3 tests): photos are NEVER taken automatically. The player takes the phone out of the pocket,
    /// frames and presses the shutter explicitly (A / X, or the trigger). Every shot clicks and flashes (sound, a
    /// short white blink on the phone's screen, the flash light, a gentle haptic), and is then checked:
    ///  - the little turtle must be inside the camera's frame (with a margin) and close enough to be a subject,
    ///  - and visible: rays from the lens to the turtle must not hit anything else first (towel, chair, a leg...).
    /// Only a valid photo of the turtle completes the objective and is stored for the hatchling's act (where the
    /// human, in the same place, takes the same photo with the flash). Photos of the beach or of nothing are kept on
    /// the screen but change nothing; the player gets a hint and can try again.
    /// </summary>
    public class PhoneCamera : MonoBehaviour, IVRUsable, IVRPressable
    {
        [SerializeField] private Camera previewCamera;
        [SerializeField] private Renderer screen;
        [SerializeField] private Light flash;
        [SerializeField] private Vector2Int resolution = new Vector2Int(240, 420);
        [SerializeField] private float maxSubjectDistance = 3.6f;
        [SerializeField, Range(0f, 0.3f)] private float frameMargin = 0.06f;

        /// <summary>A valid photo of the turtle was taken (or the activity was skipped).</summary>
        public bool PhotoTaken { get; private set; }
        public bool Armed { get; set; }
        public Transform Subject { get; set; }
        public int Shots { get; private set; }
        public int InvalidShots { get; private set; }
        public string LastVerdict { get; private set; } = "";
        public event Action Shot;
        /// <summary>Raised after every shot with (valid, message for the player).</summary>
        public event Action<bool, string> Judged;

        RenderTexture _rt;
        Texture2D _photo;
        VRGrabbable _g;
        Material _screenMat;
        int _frame;
        bool _busy;
        float _blink;

        void Awake()
        {
            _g = GetComponent<VRGrabbable>();
            if (previewCamera != null) previewCamera.enabled = false;
            if (flash != null) flash.enabled = false;
            if (screen != null) { _screenMat = new Material(screen.sharedMaterial); screen.sharedMaterial = _screenMat; }
        }

        void Update()
        {
            bool live = _g != null && _g.IsHeld && !PhotoTaken && previewCamera != null && !_busy;
            if (live && _rt == null)
            {
                _rt = new RenderTexture(resolution.x, resolution.y, 16) { name = "PhonePreview" };
                previewCamera.targetTexture = _rt;
            }
            if (live && _screenMat != null && _screenMat.GetTexture("_BaseMap") != _rt) _screenMat.SetTexture("_BaseMap", _rt);
            // render the preview at half the frame rate (cheap on Quest)
            if (live && (_frame++ & 1) == 0) previewCamera.Render();
            if (_screenMat != null)
            {
                _blink = Mathf.MoveTowards(_blink, 0f, Time.deltaTime * 4f);
                _screenMat.SetColor("_BaseColor", Color.Lerp(Color.white, new Color(4f, 4f, 4f), _blink));
            }
        }

        public void OnUse(VRHand hand) => Press(hand);
        public void OnPress(VRHand hand) => Press(hand);

        void Press(VRHand hand)
        {
            if (!Armed || PhotoTaken || _busy) return;
            StartCoroutine(TakePhoto(hand, false));
        }

        /// <summary>Skip (pause menu) / tests: the photo is taken as if correctly framed.</summary>
        public void Shoot()
        {
            if (!PhotoTaken && !_busy) StartCoroutine(TakePhoto(null, true));
        }

        /// <summary>
        /// Is the subject really in this picture? In front of the lens, inside the frame (minus a margin), close
        /// enough, and not hidden behind something (two of three rays to its body must reach it).
        /// </summary>
        public bool SubjectInShot(out string reason)
        {
            reason = "";
            if (Subject == null || previewCamera == null) { reason = "nothing to photograph"; return false; }
            Vector3 centre = SubjectCentre();
            Vector3 vp = previewCamera.WorldToViewportPoint(centre);
            if (vp.z <= 0.05f) { reason = "The little turtle isn't in front of the camera."; return false; }
            if (vp.z > maxSubjectDistance) { reason = "Too far away - get a little closer to the turtle."; return false; }
            if (vp.x < frameMargin || vp.x > 1f - frameMargin || vp.y < frameMargin || vp.y > 1f - frameMargin)
            { reason = "The little turtle isn't in the picture. Point the phone at her."; return false; }
            Vector3 eye = previewCamera.transform.position;
            Vector3[] probes = { centre, centre + Vector3.up * 0.03f, centre + Subject.forward * 0.04f };
            int seen = 0;
            foreach (var p in probes)
            {
                Vector3 d = p - eye;
                bool blocked = false;
                foreach (var h in Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(Subject) || h.collider.transform.IsChildOf(transform)) continue;
                    if (PlayerRig.Root != null && h.collider.transform.IsChildOf(PlayerRig.Root)) continue;
                    blocked = true;
                    break;
                }
                if (!blocked) seen++;
            }
            if (seen < 2) { reason = "Something is in the way - the turtle is hidden in this picture."; return false; }
            return true;
        }

        Vector3 SubjectCentre()
        {
            var r = Subject.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : Subject.position + Vector3.up * 0.03f;
        }

        IEnumerator TakePhoto(VRHand hand, bool forced)
        {
            _busy = true;
            Shots++;
            bool valid = forced;
            string reason = "";
            if (!forced) valid = SubjectInShot(out reason);
            // capture feedback for every shot: shutter, flash, a blink of the screen, a tap in the hand
            AudioOneShot.PlayAt(SameShoreAssets.I.Clip("flash_whine"), transform.position, 0.3f, 0.2f, 3f);
            yield return new WaitForSeconds(0.18f);
            AudioOneShot.PlayAt(SameShoreAssets.I.Clip("camera_shutter"), transform.position, 0.85f, 0.2f, 4f);
            if (hand != null) XRInput.Haptic(hand.hand, 0.45f, 0.06f);
            _blink = 1f;
            if (flash != null) StartCoroutine(Flash());
            // a soft flash for the human (much milder than what the hatchling will get)
            if (ScreenFader.Instance != null) ScreenFader.Instance.Flash(new Color(1f, 1f, 0.97f), 0.16f, 0.25f);
            if (previewCamera != null && _rt != null)
            {
                previewCamera.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = _rt;
                if (_photo == null) _photo = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
                _photo.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
                _photo.Apply();
                RenderTexture.active = prev;
                if (_screenMat != null) _screenMat.SetTexture("_BaseMap", _photo);
            }
            LastVerdict = valid ? "valid" : reason;
            if (valid)
            {
                PhotoTaken = true;
                if (BeachLog.I != null)
                {
                    Transform h = PlayerRig.Head;
                    BeachLog.I.PhotoTaken = true;
                    BeachLog.I.PhotoFlash = true;
                    BeachLog.I.PhotoFeet = h != null ? MeshKit.OnGround(h.position) : transform.position;
                    BeachLog.I.PhotoYaw = h != null ? h.eulerAngles.y : 0;
                    BeachLog.I.PhotoPhone = transform.position;
                    BeachLog.I.PhotoSubject = Subject != null ? Subject.position : transform.position + transform.forward;
                    BeachLog.I.Record(forced ? "photo taken (activity skipped)" : "photo of the hatchling taken with flash", transform.position);
                }
                Shot?.Invoke();
                Judged?.Invoke(true, "Got her. <i>What a perfect photo.</i>");
            }
            else
            {
                InvalidShots++;
                BeachLog.I?.Record("a photo without the turtle in it", transform.position);
                Judged?.Invoke(false, reason);
                // the frozen picture stays a moment, then the live preview comes back
                yield return new WaitForSeconds(1.2f);
            }
            _busy = false;
        }

        IEnumerator Flash()
        {
            flash.enabled = true;
            for (float t = 0; t < 0.22f; t += Time.deltaTime)
            {
                flash.intensity = 9f * (1f - t / 0.22f);
                yield return null;
            }
            flash.enabled = false;
        }

        void OnDestroy()
        {
            if (_rt != null) _rt.Release();
        }
    }
}
