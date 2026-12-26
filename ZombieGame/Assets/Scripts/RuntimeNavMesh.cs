using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 自分の子にあるコライダーから、ゾンビが歩ける範囲 (NavMesh) をゲーム開始時に作る。
    /// 壁や木箱を動かしても、焼き直さずにそのまま反映される。
    /// </summary>
    public class RuntimeNavMesh : MonoBehaviour
    {
        // ゾンビはStartでNavMeshに乗るので、それより前のAwakeで作っておく
        private void Awake()
        {
            NavMeshSurface surface = gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }
    }
}
