using UnityEngine;

namespace BharatBus
{
    /// <summary>Small helpers so the kit compiles on Unity 2022.3 LTS and Unity 6.</summary>
    public static class Compat
    {
        public static Vector3 Vel(this Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        public static void SetVel(this Rigidbody rb, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }

        /// <summary>Indian number format: 1,23,456</summary>
        public static string INR(int amount)
        {
            bool neg = amount < 0;
            string s = Mathf.Abs(amount).ToString();
            if (s.Length > 3)
            {
                string last3 = s.Substring(s.Length - 3);
                string rest = s.Substring(0, s.Length - 3);
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < rest.Length; i++)
                {
                    if (i > 0 && (rest.Length - i) % 2 == 0) sb.Append(',');
                    sb.Append(rest[i]);
                }
                s = sb + "," + last3;
            }
            return (neg ? "-" : "") + "₹" + s;
        }
    }
}
