using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 吸い取った命やレベルアップの光、銃のねらいの線や火花、ゾンビが吐く緑の弾。光の粒を1つのメッシュにまとめて、カメラの方へ向けて描く。
    /// </summary>
    public class GlowEffect : MonoBehaviour
    {
        private const int Capacity = 256;
        // 粒の尾の長さを、何秒前の位置まで伸ばすかで決める
        private const float TailTime = 0.045f;

        private static readonly Color LifeColor = new Color(0.35f, 1f, 0.25f);
        private static readonly Color LevelColor = new Color(1f, 0.8f, 0.25f);
        // 大きな光は、体が白く飛ばないように弱くする (アルファが明るさになる)
        private static readonly Color SoftLifeColor = new Color(0.35f, 1f, 0.25f, 0.4f);
        private static readonly Color SoftLevelColor = new Color(1f, 0.7f, 0.2f, 0.32f);
        private static readonly Color AttackColor = new Color(1f, 0.2f, 0.06f);
        private static readonly Color SoftAttackColor = new Color(1f, 0.16f, 0.04f, 0.36f);
        private static readonly Color DefenseColor = new Color(0.25f, 0.6f, 1f);
        private static readonly Color SoftDefenseColor = new Color(0.12f, 0.45f, 1f, 0.36f);
        private static readonly Color AimColor = new Color(1f, 0.05f, 0.03f, 0.55f);
        private static readonly Color LockedAimColor = new Color(1f, 0.05f, 0.03f, 1f);
        private static readonly Color FireColor = new Color(1f, 0.7f, 0.3f);
        private static readonly Color BulletColor = new Color(1f, 0.85f, 0.5f);
        private static readonly Color SlimeColor = new Color(0.2f, 0.75f, 0.03f);
        private static readonly Color SlimeGlowColor = new Color(0.25f, 1f, 0.08f, 0.45f);

        private enum Motion
        {
            Pull,  // 曲線を描いて、相手の所へ吸い込まれる
            Fly,   // 飛び散って、ゆっくり止まる
            Swell, // その場でふくらむ
            Ring,  // 地面の上を輪になって広がる
            Still, // 1コマだけ描く。続けて見せるときは、毎フレーム足し直す。Goalがあれば、StartはGoalから見た位置
            Drop,  // 飛び散って、地面へ落ちる
            Beam   // StartからDriftの先まで届く、まっすぐな線
        }

        private struct Glow
        {
            public Motion Motion;
            public Vector3 Start;
            public Vector3 Drift;
            public Transform Goal;
            public float StartTime;
            public float Life;
            public float Size;
            public Color Color;
            public bool Solid; // 光ではなく、後ろを隠す丸い粒
        }

        [SerializeField] private Material material;

        private readonly List<Glow> glows = new List<Glow>();
        private readonly Vector3[] vertices = new Vector3[Capacity * 4];
        private readonly Vector3[] shapes = new Vector3[Capacity * 4]; // xy = 粒の中での位置、z = 光の粒なら0・輪なら1・線なら2・丸い粒なら3
        private readonly Color[] colors = new Color[Capacity * 4];
        private Mesh mesh;
        private Transform view;
        private float nextDripTime;
        private float nextSparkTime;

        private void Awake()
        {
            view = Camera.main.transform;
            int[] triangles = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int first = i * 4;
                triangles[i * 6] = first;
                triangles[i * 6 + 1] = triangles[i * 6 + 4] = first + 1;
                triangles[i * 6 + 2] = triangles[i * 6 + 3] = first + 2;
                triangles[i * 6 + 5] = first + 3;
            }

            mesh = new Mesh { name = "Glow" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
        }

        private void OnDestroy()
        {
            Destroy(mesh);
        }

        /// <summary>startから出た光が、goalへ吸い込まれる。</summary>
        public void Pull(Vector3 start, Transform goal)
        {
            Vector3 drift = Random.insideUnitSphere * 0.5f + Vector3.up * Random.Range(0.4f, 1f);
            Add(Motion.Pull, start, drift, goal, 0f, Random.Range(0.45f, 0.75f), Random.Range(0.035f, 0.075f), LifeColor);
        }

        /// <summary>吸い終わった体から、光が飛び散る。</summary>
        public void Burst(Vector3 center)
        {
            Add(Motion.Swell, center + Vector3.up * 0.2f, Vector3.zero, null, 0f, 0.35f, 0.9f, SoftLifeColor);
            for (int i = 0; i < 18; i++)
            {
                Vector3 drift = Random.insideUnitSphere * 1.6f;
                drift.y = Mathf.Abs(drift.y) + 0.5f;
                Add(Motion.Fly, center, drift, null, 0f, Random.Range(0.35f, 0.7f), Random.Range(0.03f, 0.06f), LifeColor);
            }
        }

        /// <summary>足元から輪が広がり、光の粒が体のまわりを立ちのぼる。</summary>
        public void LevelUp(Transform owner)
        {
            Vector3 feet = owner.position;
            for (int i = 0; i < 3; i++)
                Add(Motion.Ring, feet + Vector3.up * 0.06f, Vector3.zero, null, i * 0.16f, 0.8f, 2.0f - i * 0.4f, SoftLevelColor);
            Add(Motion.Swell, feet + Vector3.up, Vector3.zero, null, 0f, 0.6f, 1.3f, SoftLevelColor);
            for (int i = 0; i < 60; i++)
            {
                float angle = Random.Range(0f, 2f * Mathf.PI);
                Vector3 side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Add(Motion.Fly, feet + side * Random.Range(0.3f, 0.75f), side * 0.25f + Vector3.up * Random.Range(2.2f, 4.2f),
                    null, Random.Range(0f, 0.7f), Random.Range(0.5f, 0.9f), Random.Range(0.03f, 0.07f), LevelColor);
            }
        }

        // 拾う物の光の色。体力が戻る物は緑、経験値は金、攻撃力は赤、防御力は青。softは、大きな光に使う弱い色
        private static Color ColorOf(ItemKind kind, bool soft)
        {
            return kind switch
            {
                ItemKind.Tonic => soft ? SoftLifeColor : LifeColor,
                ItemKind.Brain => soft ? SoftLevelColor : LevelColor,
                ItemKind.Syringe => soft ? SoftAttackColor : AttackColor,
                _ => soft ? SoftDefenseColor : DefenseColor
            };
        }

        /// <summary>拾った物が光ってはじけ、光の粒が体のまわりを立ちのぼる。</summary>
        public void Collect(Transform owner, Vector3 item, ItemKind kind)
        {
            Color color = ColorOf(kind, false);
            Color soft = ColorOf(kind, true);
            Vector3 feet = owner.position;
            Add(Motion.Swell, item + Vector3.up * 0.4f, Vector3.zero, null, 0f, 0.35f, 0.9f, soft);
            Add(Motion.Ring, feet + Vector3.up * 0.06f, Vector3.zero, null, 0f, 0.5f, 1.2f, soft);
            for (int i = 0; i < 24; i++)
            {
                float angle = Random.Range(0f, 2f * Mathf.PI);
                Vector3 side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Add(Motion.Fly, feet + side * Random.Range(0.25f, 0.6f), side * 0.15f + Vector3.up * Random.Range(1.6f, 3.2f),
                    null, Random.Range(0f, 0.35f), Random.Range(0.4f, 0.7f), Random.Range(0.03f, 0.065f), color);
            }
        }

        /// <summary>拾った物で強くなっている間の、体を包む光と、立ちのぼる粒。毎フレーム呼ぶ。両方なら、2つの色が混ざる。</summary>
        public void Empower(Transform owner, bool attack, bool defense)
        {
            if (attack) Surround(owner, SoftAttackColor);
            if (defense) Surround(owner, SoftDefenseColor);
            if (Time.time < nextSparkTime) return;
            nextSparkTime = Time.time + 0.045f;
            float angle = Random.Range(0f, 2f * Mathf.PI);
            Vector3 side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Add(Motion.Fly, owner.position + side * Random.Range(0.25f, 0.5f) + Vector3.up * Random.Range(0f, 0.8f),
                Vector3.up * Random.Range(1.2f, 2.2f), null, 0f, Random.Range(0.4f, 0.7f), Random.Range(0.025f, 0.05f),
                attack && (!defense || Random.value < 0.5f) ? AttackColor : DefenseColor);
        }

        private void Surround(Transform owner, Color color)
        {
            color.a *= 0.8f + 0.2f * Mathf.Sin(Time.time * 7f);
            Add(Motion.Still, Vector3.up, Vector3.zero, owner, 0f, 0f, 1.25f, color);
        }

        /// <summary>体が進化したときの、全身から噴き出す緑の光。体の形が変わる瞬間を隠す。</summary>
        public void Evolve(Transform owner)
        {
            Vector3 feet = owner.position;
            Vector3 chest = feet + Vector3.up * 1.1f;
            for (int i = 0; i < 2; i++)
                Add(Motion.Ring, feet + Vector3.up * 0.07f, Vector3.zero, null, i * 0.12f, 0.7f, 3.4f - i * 0.9f, SoftLifeColor);
            Add(Motion.Swell, chest, Vector3.zero, null, 0f, 0.7f, 2.4f, SoftLifeColor);
            Add(Motion.Swell, chest, Vector3.zero, null, 0f, 0.3f, 1.5f, LifeColor);
            for (int i = 0; i < 50; i++)
            {
                Vector3 drift = Random.onUnitSphere * Random.Range(1.6f, 4.2f);
                drift.y = Mathf.Abs(drift.y);
                Add(Motion.Fly, chest + Random.insideUnitSphere * 0.4f, drift, null, Random.Range(0f, 0.15f), Random.Range(0.4f, 0.9f), Random.Range(0.03f, 0.08f), LifeColor);
            }
        }

        /// <summary>銃のねらいの線。ねらっている間、毎フレーム呼ぶ。向きが決まったら、太く明るくなる。</summary>
        public void Aim(Vector3 muzzle, Vector3 end, bool locked)
        {
            // 次のコマでまた引き直すので、すぐに消えてよい
            Add(Motion.Beam, muzzle, end - muzzle, null, 0f, 0.001f, locked ? 0.04f : 0.025f, locked ? LockedAimColor : AimColor);
        }

        /// <summary>銃口の火と、弾の通った線と、当たった所の火花。</summary>
        public void Shoot(Vector3 muzzle, Vector3 end)
        {
            Vector3 forward = (end - muzzle).normalized;
            Add(Motion.Beam, muzzle, end - muzzle, null, 0f, 0.14f, 0.05f, BulletColor);
            Add(Motion.Swell, muzzle + forward * 0.15f, Vector3.zero, null, 0f, 0.12f, 0.8f, FireColor);
            for (int i = 0; i < 16; i++)
            {
                bool atMuzzle = i < 8;
                Vector3 drift = Random.insideUnitSphere * 2f + forward * (atMuzzle ? 4f : -1.5f);
                Add(Motion.Fly, atMuzzle ? muzzle : end, drift, null, 0f, Random.Range(0.12f, 0.3f), Random.Range(0.02f, 0.045f), FireColor);
            }
        }

        /// <summary>吐く前に、口元に集まる緑の光。毎フレーム呼ぶ。mouthは頭から見た口の位置、strengthは0〜1で、大きいほど強い。</summary>
        public void Gather(Transform head, Vector3 mouth, float strength)
        {
            Color color = SlimeGlowColor;
            color.a *= strength;
            Add(Motion.Still, mouth, Vector3.zero, head, 0f, 0f, 0.15f + 0.35f * strength, color);
            Add(Motion.Still, mouth, Vector3.zero, head, 0f, 0f, 0.09f * strength, SlimeColor, true);
        }

        /// <summary>飛んでいる緑の弾。毎フレーム呼ぶ。しずくが尾を引く。</summary>
        public void Fly(Vector3 ball, Vector3 velocity, float size)
        {
            Add(Motion.Still, ball, Vector3.zero, null, 0f, 0f, size * 4f, SlimeGlowColor);
            Add(Motion.Still, ball, Vector3.zero, null, 0f, 0f, size, SlimeColor, true);
            if (Time.time < nextDripTime) return;
            nextDripTime = Time.time + 0.022f;
            Vector3 drift = velocity * Random.Range(0.25f, 0.5f) + Random.insideUnitSphere * 0.7f;
            Add(Motion.Drop, ball - velocity.normalized * size * 0.6f, drift, null, 0f, Random.Range(0.25f, 0.45f),
                size * Random.Range(0.25f, 0.5f), SlimeColor, true);
        }

        /// <summary>緑の弾が、何かにぶつかってはじける。</summary>
        public void Splash(Vector3 center, Vector3 velocity)
        {
            Add(Motion.Swell, center, Vector3.zero, null, 0f, 0.3f, 1.1f, SlimeGlowColor);
            Vector3 back = -0.15f * velocity;
            for (int i = 0; i < 26; i++)
            {
                Vector3 drift = back + Random.insideUnitSphere * 2.8f;
                drift.y = Mathf.Abs(drift.y) + 0.6f;
                Add(Motion.Drop, center, drift, null, 0f, Random.Range(0.35f, 0.7f), Random.Range(0.025f, 0.08f), SlimeColor, true);
            }
        }

        private void Add(
            Motion motion, Vector3 start, Vector3 drift, Transform goal, float delay, float life, float size, Color color,
            bool solid = false)
        {
            if (glows.Count >= Capacity) return;
            glows.Add(new Glow
            {
                Motion = motion, Start = start, Drift = drift, Goal = goal,
                StartTime = Time.time + delay, Life = life, Size = size, Color = color, Solid = solid
            });
        }

        private void LateUpdate()
        {
            glows.RemoveAll(glow => Time.time > glow.StartTime + glow.Life);
            if (glows.Count == 0) return;

            for (int i = 0; i < Capacity; i++)
            {
                if (i < glows.Count && Time.time >= glows[i].StartTime) Place(i, glows[i]);
                else for (int k = 0; k < 4; k++) vertices[i * 4 + k] = Vector3.zero; // 大きさ0なら描かれない
            }

            mesh.vertices = vertices;
            mesh.SetUVs(0, shapes);
            mesh.colors = colors;
            mesh.bounds = new Bounds(transform.position, Vector3.one * 40f); // 銃の線は遠くまで届く
            Graphics.RenderMesh(new RenderParams(material), mesh, 0, Matrix4x4.identity);
        }

        private void Place(int index, Glow glow)
        {
            float age = Time.time - glow.StartTime;
            float t = glow.Life > 0f ? age / glow.Life : 0f;
            Vector3 center = PositionAt(glow, age);
            Vector3 along;
            Vector3 across;
            if (glow.Motion == Motion.Ring)
            {
                float radius = glow.Size * (1f - (1f - t) * (1f - t));
                along = Vector3.right * radius;
                across = Vector3.forward * radius;
            }
            else if (glow.Motion == Motion.Beam)
            {
                along = glow.Drift * 0.5f;
                center += along;
                across = Vector3.Cross(along, view.forward).normalized * glow.Size;
            }
            else if (glow.Motion == Motion.Swell || glow.Motion == Motion.Still || glow.Solid)
            {
                float radius = glow.Size;
                if (glow.Motion == Motion.Swell) radius *= Mathf.Sqrt(t);
                else if (glow.Motion == Motion.Drop) radius *= Mathf.Min(1f, 3f * (1f - t)); // 消える前に小さくなる
                along = view.right * radius;
                across = view.up * radius;
            }
            else
            {
                Vector3 tail = center - PositionAt(glow, Mathf.Max(age - TailTime, 0f));
                Vector3 direction = tail.sqrMagnitude > 1e-6f ? tail.normalized : view.up;
                float size = glow.Size * Mathf.Min(1f, 6f * (1f - t));
                along = direction * (size + tail.magnitude * 0.5f);
                across = Vector3.Cross(direction, view.forward).normalized * size;
            }

            // 出てすぐに明るくなり、終わりに向けて消える
            Color color = glow.Color;
            if (glow.Motion != Motion.Beam && glow.Motion != Motion.Still && !glow.Solid) color.a *= Mathf.Min(1f, t * 8f);
            if (glow.Motion != Motion.Pull && !glow.Solid) color.a *= 1f - t * t;
            float shape = glow.Solid ? 3f : glow.Motion == Motion.Ring ? 1f : glow.Motion == Motion.Beam ? 2f : 0f;
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 * 2f - 1f;
                float y = k / 2 * 2f - 1f;
                vertices[index * 4 + k] = center + along * x + across * y;
                shapes[index * 4 + k] = new Vector3(x, y, shape);
                colors[index * 4 + k] = color;
            }
        }

        private static Vector3 PositionAt(Glow glow, float age)
        {
            // 体の動きが決まってから位置を求めるので、すばやく動く頭からも遅れない
            if (glow.Motion == Motion.Still) return glow.Goal != null ? glow.Goal.TransformPoint(glow.Start) : glow.Start;
            if (glow.Motion == Motion.Drop) return glow.Start + glow.Drift * age + Vector3.down * (4.9f * age * age);
            float t = glow.Life > 0f ? age / glow.Life : 0f;
            if (glow.Motion == Motion.Fly) return glow.Start + glow.Drift * (glow.Life * (t - 0.4f * t * t));
            if (glow.Motion != Motion.Pull) return glow.Start;

            // 体から浮き上がり、だんだん速く吸い込まれる
            Vector3 risen = glow.Start + glow.Drift;
            float pull = t * t;
            return Vector3.Lerp(Vector3.Lerp(glow.Start, risen, Mathf.Sqrt(t)), glow.Goal.position, pull);
        }
    }
}
