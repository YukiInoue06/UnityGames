using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 斜め上から見下ろすカメラ。プレイヤーを追いかけ、ホイールでズームし、
    /// 構えている間はカーソルの方向に視界をずらして遠くを見る。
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
        [Tooltip("構えたときに視界をずらす量。1でカーソルの位置が画面の中心に来る")]
        [SerializeField, Range(0f, 0.9f)] private float aimLookAhead = 0.4f;

        [Header("ズーム (画面の縦半分に映る長さ・m)")]
        [SerializeField] private float minZoom = 3f;
        [SerializeField] private float maxZoom = 10f;
        [SerializeField] private float zoomStep = 1f;
        [SerializeField] private float zoomTime = 0.1f;

        private Camera cam;
        private Vector3 focus;
        private Vector3 focusVelocity;
        private float targetZoom;
        private float zoomVelocity;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            targetZoom = cam.orthographicSize;
            focus = PlayerFocus();
            Place();
        }

        // プレイヤーが動き終わった後の位置を追うため、LateUpdateで動かす
        private void LateUpdate()
        {
            targetZoom = Mathf.Clamp(targetZoom - GameInput.Zoom * zoomStep, minZoom, maxZoom);
            cam.orthographicSize = Mathf.SmoothDamp(
                cam.orthographicSize, targetZoom, ref zoomVelocity, zoomTime);

            Vector3 goal = PlayerFocus();
            if (player.IsAiming) goal += AimOffset();
            focus = Vector3.SmoothDamp(focus, goal, ref focusVelocity, followTime);
            Place();
        }

        private Vector3 PlayerFocus()
        {
            return player.transform.position + Vector3.up * focusHeight;
        }

        private void Place()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }

        // スティックは、倒した分だけ画面の短い辺の端に向かって視界をずらす。
        // カーソルの地面上の位置から求めると、カメラが動くたびに行き先も動いてしまう。
        // そのため、画面の中心からどれだけ離れているかだけを使う。
        private Vector3 AimOffset()
        {
            Vector2 pointer = GameInput.PointerPosition;
            if (GameInput.AimStick != Vector2.zero)
            {
                Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
                pointer = center + GameInput.AimStick * Mathf.Min(center.x, center.y);
            }

            float x = Mathf.Clamp(pointer.x / Screen.width * 2f - 1f, -1f, 1f);
            float y = Mathf.Clamp(pointer.y / Screen.height * 2f - 1f, -1f, 1f);

            float halfWidth = cam.orthographicSize * cam.aspect;
            float halfDepth = cam.orthographicSize / Mathf.Sin(pitch * Mathf.Deg2Rad);
            Vector3 offset = new Vector3(x * halfWidth, 0f, y * halfDepth) * aimLookAhead;
            return Quaternion.Euler(0f, yaw, 0f) * offset;
        }
    }
}
