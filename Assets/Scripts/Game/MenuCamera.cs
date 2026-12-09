using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Slow cinematic orbit used behind menus and on map overview cameras.</summary>
    public class MenuCamera : MonoBehaviour
    {
        public Vector3 center = new Vector3(0f, 6f, 0f);
        public float radius = 55f;
        /// <summary>Second radius (along Z) for an elliptical path; 0 = circle.</summary>
        public float radiusZ;
        public float height = 22f;
        public float speed = 4f;
        float angle;

        void Awake() => ToonPost.Attach(GetComponent<Camera>(), true);

        void Start() => angle = Random.Range(0f, 360f);

        void LateUpdate()
        {
            angle += speed * Time.deltaTime;
            float a = angle * Mathf.Deg2Rad, rz = radiusZ > 0f ? radiusZ : radius;
            Vector3 offset = new Vector3(-radius * Mathf.Sin(a), height, -rz * Mathf.Cos(a));
            transform.position = center + offset;
            transform.LookAt(center);
        }
    }
}
