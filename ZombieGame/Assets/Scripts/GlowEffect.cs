using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 吸い取った命やレベルアップの光。光の粒を1つのメッシュにまとめて、カメラの方へ向けて描く。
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

        private enum Motion
        {
            Pull,  // 曲線を描いて、相手の所へ吸い込まれる
            Fly,   // 飛び散って、ゆっくり止まる
            Swell, // その場でふくらむ
            Ring   // 地面の上を輪になって広がる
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
        }

        [SerializeField] private Material material;

        private readonly List<Glow> glows = new List<Glow>();
        private readonly Vector3[] vertices = new Vector3[Capacity * 4];
        private readonly Vector3[] shapes = new Vector3[Capacity * 4]; // xy = 粒の中での位置、z = 輪なら1
        private readonly Color[] colors = new Color[Capacity * 4];
        private Mesh mesh;
        private Transform view;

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

        private void Add(
            Motion motion, Vector3 start, Vector3 drift, Transform goal, float delay, float life, float size, Color color)
        {
            if (glows.Count >= Capacity) return;
            glows.Add(new Glow
            {
                Motion = motion, Start = start, Drift = drift, Goal = goal,
                StartTime = Time.time + delay, Life = life, Size = size, Color = color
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
            mesh.bounds = new Bounds(transform.position, Vector3.one * 20f);
            Graphics.RenderMesh(new RenderParams(material), mesh, 0, Matrix4x4.identity);
        }

        private void Place(int index, Glow glow)
        {
            float age = Time.time - glow.StartTime;
            float t = age / glow.Life;
            Vector3 center = PositionAt(glow, age);
            Vector3 along;
            Vector3 across;
            if (glow.Motion == Motion.Ring)
            {
                float radius = glow.Size * (1f - (1f - t) * (1f - t));
                along = Vector3.right * radius;
                across = Vector3.forward * radius;
            }
            else if (glow.Motion == Motion.Swell)
            {
                float radius = glow.Size * Mathf.Sqrt(t);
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
            color.a *= Mathf.Min(1f, t * 8f) * (glow.Motion == Motion.Pull ? 1f : 1f - t * t);
            float ring = glow.Motion == Motion.Ring ? 1f : 0f;
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 * 2f - 1f;
                float y = k / 2 * 2f - 1f;
                vertices[index * 4 + k] = center + along * x + across * y;
                shapes[index * 4 + k] = new Vector3(x, y, ring);
                colors[index * 4 + k] = color;
            }
        }

        private static Vector3 PositionAt(Glow glow, float age)
        {
            float t = age / glow.Life;
            if (glow.Motion == Motion.Fly) return glow.Start + glow.Drift * (glow.Life * (t - 0.4f * t * t));
            if (glow.Motion != Motion.Pull) return glow.Start;

            // 体から浮き上がり、だんだん速く吸い込まれる
            Vector3 risen = glow.Start + glow.Drift;
            float pull = t * t;
            return Vector3.Lerp(Vector3.Lerp(glow.Start, risen, Mathf.Sqrt(t)), glow.Goal.position, pull);
        }
    }
}
