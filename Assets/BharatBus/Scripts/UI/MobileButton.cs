using UnityEngine;
using UnityEngine.EventSystems;

namespace BharatBus
{
    /// <summary>
    /// Hold-type on-screen control (pedals, steer arrows, horn). Add to a UI Image.
    /// Multi-touch works: each button tracks its own pointer.
    /// </summary>
    public class MobileButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public enum Action { SteerLeft, SteerRight, Accelerate, Brake, Handbrake, Horn, AirHorn }   // AirHorn appended (brief 4): scene values are by index
        public Action action;
        public float pressedScale = 0.92f;

        bool held;

        public void OnPointerDown(PointerEventData e) => Set(true);
        public void OnPointerUp(PointerEventData e) => Set(false);
        public void OnPointerExit(PointerEventData e) { if (held) Set(false); }
        void OnDisable() { if (held) Set(false); }

        void Set(bool on)
        {
            held = on;
            transform.localScale = Vector3.one * (on ? pressedScale : 1f);
            var i = BusInput.I;
            if (!i) return;
            switch (action)
            {
                case Action.SteerLeft: i.mLeft = on; break;
                case Action.SteerRight: i.mRight = on; break;
                case Action.Accelerate: i.mAccel = on; break;
                case Action.Brake: i.mBrake = on; break;
                case Action.Handbrake: i.mHandbrake = on; break;
                case Action.Horn: if (on) i.HornDown(); else i.HornUp(); break;
                case Action.AirHorn: if (on) i.AirHornDown(); else i.AirHornUp(); break;
            }
        }
    }
}
