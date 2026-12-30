using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 画面の右上の小さい地図。プレイヤーをまん中に置いて、道、家、木や大きな物だけを描く。
    /// 人間やほかのゾンビの居場所は載せない。SoundRadarが知らせる音の方向をたよりに探してもらう。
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

        private Transform player;
        private readonly Texture2D map;
        private readonly float mapSize;
        private readonly Texture2D arrow = GuiShape.Create(64, ArrowShape);

        /// <summary>mapSizeは、地図の画像の一辺の長さ (m)。画像のまん中がシーンの原点にあたる。</summary>
        public MiniMap(Transform player, Texture2D map, float mapSize)
        {
            this.player = player;
            this.map = map;
            this.mapSize = mapSize;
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

            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(player.eulerAngles.y - Turn, frame.center);
            GuiShape.Draw(arrow, frame.center, unit * ArrowSize * 1.5f, new Color(0f, 0f, 0f, 0.8f));
            GuiShape.Draw(arrow, frame.center, unit * ArrowSize, Color.white);
            GUI.matrix = matrix;
        }

        // 上を向いた矢じり。下の辺はへこませる
        private static float ArrowShape(float x, float y)
        {
            float side = (0.85f - y) * 0.42f - Mathf.Abs(x);
            float bottom = y + 0.7f - (0.45f - Mathf.Abs(x)) * 0.5f;
            return Mathf.Min(side, bottom);
        }
    }
}
