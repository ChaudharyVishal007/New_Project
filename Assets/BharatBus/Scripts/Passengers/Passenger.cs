using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// A passenger character. P3-01: the procedural figures (PersonFigure, no clips) are driven while walking and
    /// standing; an Animator, if present, still gets a float "Speed" (0 idle, 1.4 walking).
    /// </summary>
    public class Passenger : MonoBehaviour
    {
        public float walkSpeed = 1.4f;
        public Animator animator;
        public PersonFigure figure;
        static readonly int SpeedId = Animator.StringToHash("Speed");

        Transform followTarget;
        Vector3 target;
        Action onArrive;
        bool walking;

        void Awake() { if (!animator) animator = GetComponentInChildren<Animator>(); if (!figure) figure = GetComponent<PersonFigure>(); }

        public void WalkTo(Vector3 worldTarget, Action arrived)
        {
            followTarget = null;
            target = worldTarget; onArrive = arrived; walking = true;
        }

        /// <summary>Walk to a moving point (the bus door).</summary>
        public void WalkTo(Transform t, Action arrived)
        {
            followTarget = t; onArrive = arrived; walking = true;
        }

        void Update()
        {
            if (!walking) { if (animator) animator.SetFloat(SpeedId, 0f); if (figure) figure.Tick(0f, Time.deltaTime); return; }
            Vector3 goal = followTarget ? followTarget.position : target;
            Vector3 to = goal - transform.position; to.y = 0;
            if (to.magnitude < 0.25f)
            {
                walking = false;
                onArrive?.Invoke();
                return;
            }
            Vector3 step = to.normalized * walkSpeed * Time.deltaTime;
            transform.position += step;
            if (Physics.Raycast(transform.position + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                transform.position = new Vector3(transform.position.x, hit.point.y, transform.position.z);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 8f);
            if (animator) animator.SetFloat(SpeedId, walkSpeed);
            if (figure) figure.Tick(walkSpeed, Time.deltaTime);
        }
    }
}
