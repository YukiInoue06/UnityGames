using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 斜め上から見下ろすカメラ。プレイヤーを追いかけ、ホイールでズームする。タイトルとロビーでは、プレイヤーに寄る。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCamera : MonoBehaviour
    {
        [SerializeField] private PlayerController player;

        [Header("角度と位置")]
        [Tooltip("見下ろす角度 (度)。90で真上、小さいほど横から見る")]
        [SerializeField, Range(20f, 90f)] private float pitch = 40f;
        [Tooltip("水平方向の向き (度)")]
        [SerializeField] private float yaw = 45f;
        [Tooltip("プレイヤーからの距離。平行投影なので、見える大きさは変わらない")]
        [SerializeField] private float distance = 25f;
        [Tooltip("足元から、画面の中心に置く点までの高さ")]
        [SerializeField] private float focusHeight = 0.9f;

        [Header("追いかけ方")]
        [Tooltip("追いつくまでのおおよその時間 (秒)。大きいほどゆったり動く")]
        [SerializeField] private float followTime = 0.15f;

        [Header("ズーム (画面の縦半分に映る長さ・m)")]
        [SerializeField] private float minZoom = 3f;
        [SerializeField] private float maxZoom = 10f;
        [SerializeField] private float zoomStep = 1f;
        [SerializeField] private float zoomTime = 0.1f;

        [Header("タイトルとロビーでの見え方")]
        [SerializeField] private float closeZoom = 1.4f;
        [SerializeField, Range(10f, 90f)] private float closePitch = 17f;
        [Tooltip("プレイヤーを、画面のまん中からどれだけ右に映すか。1で右の端")]
        [SerializeField, Range(-1f, 1f)] private float closeSide = 0.45f;

        private Transform subject; // 今映している者

        /// <summary>プレイヤーに寄っている度合い。0ならいつもの見え方、1ならロビーの見え方。</summary>
        public float Closeness { get; set; }

        private Camera cam;
        private Vector3 focus;
        private Vector3 focusVelocity;
        private float zoom;
        private float targetZoom;
        private float zoomVelocity;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            zoom = targetZoom = cam.orthographicSize;
            Watch(player.transform);
        }

        /// <summary>映す者を変える。そこまで動いていかずに、すぐに切り替える。</summary>
        public void Watch(Transform someone)
        {
            subject = someone;
            focus = Focus();
            focusVelocity = Vector3.zero;
            Place();
        }

        // プレイヤーが動き終わった後の位置を追うため、LateUpdateで動かす
        private void LateUpdate()
        {
            if (Closeness <= 0f) targetZoom = Mathf.Clamp(targetZoom - GameInput.Zoom * zoomStep, minZoom, maxZoom);
            zoom = Mathf.SmoothDamp(zoom, targetZoom, ref zoomVelocity, zoomTime);
            cam.orthographicSize = Mathf.Lerp(zoom, closeZoom, Closeness);

            focus = Vector3.SmoothDamp(focus, Focus(), ref focusVelocity, followTime);
            Place();
        }

        private Vector3 Focus()
        {
            return subject.position + Vector3.up * focusHeight;
        }

        private void Place()
        {
            Quaternion rotation = Quaternion.Euler(Mathf.Lerp(pitch, closePitch, Closeness), yaw, 0f);
            float side = cam.orthographicSize * cam.aspect * closeSide * Closeness;
            Vector3 offset = rotation * new Vector3(-side, 0f, -distance);
            transform.SetPositionAndRotation(focus + offset, rotation);
        }
    }
}
