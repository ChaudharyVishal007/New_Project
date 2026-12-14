using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Orthographic top-down camera that renders into a RenderTexture shown by a RawImage in the HUD.
    /// Put road meshes on a "Minimap" layer (bright colours) and set this camera's culling mask to it
    /// plus terrain, so the map stays readable.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MinimapCamera : MonoBehaviour
    {
        public Transform target;
        public float height = 300f;
        public float size = 220f;
        public bool rotateWithBus = true;

        void Start()
        {
            var c = GetComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = size;
            gameObject.SetActive(SaveData.Current.showMinimap);
        }

        void LateUpdate()
        {
            if (!target) return;
            transform.position = target.position + Vector3.up * height;
            float yaw = rotateWithBus ? target.eulerAngles.y : 0f;
            transform.rotation = Quaternion.Euler(90f, yaw, 0f);
        }
    }
}
