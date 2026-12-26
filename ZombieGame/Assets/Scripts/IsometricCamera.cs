using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 斜め上から見下ろすカメラ。プレイヤーを追いかけ、ホイールでズームする。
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

            focus = Vector3.SmoothDamp(focus, PlayerFocus(), ref focusVelocity, followTime);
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
    }
}
