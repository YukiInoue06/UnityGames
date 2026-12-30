using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 画面の右上の小さい地図。プレイヤーをまん中に置いて、道、家、木や大きな物だけを描く。
    /// 人間やほかのゾンビの居場所は載せない。SoundRadarが知らせる音の方向をたよりに探してもらう。
    /// ガスのある所は黄色く塗り、次に安全になる範囲は白い円で示す。
    /// </summary>
    public class MiniMap
    {
        /// <summary>地図の一辺の長さと、画面の端からの間。どちらも、画面の短い辺の何%か。</summary>
        public const float Size = 26f;
        public const float Margin = 3f;

        // 地図の中に映る広さ (m)。画面に見えている範囲の2倍くらい
        private const float ViewSize = 48f;
        // 地図の画像は、画面の上が地図の上になるように、カメラの向きに合わせて回して描いてある (度)
        private const float Turn = 45f;
        private const float Border = 0.5f;
        private const float ArrowSize = 3.4f;
        // ガスの円の線の太さ
        private const float GasLine = 0.45f;

        private static readonly int NowId = Shader.PropertyToID("_Now");
        private static readonly int NextId = Shader.PropertyToID("_Next");

        private Transform player;
        private readonly Texture2D map;
        private readonly float mapSize;
        private readonly Material gas;
        private readonly Texture2D arrow = GuiShape.Create(64, ArrowShape);

        /// <summary>mapSizeは、地図の画像の一辺の長さ (m)。画像のまん中がシーンの原点にあたる。gasは、ガスの範囲を重ねて描く素材。</summary>
        public MiniMap(Transform player, Texture2D map, float mapSize, Material gas)
        {
            this.player = player;
            this.map = map;
            this.mapSize = mapSize;
            this.gas = gas;
        }

        /// <summary>まん中に置く者を変える。</summary>
        public void Watch(Transform someone)
        {
            player = someone;
        }

        /// <summary>OnGUIの中で呼ぶ。unitは、画面の短い辺の1%の長さ。</summary>
        public void Draw(float unit)
        {
            Rect safe = Screen.safeArea;
            float size = unit * Size;
            Rect frame = new Rect(
                safe.xMax - unit * Margin - size, Screen.height - safe.yMax + unit * Margin, size, size);
            float border = unit * Border;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(frame.x - border, frame.y - border, size + border * 2f, size + border * 2f),
                Texture2D.whiteTexture);

            Vector3 place = Quaternion.Euler(0f, -Turn, 0f) * player.position / mapSize;
            float view = ViewSize / mapSize;
            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            GUI.DrawTextureWithTexCoords(frame, map,
                new Rect(place.x + 0.5f - view * 0.5f, place.z + 0.5f - view * 0.5f, view, view));

            if (GasZone.Current != null) DrawGas(frame, GasZone.Current.State);

            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(player.eulerAngles.y - Turn, frame.center);
            GuiShape.Draw(arrow, frame.center, unit * ArrowSize * 1.5f, new Color(0f, 0f, 0f, 0.8f));
            GuiShape.Draw(arrow, frame.center, unit * ArrowSize, Color.white);
            GUI.matrix = matrix;
        }

        private void DrawGas(Rect frame, GasState state)
        {
            Vector4 now = ToFrame(state.Circle);
            now.w = GasLine / Size;
            Vector4 next = state.Next.Radius > 0f ? ToFrame(state.Next) : Vector4.zero;
            next.w = GasZone.IsDoomed(player.position) && state.Next.Radius > 0f ? 0.9f : 0f; // 範囲の外にいるときだけ、行く先を点線で示す
            gas.SetVector(NowId, now);
            gas.SetVector(NextId, next);
            Graphics.DrawTexture(frame, Texture2D.whiteTexture, gas);
        }

        // 円の中心と半径を、地図の枠の一辺を1とした値にする。枠の左下が0
        private Vector4 ToFrame(GasCircle circle)
        {
            Vector3 offset = Quaternion.Euler(0f, -Turn, 0f) * (circle.Center - player.position) / ViewSize;
            return new Vector4(offset.x + 0.5f, offset.z + 0.5f, circle.Radius / ViewSize, 0f);
        }

        // 上を向いた矢じり。下の辺はへこませる
        public static float ArrowShape(float x, float y)
        {
            float side = (0.85f - y) * 0.42f - Mathf.Abs(x);
            float bottom = y + 0.7f - (0.45f - Mathf.Abs(x)) * 0.5f;
            return Mathf.Min(side, bottom);
        }
    }
}
