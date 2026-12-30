using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>体力がなくなったら、殴られた向きへ倒れ、そのまま地面に残る。手に持っていた物は落とす。</summary>
    [RequireComponent(typeof(Health), typeof(BodyAnimator))]
    public class DeathFall : MonoBehaviour
    {
        // 膝の高さで調べる。これより低い物の上には、倒れ込んでもよい
        private const float KneeHeight = 0.5f;

        [SerializeField] private BodyAnimator body;
        [Tooltip("倒れたときに落とす物。なければ空")]
        [SerializeField] private Transform weapon;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void Update()
        {
            if (!health.IsDead) return;
            enabled = false;

            // 当たり判定は立った姿勢のものなので、残しておくと見えない柱になってしまう
            GetComponent<Collider>().enabled = false;
            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;

            body.Die(ChooseFall());
            if (TryGetComponent(out WeaponSwitch weapons)) weapon = weapons.Held;
            if (weapon != null) Drop(weapon);
        }

        // 走っていた勢いや、殴られた向きに合う倒れ方を選ぶ。壁にめり込みそうなら、ほかの向きにする
        private string ChooseFall()
        {
            Vector3 push = health.LastAttacker != null
                ? health.LastAttacker.OffsetTo(health).normalized
                : transform.forward;
            float forward = Vector3.Dot(push, transform.forward);
            float right = Vector3.Dot(push, transform.right);
            bool running = Vector3.Dot(body.Velocity, transform.forward) > 1.8f;

            if (running && forward > -0.5f && HasRoom(transform.forward, 2.4f)) return "DeathRun";
            if (forward > 0.6f && HasRoom(transform.forward, 1.2f)) return "DeathForward";
            if (forward < -0.6f && HasRoom(-transform.forward, 1.3f)) return "DeathBack";
            if (right > 0f && HasRoom(transform.right, 0.9f)) return "DeathRight";
            if (HasRoom(-transform.right, 0.9f)) return "DeathLeft";
            return "DeathForward";
        }

        private bool HasRoom(Vector3 direction, float distance)
        {
            return !Physics.Raycast(transform.position + Vector3.up * KneeHeight, direction, distance);
        }

        private void Drop(Transform item)
        {
            item.SetParent(null);
            Bounds bounds = item.GetComponent<MeshFilter>().sharedMesh.bounds;
            BoxCollider shape = item.gameObject.AddComponent<BoxCollider>();
            shape.center = bounds.center;
            shape.size = bounds.size;
            shape.excludeLayers = 1 << gameObject.layer; // 人の足に引っかからないようにする
            Rigidbody mass = item.gameObject.AddComponent<Rigidbody>();
            mass.linearVelocity = body.Velocity * 0.6f + Vector3.up;
            mass.angularVelocity = Random.insideUnitSphere * 6f;
            // 細長いので、軸のまわりに速く回ると、コマのように斜めに立ったまま倒れなくなる
            mass.maxAngularVelocity = 7f;
            mass.angularDamping = 1.5f;

            // 地面に落ち着いたら、ただの置き物にする
            Destroy(mass, 3f);
            Destroy(shape, 3f);
        }
    }
}
