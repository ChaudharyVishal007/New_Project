using UnityEngine;
using UnityEngine.EventSystems;

namespace BharatBus
{
    /// <summary>
    /// Chase, Cabin (driver's seat — on the RIGHT in Indian buses), Orbit, and Door cameras.
    /// Drag with mouse or one finger (outside UI) to look around. Chase/Orbit avoid clipping
    /// through hills and buildings with a sphere cast.
    /// </summary>
    public class BusCamera : MonoBehaviour
    {
        public enum Mode { Chase, Cabin, Orbit, Door }

        public Transform bus;
        public Transform cabinAnchor;   // child of the bus at the driver's eyes
        public Transform doorAnchor;    // optional: looking at the front door from outside
        public Mode mode = Mode.Chase;

        [Header("Chase")]
        public float distance = 15f, height = 5f, lookAhead = 3f, follow = 5f;
        [Header("Orbit")]
        public float orbitDistance = 24f, orbitHeight = 8f;
        [Header("Look")]
        public float dragSensitivity = 0.25f;
        public LayerMask obstacleMask = 1;
        [Header("Cabin head motion (B3, visual only — no effect on physics)")]
        [Tooltip("0 = rigid (pre-B3). 1 = default: the driver's head leans slightly against acceleration, braking, cornering and bumps.")]
        [Range(0f, 2f)] public float cabinHeadMotion = 1f;
        [Tooltip("Head displacement per m/s² of bus acceleration (metres).")]
        public float headOffsetPerAccel = 0.006f;
        [Tooltip("Head tilt per m/s² (degrees).")]
        public float headTiltPerAccel = 0.12f;
        [Tooltip("Hard limit on head displacement so the camera never reaches the dashboard, wheel or pillars (metres).")]
        public float headMaxOffset = 0.035f;
        public float headMaxTilt = 1.2f;
        [Tooltip("Head spring frequency (Hz): high enough that the view never lags, low enough to filter physics noise.")]
        public float headFrequency = 2.2f;

        [Header("Glass (set by Bharat Bus > Graphics > Apply Graphics Foundation)")]
        [Tooltip("Outside views use reflective single-sided glass; the cabin view swaps in inner glass without sky reflections.")]
        public Material glassOutside, glassInside, windscreenOutside, windscreenInside;

        Camera cam;
        BusController busCtl;
        Vector3 headPos, headVel;        // bus-local head offset (m) and its rate
        /// <summary>Current cabin head offset in bus space (m), as applied this frame; zero outside the cabin view.</summary>
        public Vector3 HeadOffset => headPos;
        Renderer[] glassRenderers;
        Mode glassMode = (Mode)(-1);
        float yawOffset, pitchOffset;
        Vector3 smoothPos;
        bool dragging;
        Vector2 lastPointer;

        void Start()
        {
            cam = GetComponent<Camera>();
            if (BusInput.I) BusInput.I.OnCamera += Next;
            if (bus) smoothPos = bus.position - bus.forward * distance + Vector3.up * height;
            FloatingOrigin.OnShift += Shift;
            if (bus && glassOutside)
                glassRenderers = System.Array.FindAll(bus.GetComponentsInChildren<Renderer>(true), r =>
                    System.Array.Exists(r.sharedMaterials, m => m == glassOutside || m == windscreenOutside));
            UpdateGlass();
        }

        /// <summary>Swap bus glass between the outside (reflective) and cabin (inner, no reflection) materials.</summary>
        void UpdateGlass()
        {
            if (Mods.VehicleHost.I) Mods.VehicleHost.I.SetDriverView(mode == Mode.Cabin);
            if (glassMode == mode || glassRenderers == null || !glassInside || !windscreenInside) return;
            glassMode = mode;
            bool inside = mode == Mode.Cabin;
            foreach (var r in glassRenderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == glassOutside || mats[i] == glassInside) mats[i] = inside ? glassInside : glassOutside;
                    else if (mats[i] == windscreenOutside || mats[i] == windscreenInside) mats[i] = inside ? windscreenInside : windscreenOutside;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Driver's head as a damped spring driven by the bus's own acceleration (BusController.LocalAccel, which the
        /// physics already computes): braking moves it forward, accelerating back, cornering to the outside, bumps
        /// up/down. Critically damped, clamped, no allocation; disabled with cabinHeadMotion = 0.
        /// </summary>
        void UpdateHead(float dt)
        {
            if (cabinHeadMotion <= 0f || dt <= 0f) { headPos = headVel = Vector3.zero; return; }
            dt = Mathf.Min(dt, 0.05f);
            if (!busCtl) busCtl = bus.GetComponent<BusController>();
            if (!busCtl) return;
            Vector3 a = busCtl.LocalAccel;
            Vector3 target = -a * headOffsetPerAccel * cabinHeadMotion;
            target.y *= 0.5f;                                                 // vertical: seat cushion takes part of it
            target = Vector3.ClampMagnitude(target, headMaxOffset);
            float w = 2f * Mathf.PI * headFrequency;
            // semi-implicit critically damped spring (stable for any frame time)
            headVel += (w * w * (target - headPos) - 2f * w * headVel) * dt;
            headPos += headVel * dt;
            headPos = Vector3.ClampMagnitude(headPos, headMaxOffset);
        }

        void Shift(Vector3 d) => smoothPos -= d;
        void OnDestroy() { FloatingOrigin.OnShift -= Shift; if (BusInput.I) BusInput.I.OnCamera -= Next; }

        public void Next()
        {
            mode = (Mode)(((int)mode + 1) % (doorAnchor ? 4 : 3));
            yawOffset = pitchOffset = 0;
            if (cam) cam.nearClipPlane = mode == Mode.Cabin ? 0.08f : 0.3f;
            GameManager.I?.Message(mode == Mode.Cabin ? "Driver cabin view" : mode == Mode.Orbit ? "Orbit view — drag to look around" :
                                   mode == Mode.Door ? "Door camera" : "Chase camera", MsgKind.Info);
        }

        void HandleDrag()
        {
            Vector2 p; bool down;
            if (Input.touchCount > 0)
            {
                // use the first touch that is not on a UI control
                down = false; p = Vector2.zero;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (EventSystem.current && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
                    p = t.position; down = t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
                    if (t.phase == TouchPhase.Began) { dragging = true; lastPointer = p; }
                    break;
                }
            }
            else
            {
                p = Input.mousePosition; down = Input.GetMouseButton(0);
                if (Input.GetMouseButtonDown(0) && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject())) { dragging = true; lastPointer = p; }
            }
            if (!down) dragging = false;
            if (dragging)
            {
                Vector2 d = p - lastPointer; lastPointer = p;
                yawOffset += d.x * dragSensitivity;
                pitchOffset = Mathf.Clamp(pitchOffset - d.y * dragSensitivity * 0.6f, -30f, 40f);
            }
            else if (mode != Mode.Orbit)
            {
                yawOffset = Mathf.Lerp(yawOffset, 0f, Time.deltaTime * 1.5f);
                pitchOffset = Mathf.Lerp(pitchOffset, 0f, Time.deltaTime * 1.5f);
            }
        }

        void LateUpdate()
        {
            if (!bus) return;
            UpdateGlass();
            HandleDrag();
            float dt = Time.deltaTime;

            if (mode == Mode.Cabin && cabinAnchor)
            {
                UpdateHead(dt);
                transform.position = cabinAnchor.position + bus.TransformDirection(headPos);
                // head tilts with the displacement: pitch forward under braking, roll toward the outside of a turn
                float k = headOffsetPerAccel > 1e-6f ? headTiltPerAccel / headOffsetPerAccel : 0f;
                float pitch = Mathf.Clamp(headPos.z * k, -headMaxTilt, headMaxTilt), roll = Mathf.Clamp(-headPos.x * k, -headMaxTilt, headMaxTilt);
                transform.rotation = cabinAnchor.rotation * Quaternion.Euler(pitchOffset + pitch, yawOffset, roll);
                return;
            }
            headPos = headVel = Vector3.zero;
            if (mode == Mode.Door && doorAnchor)
            {
                transform.SetPositionAndRotation(doorAnchor.position, doorAnchor.rotation);
                return;
            }

            float dist = mode == Mode.Orbit ? orbitDistance : distance;
            float h = mode == Mode.Orbit ? orbitHeight : height;
            Vector3 flatFwd = Vector3.ProjectOnPlane(bus.forward, Vector3.up).normalized;
            Quaternion yaw = Quaternion.AngleAxis(yawOffset, Vector3.up);
            Vector3 back = yaw * -flatFwd;
            Vector3 pivot = bus.position + Vector3.up * 2.2f;
            Vector3 want = pivot + back * dist + Vector3.up * (h - 2.2f + pitchOffset * 0.3f);

            smoothPos = Vector3.Lerp(smoothPos, want, 1f - Mathf.Exp(-follow * dt));
            Vector3 dir = smoothPos - pivot;
            if (Physics.SphereCast(pivot, 0.4f, dir.normalized, out RaycastHit hit, dir.magnitude, obstacleMask, QueryTriggerInteraction.Ignore))
                transform.position = pivot + dir.normalized * Mathf.Max(2f, hit.distance - 0.3f);
            else
                transform.position = smoothPos;

            transform.LookAt(bus.position + flatFwd * lookAhead + Vector3.up * 2f);
        }
    }
}
