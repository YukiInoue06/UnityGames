using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 聞こえた足音や攻撃の音を、プレイヤーを囲む輪の上の、その方向に波とアイコンで描く。
    /// 分かるのは方向と、だいたいの近さだけで、居場所そのものは教えない。
    /// ゾンビの音は赤、人間の音は黄。近い音ほど大きく濃い。
    /// </summary>
    public class SoundRadar
    {
        // 輪の半径。画面の短い辺の何%か
        private const float Radius = 32f;
        private const float IconSize = 5.5f;
        // これより近い相手 (m) は見れば分かるので、描かない。少しずつ薄くする
        private const float HiddenDistance = 1.5f;
        private const float ClearDistance = 3.5f;

        private static readonly Color HumanColor = new Color(1f, 0.8f, 0.1f);
        private static readonly Color ZombieColor = new Color(1f, 0.25f, 0.15f);

        private readonly Transform listener;
        private readonly Camera viewCamera;
        private readonly Texture2D wave = GuiShape.Create(128, WaveShape);
        private readonly Texture2D glow = GuiShape.Create(64, GlowShape, 1f);
        private readonly Texture2D disc = GuiShape.Create(64, GuiShape.Disc);
        private readonly Texture2D foot = GuiShape.Create(64, FootShape);
        private readonly Texture2D burst = GuiShape.Create(64, BurstShape);
        private readonly Texture2D gun = GuiShape.Create(64, GunShape);

        public SoundRadar(Transform listener, Camera viewCamera)
        {
            this.listener = listener;
            this.viewCamera = viewCamera;
        }

        /// <summary>OnGUIの中で呼ぶ。unitは、画面の短い辺の1%の長さ。</summary>
        public void Draw(float unit)
        {
            for (int i = 0; i < NoiseMaker.All.Count; i++)
            {
                NoiseMaker maker = NoiseMaker.All[i];
                Color color = maker.Team == Team.Zombie ? ZombieColor : HumanColor;
                // 攻撃の音が出ている間は、同じ者の足音は重ねない
                if (!Draw(maker.Attack, color, unit)) Draw(maker.Step, color, unit);
            }
        }

        // もう消えたか、聞こえない音なら、描かずにfalseを返す
        private bool Draw(Noise noise, Color color, float unit)
        {
            float life = noise.Kind == NoiseKind.Step ? 1.1f : noise.Kind == NoiseKind.Attack ? 1.5f : 2f;
            float age = (Time.time - noise.Time) / life;
            float loudness = noise.LoudnessAt(listener.position);
            if (age >= 1f || loudness <= 0f) return false;

            Vector2 center = ToGui(listener.position);
            Vector2 direction = ToGui(noise.Position) - center;
            float distance = Vector3.Distance(noise.Position, listener.position);
            float alpha = (1f - age * age) * Mathf.Lerp(0.55f, 1f, loudness)
                * Mathf.InverseLerp(HiddenDistance, ClearDistance, distance);
            if (alpha <= 0f) return true;

            // 鳴った瞬間に大きくなり、波が外へ広がりながら消える
            float pop = 1f + 0.4f * Mathf.Clamp01(1f - age * life / 0.15f);
            float size = unit * Mathf.Lerp(0.8f, 1.15f, loudness);
            float angle = Vector2.SignedAngle(Vector2.down, direction);
            int waves = noise.Kind == NoiseKind.Step ? 1 : noise.Kind == NoiseKind.Attack ? 2 : 3;

            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center);
            Vector2 top = center + Vector2.down * (unit * Radius);
            float width = size * (9f + 4f * waves) * pop;
            GuiShape.Draw(glow, top, width * 1.6f, WithAlpha(color, 0.5f * alpha));
            for (int i = 0; i < waves; i++)
            {
                Vector2 place = top + Vector2.down * (size * (2.6f * i + 3f * age));
                float faded = alpha * (1f - 0.25f * i);
                GuiShape.Draw(wave, place + Vector2.up * (unit * 0.4f), width, new Color(0f, 0f, 0f, 0.5f * faded));
                GuiShape.Draw(wave, place, width, WithAlpha(color, faded));
            }

            GUI.matrix = matrix;

            // アイコンは傾けずに、波のすぐ内側へ置く
            Texture2D icon = noise.Kind == NoiseKind.Step ? foot : noise.Kind == NoiseKind.Attack ? burst : gun;
            Vector2 inside = center + direction.normalized * (unit * (Radius - 3.5f));
            GuiShape.Draw(disc, inside, size * IconSize * 1.7f * pop, new Color(0f, 0f, 0f, 0.55f * alpha));
            GuiShape.Draw(icon, inside, size * IconSize * pop, WithAlpha(Color.Lerp(color, Color.white, 0.25f), alpha));
            return true;
        }

        private Vector2 ToGui(Vector3 position)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(position + Vector3.up);
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        // 上へ広がる音の波。両端に向けて細くなる弧
        private static float WaveShape(float x, float y)
        {
            float distance = Mathf.Sqrt(x * x + (y + 1.6f) * (y + 1.6f));
            return 0.11f * (1f - x * x / 0.81f) - Mathf.Abs(distance - 1.75f);
        }

        private static float GlowShape(float x, float y)
        {
            float inside = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + 4f * y * y));
            return inside * inside;
        }

        // 歩いた靴の跡。右足が左足より少し前にある
        private static float FootShape(float x, float y)
        {
            return Mathf.Max(ShoeShape(x + 0.42f, y + 0.2f), ShoeShape(x - 0.42f, y - 0.2f));
        }

        // 広いつま先と、細い土踏まずと、かかと
        private static float ShoeShape(float x, float y)
        {
            float toes = 0.3f - Mathf.Sqrt(x * x + (y - 0.28f) * (y - 0.28f) * 0.5f);
            float arch = Mathf.Min(0.15f - Mathf.Abs(x), 0.4f - Mathf.Abs(y + 0.1f));
            float heel = 0.2f - Mathf.Sqrt(x * x + (y + 0.5f) * (y + 0.5f));
            return Mathf.Max(toes, Mathf.Max(arch, heel));
        }

        // ぶつかった衝撃。8本のとがった星
        private static float BurstShape(float x, float y)
        {
            float angle = Mathf.Atan2(y, x);
            float spike = Mathf.Abs(Mathf.Repeat(angle * 4f / Mathf.PI, 1f) - 0.5f) * 2f;
            return Mathf.Lerp(0.42f, 0.95f, spike * spike) - Mathf.Sqrt(x * x + y * y);
        }

        // 左を向いた銃。銃身と、斜めの握りと、引き金の輪
        private static float GunShape(float x, float y)
        {
            float barrel = Mathf.Min(0.85f - Mathf.Abs(x), 0.19f - Mathf.Abs(y - 0.3f));
            float slanted = x - 0.5f + (y + 0.25f) * 0.3f;
            float grip = Mathf.Min(0.2f - Mathf.Abs(slanted), 0.5f - Mathf.Abs(y + 0.25f));
            float guard = 0.07f - Mathf.Abs(Mathf.Sqrt((x - 0.12f) * (x - 0.12f) + (y - 0.02f) * (y - 0.02f)) - 0.22f);
            return Mathf.Max(barrel, Mathf.Max(grip, guard));
        }
    }
}
