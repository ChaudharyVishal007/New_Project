using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BharatBus.UI
{
    /// <summary>
    /// The vehicles showroom view (UI stage 3): while active it takes over the main camera and frames the real bus that is
    /// loaded in the scene, from preset views (front ¾, side, rear, cockpit) with drag-to-orbit and pinch/scroll zoom.
    /// Unscaled time (the game is paused in the garage). Exterior views stop short of obstacles like the chase camera, so
    /// a lamp post never cuts through the picture. On <see cref="End"/> the bus camera is restored exactly as it was.
    /// Visual only: it does not move the bus or change game state.
    /// </summary>
    public class ShowroomCamera : MonoBehaviour
    {
        public enum View { FrontQuarter, Side, Rear, Cockpit }
        public static ShowroomCamera I { get; private set; }

        public View Current { get; private set; } = View.FrontQuarter;
        public bool Active { get; private set; }
        /// <summary>Fraction of the screen width to shift the bus to the left (the info panel is on the right).</summary>
        public float frameShift = 0.17f;
        public float minDistance = 9f, maxDistance = 32f;

        Transform bus; Camera cam; BusCamera busCam; bool busCamWasEnabled; BusCamera.Mode modeBefore;
        float yaw, pitch = 8f, dist = 17f, yawGoal, pitchGoal = 8f, distGoal = 17f;
        Vector3 smoothPos; bool snap;
        static readonly Vector3 Centre = new Vector3(0f, 1.7f, 0f);
        Vector3 pivotLocal = Centre, pivotGoal = Centre; float nearest;

        /// <summary>Workshop: looks at one place on the bus (vehicle frame) from close by. SetView returns to the whole bus.</summary>
        public void Focus(Vector3 local, float yawDeg, float pitchDeg, float distance)
        {
            if (Current == View.Cockpit) SetView(View.FrontQuarter);
            pivotGoal = local; yawGoal = yawDeg; pitchGoal = pitchDeg; distGoal = distance; nearest = Mathf.Min(minDistance, distance * 0.6f);
        }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        /// <summary>Takes over the camera (no-op without a bus or camera).</summary>
        public void Begin()
        {
            var bc = FindFirstObjectByType<BusController>(); bus = bc ? bc.transform : null;
            cam = Camera.main; busCam = FindFirstObjectByType<BusCamera>();
            if (!bus || !cam) return;
            if (!Active) { busCamWasEnabled = busCam && busCam.enabled; modeBefore = busCam ? busCam.mode : BusCamera.Mode.Chase; }
            Active = true; snap = true;
            SetView(Current, true);
        }

        /// <summary>Gives the camera back to the bus camera, in the mode it had.</summary>
        public void End()
        {
            if (!Active) return;
            Active = false;
            if (busCam) { busCam.mode = modeBefore; busCam.enabled = busCamWasEnabled; }
        }

        public void SetView(View v, bool instant = false)
        {
            Current = v; pivotGoal = Centre; nearest = minDistance;
            if (!Active) return;
            if (v == View.Cockpit)
            {
                // the bus camera's own cabin view (driver's eyes, inner glass); it runs while paused
                if (busCam) { busCam.mode = BusCamera.Mode.Cabin; busCam.enabled = true; }
                return;
            }
            if (busCam && busCam.enabled)
            {
                // leave the cabin: one frame in chase mode puts the outside glass back, then the showroom drives the camera
                if (busCam.mode == BusCamera.Mode.Cabin) { busCam.mode = BusCamera.Mode.Chase; StartCoroutine(DisableNextFrame()); }
                else busCam.enabled = false;
            }
            // degrees from straight behind; + = left (door) side. Side shows the driver's (right) side: at the ISBT bay, where the
            // garage is usually opened, the platform canopy (no collider, so the obstacle check cannot see it) is on the left
            yawGoal = v == View.FrontQuarter ? 145f : v == View.Side ? -90f : 0f;
            pitchGoal = 8f; distGoal = v == View.Side ? 19f : 16f;
            if (instant || UiTheme.ReducedMotion) { yaw = yawGoal; pitch = pitchGoal; dist = distGoal; pivotLocal = pivotGoal; snap = true; }
        }

        IEnumerator DisableNextFrame() { yield return null; if (Active && Current != View.Cockpit && busCam) busCam.enabled = false; }

        /// <summary>Drag in screen pixels (orbit); ignored in the cockpit view.</summary>
        public void Drag(Vector2 delta)
        {
            if (!Active || Current == View.Cockpit) return;
            yawGoal -= delta.x * 0.25f; pitchGoal = Mathf.Clamp(pitchGoal - delta.y * 0.15f, -2f, 45f);
        }

        /// <summary>Zoom: positive = closer.</summary>
        public void Zoom(float amount)
        {
            if (!Active || Current == View.Cockpit) return;
            distGoal = Mathf.Clamp(distGoal * (1f - amount), nearest, maxDistance);
        }

        void LateUpdate()
        {
            if (!Active || !bus || !cam || Current == View.Cockpit) return;
            float dt = Time.unscaledDeltaTime, k = UiTheme.ReducedMotion ? 1f : 1f - Mathf.Exp(-8f * dt);
            yaw = Mathf.LerpAngle(yaw, yawGoal, k); pitch = Mathf.Lerp(pitch, pitchGoal, k); dist = Mathf.Lerp(dist, distGoal, k); pivotLocal = Vector3.Lerp(pivotLocal, pivotGoal, k);

            Vector3 fwd = Vector3.ProjectOnPlane(bus.forward, Vector3.up).normalized;
            Vector3 pivot = pivotLocal == Centre ? bus.position + Vector3.up * 1.7f : bus.TransformPoint(pivotLocal);
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * -fwd;                      // yaw 90 = the left (door) side
            dir = Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, dir)) * dir;   // positive pitch = camera above the bus
            Vector3 want = pivot + dir * dist;
            if (Physics.SphereCast(pivot, 0.5f, dir, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))   // every layer (roofs, poles); the bus is skipped as the cast starts inside it
                want = pivot + dir * Mathf.Max(nearest * 0.6f, hit.distance - 0.4f);
            smoothPos = snap ? want : Vector3.Lerp(smoothPos, want, k); snap = false;
            var look = Quaternion.LookRotation(pivot - smoothPos, Vector3.up);
            // shift the bus into the free part of the screen (the info panel covers the right)
            float halfW = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            look = look * Quaternion.Euler(0f, Mathf.Atan(halfW * frameShift * 2f) * Mathf.Rad2Deg, 0f);
            cam.transform.SetPositionAndRotation(smoothPos, look);
        }
    }

    /// <summary>The showroom's touch surface: drag orbits, pinch or the mouse wheel zooms.</summary>
    public class ShowroomInput : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public void OnDrag(PointerEventData e)
        {
            if (!ShowroomCamera.I) return;
            if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0); var b = Input.GetTouch(1);
                float now = (a.position - b.position).magnitude, before = (a.position - a.deltaPosition - (b.position - b.deltaPosition)).magnitude;
                ShowroomCamera.I.Zoom((now - before) / Mathf.Max(1f, Screen.height) * 2f);
                return;
            }
            ShowroomCamera.I.Drag(e.delta);
        }
        public void OnScroll(PointerEventData e) { if (ShowroomCamera.I) ShowroomCamera.I.Zoom(e.scrollDelta.y * 0.08f); }
    }
}
