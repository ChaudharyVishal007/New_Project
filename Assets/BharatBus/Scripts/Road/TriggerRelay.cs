using UnityEngine;
using UnityEngine.Events;

namespace BharatBus
{
    /// <summary>Forwards trigger events from a child collider to any script (set up in the Inspector).</summary>
    [RequireComponent(typeof(Collider))]
    public class TriggerRelay : MonoBehaviour
    {
        [System.Serializable] public class ColliderEvent : UnityEvent<Collider> { }
        public ColliderEvent onEnter = new ColliderEvent();
        public ColliderEvent onExit = new ColliderEvent();

        void Reset() { GetComponent<Collider>().isTrigger = true; }
        void OnTriggerEnter(Collider other) => onEnter.Invoke(other);
        void OnTriggerExit(Collider other) => onExit.Invoke(other);
    }
}
