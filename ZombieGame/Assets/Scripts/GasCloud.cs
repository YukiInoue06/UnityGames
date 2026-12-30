using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieGame
{
    /// <summary>
    /// ガスの見た目。安全な範囲の外に、薄いもやを何枚か重ねて広げ、縁にはゆらめく壁を立てる。
    /// 形は1つのメッシュで、大きさと位置はシェーダー (Gas.shader) が決める。
    /// </summary>
    public class GasCloud
    {
        private const int Segments = 160;
        private const int Layers = 3;
        // もやを重ねる高さ (m)。いちばん下といちばん上
        private const float LowestLayer = 0.25f;
        private const float HighestLayer = 1.9f;
        // 町のどこにあっても描くように、十分に大きくしておく (m)
        private const float DrawSize = 600f;

        private static readonly int CircleId = Shader.PropertyToID("_GasCircle");

        private readonly Mesh mesh;
        private RenderParams render;

        public GasCloud(Material material)
        {
            mesh = Build();
            render = new RenderParams(material)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * DrawSize),
                shadowCastingMode = ShadowCastingMode.Off
            };
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
        }

        /// <summary>毎フレーム呼ぶ。safeの外を、ガスで包む。</summary>
        public void Draw(GasCircle safe)
        {
            Shader.SetGlobalVector(CircleId, new Vector4(safe.Center.x, safe.Center.z, safe.Radius, 0f));
            Graphics.RenderMesh(render, mesh, 0, Matrix4x4.identity);
        }

        // 頂点の位置は、x, z = 円の中心から見た向き、y = 高さ。UVは、x = 内側の縁なら0・外の端なら1、y = もやなら0・壁なら1
        private static Mesh Build()
        {
            int rings = (Layers + 1) * 2;
            Vector3[] places = new Vector3[rings * (Segments + 1)];
            Vector2[] kinds = new Vector2[places.Length];
            int[] triangles = new int[(Layers + 1) * Segments * 6];
            int at = 0;
            for (int layer = 0; layer <= Layers; layer++)
            {
                bool isWall = layer == Layers;
                float height = Mathf.Lerp(LowestLayer, HighestLayer, layer / (Layers - 1f));
                int start = layer * 2 * (Segments + 1);
                for (int i = 0; i <= Segments; i++)
                {
                    float turn = i * Mathf.PI * 2f / Segments;
                    Vector3 direction = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                    for (int side = 0; side < 2; side++)
                    {
                        int index = start + i * 2 + side;
                        places[index] = direction + Vector3.up * (isWall ? side : height);
                        kinds[index] = new Vector2(isWall ? 0f : side, isWall ? 1f : 0f);
                    }

                    if (i == Segments) continue;
                    int corner = start + i * 2;
                    triangles[at++] = corner;
                    triangles[at++] = corner + 2;
                    triangles[at++] = corner + 1;
                    triangles[at++] = corner + 1;
                    triangles[at++] = corner + 2;
                    triangles[at++] = corner + 3;
                }
            }

            Mesh built = new Mesh { name = "Gas" };
            built.vertices = places;
            built.SetUVs(0, kinds);
            built.triangles = triangles;
            built.bounds = new Bounds(Vector3.zero, Vector3.one * DrawSize);
            built.UploadMeshData(true);
            return built;
        }
    }
}
