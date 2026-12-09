using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Gives a rigidbody (bodies, debris) the map's gravity instead of Unity's.</summary>
    public class GravityBody : MonoBehaviour
    {
        Rigidbody rb;

        void Start()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null || LapsoTemporalMap.Instance == null) { Destroy(this); return; }
            rb.useGravity = false;
        }

        void FixedUpdate()
        {
            if (rb != null) rb.AddForce(Gravity.At(rb.worldCenterOfMass), ForceMode.Acceleration);
        }
    }
}
