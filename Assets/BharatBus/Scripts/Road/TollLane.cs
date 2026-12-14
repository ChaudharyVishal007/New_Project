using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// One FASTag lane of a toll plaza (Kangra has toll barriers on the main highways).
    ///  - approachZone (trigger, ~40 m before the barrier): any vehicle inside lifts the barrier,
    ///    but the player bus only gets it lifted below maxReadSpeedKmh.
    ///  - payLine (trigger at the barrier): charges the fee, or fines the player if the barrier was down.
    /// </summary>
    public class TollLane : MonoBehaviour
    {
        public Transform barrierPivot;
        public Vector3 closedEuler = Vector3.zero;
        public Vector3 openEuler = new Vector3(0, 0, 80);
        public Collider barrierCollider;
        public TriggerRelay approachZone, payLine;
        public int fee = 135;
        public int fine = 500;
        public float maxReadSpeedKmh = 40f;
        public AudioSource beep;

        readonly HashSet<Collider> inZone = new HashSet<Collider>();
        float lift, brokenT;
        BusController playerInZone;

        void Start()
        {
            approachZone.onEnter.AddListener(c => { inZone.Add(c); var b = c.GetComponentInParent<BusController>(); if (b) playerInZone = b; });
            approachZone.onExit.AddListener(c => { inZone.Remove(c); if (c.GetComponentInParent<BusController>()) playerInZone = null; });
            payLine.onEnter.AddListener(OnPay);
        }

        bool Wants()
        {
            if (brokenT > 0) return true;
            inZone.RemoveWhere(c => c == null);
            foreach (var c in inZone)
            {
                if (c.GetComponentInParent<TrafficVehicle>()) return true;
            }
            return playerInZone && playerInZone.SpeedKmh < maxReadSpeedKmh;
        }

        void Update()
        {
            brokenT -= Time.deltaTime;
            lift = Mathf.MoveTowards(lift, Wants() ? 1f : 0f, Time.deltaTime * (Wants() ? 1.4f : 0.8f));
            if (barrierPivot) barrierPivot.localRotation = Quaternion.Euler(Vector3.Lerp(closedEuler, openEuler, Mathf.SmoothStep(0, 1, lift)));
            if (barrierCollider) barrierCollider.enabled = lift < 0.3f && brokenT <= 0;
        }

        void OnPay(Collider c)
        {
            var bus = c.GetComponentInParent<BusController>();
            if (!bus || GameManager.I == null) return;
            if (bus.ForwardSpeed < 0) return; // reversing through
            if (lift < 0.55f)
            {
                brokenT = 15f;
                GameManager.I.AddMoney(-fine, "toll");
                GameManager.I.damage = Mathf.Min(100, GameManager.I.damage + 4);
                GameManager.I.Message($"You broke the toll barrier! Fine {Compat.INR(fine)}", MsgKind.Bad);
            }
            else
            {
                GameManager.I.AddMoney(-fee, "toll");
                GameManager.I.Message($"FASTag: toll {Compat.INR(fee)} paid", MsgKind.Good);
                if (beep) beep.Play();
            }
        }
    }
}
