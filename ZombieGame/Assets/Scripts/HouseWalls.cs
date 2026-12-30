using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 町にある家の壁。壁の当たり判定をまとめた「House」に付ける。
    /// 南と西の壁や部屋の仕切りは、中が見えるように低く切って描いてあるが、本当は高い壁なので、銃の弾は上を越えられない。
    /// </summary>
    public class HouseWalls : MonoBehaviour
    {
        // 低い壁にも当たる高さ (m)
        private const float LowHeight = 0.45f;

        private static HouseWalls current;

        private Bounds[] walls;

        private void Awake()
        {
            BoxCollider[] boxes = GetComponentsInChildren<BoxCollider>();
            walls = new Bounds[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
                walls[i] = new Bounds(boxes[i].transform.position + boxes[i].center, boxes[i].size);
        }

        private void OnEnable()
        {
            current = this;
        }

        private void OnDisable()
        {
            if (current == this) current = null;
        }

        /// <summary>positionからdirectionへ、壁にぶつからずに進める距離。長くてもdistanceまで。</summary>
        public static float FreeDistance(Vector3 position, Vector3 direction, float distance)
        {
            if (current == null) return distance;

            Ray ray = new Ray(new Vector3(position.x, LowHeight, position.z), direction);
            for (int i = 0; i < current.walls.Length; i++)
            {
                if (current.walls[i].IntersectRay(ray, out float hit) && hit < distance) distance = Mathf.Max(hit, 0f);
            }

            return distance;
        }
    }
}
