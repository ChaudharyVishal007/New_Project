using UnityEngine;
using UnityEngine.EventSystems;

namespace BharatBus
{
    /// <summary>
    /// On-screen steering wheel (Bus Simulator Indonesia style): drag in a circle to turn,
    /// springs back to centre when released. Add to a round UI Image of a steering wheel.
    /// </summary>
    public class SteeringWheelUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public float maxAngle = 450f;          // degrees of wheel rotation for full lock
        public float returnSpeed = 600f;

        RectTransform rt;
        float angle, lastPointerAngle;
        bool held;

        void Awake() { rt = (RectTransform)transform; }

        float PointerAngle(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 local);
            return Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;
        }

        public void OnPointerDown(PointerEventData e) { held = true; lastPointerAngle = PointerAngle(e); }

        public void OnDrag(PointerEventData e)
        {
            float a = PointerAngle(e);
            angle = Mathf.Clamp(angle + Mathf.DeltaAngle(lastPointerAngle, a), -maxAngle, maxAngle);
            lastPointerAngle = a;
        }

        public void OnPointerUp(PointerEventData e) { held = false; }

        void Update()
        {
            if (!held) angle = Mathf.MoveTowards(angle, 0f, returnSpeed * Time.unscaledDeltaTime);
            rt.localEulerAngles = new Vector3(0, 0, -angle);
            if (BusInput.I) { BusInput.I.sliderActive = true; BusInput.I.mSteerSlider = angle / maxAngle; }
        }

        void OnDisable() { if (BusInput.I) BusInput.I.sliderActive = false; }
    }
}
