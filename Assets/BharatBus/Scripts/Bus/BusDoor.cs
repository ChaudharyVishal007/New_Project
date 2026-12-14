using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Animates one or more door leaves between closed and open poses.
    /// For each leaf, record its local position/rotation when closed and when open
    /// (use the context menu "Capture closed pose" / "Capture open pose" on this component).
    /// </summary>
    public class BusDoor : MonoBehaviour
    {
        [Serializable]
        public class Leaf
        {
            public Transform t;
            public Vector3 closedPos, openPos;
            public Vector3 closedEuler, openEuler;
        }

        public Leaf[] leaves;
        public float openTime = 1.1f;
        public float maxOpenSpeedKmh = 2f;
        public AudioSource audioSource;
        public AudioClip openClip, closeClip;

        public bool IsOpenCommanded { get; private set; }
        public float OpenAmount { get; private set; }  // 0 closed .. 1 fully open
        public bool FullyOpen => OpenAmount > 0.97f;
        public event Action<bool> OnDoorChanged;

        BusController bus;

        void Start()
        {
            bus = GetComponent<BusController>();
            if (BusInput.I) BusInput.I.OnDoor += Toggle;
        }

        void OnDestroy() { if (BusInput.I) BusInput.I.OnDoor -= Toggle; }

        public void Toggle()
        {
            if (GameManager.I && GameManager.I.Paused) return;
            if (!IsOpenCommanded && bus && bus.SpeedKmh > maxOpenSpeedKmh)
            {
                GameManager.I?.Message("Stop the bus before opening the doors", MsgKind.Warn);
                return;
            }
            IsOpenCommanded = !IsOpenCommanded;
            if (audioSource) audioSource.PlayOneShot(IsOpenCommanded ? openClip : closeClip);
            OnDoorChanged?.Invoke(IsOpenCommanded);
        }

        void Update()
        {
            OpenAmount = Mathf.MoveTowards(OpenAmount, IsOpenCommanded ? 1f : 0f, Time.deltaTime / openTime);
            float k = Mathf.SmoothStep(0f, 1f, OpenAmount);
            foreach (var l in leaves)
            {
                if (!l.t) continue;
                l.t.localPosition = Vector3.Lerp(l.closedPos, l.openPos, k);
                l.t.localRotation = Quaternion.Euler(Vector3.Lerp(l.closedEuler, l.openEuler, k));
            }
            if (bus) bus.doorsOpen = OpenAmount > 0.02f;
        }

        [ContextMenu("Capture closed pose")]
        void CaptureClosed() { foreach (var l in leaves) if (l.t) { l.closedPos = l.t.localPosition; l.closedEuler = l.t.localEulerAngles; } }

        [ContextMenu("Capture open pose")]
        void CaptureOpen() { foreach (var l in leaves) if (l.t) { l.openPos = l.t.localPosition; l.openEuler = l.t.localEulerAngles; } }
    }
}
