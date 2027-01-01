using UnityEngine;

namespace ZombieGame
{
    /// <summary>スキルの、画面での名前と絵。WebGLでは標準のフォントに日本語が入っていないため、名前は英語にする。</summary>
    public static class SkillLook
    {
        /// <summary>画面のボタンに書く、短い名前。</summary>
        public static string LabelOf(SkillKind kind)
        {
            return kind switch
            {
                SkillKind.Axe => "AXE",
                SkillKind.Pistol => "PISTOL",
                SkillKind.Cards => "CARDS",
                SkillKind.Scream => "SCREAM",
                _ => "SPIT"
            };
        }

        /// <summary>ロビーに出す名前。</summary>
        public static string NameOf(SkillKind kind)
        {
            return kind switch
            {
                SkillKind.Axe => "AXE RAMPAGE",
                SkillKind.Pistol => "PISTOL",
                SkillKind.Cards => "CARD THROW",
                SkillKind.Scream => "STUN SCREAM",
                _ => "GREEN SPIT"
            };
        }

        /// <summary>ボタンの中に描く絵の形。GuiShape.Createに渡す。</summary>
        public static float ShapeOf(SkillKind kind, float x, float y)
        {
            Vector2 point = new Vector2(x, y);
            return kind switch
            {
                SkillKind.Axe => AxeShape(point),
                SkillKind.Pistol => SoundRadar.GunShape(-x, y),
                SkillKind.Cards => CardsShape(point),
                SkillKind.Scream => ScreamShape(point),
                _ => BlobShape(point)
            };
        }

        // 小さいしずくを引きながら、右下へ飛ぶ弾
        private static float BlobShape(Vector2 point)
        {
            float ball = 0.42f - (point - new Vector2(0.3f, -0.22f)).magnitude;
            float near = 0.2f - (point - new Vector2(-0.3f, 0.2f)).magnitude;
            float far = 0.12f - (point - new Vector2(-0.64f, 0.52f)).magnitude;
            return Mathf.Max(ball, Mathf.Max(near, far));
        }

        // ななめに立てた斧。刃は、柄の右下の側に広がる
        private static float AxeShape(Vector2 point)
        {
            Vector2 up = new Vector2(0.64f, 0.768f);
            Vector2 side = new Vector2(up.y, -up.x);
            float handle = GuiShape.Line(point, up * -0.88f, up * 0.78f, 0.085f);
            float across = Vector2.Dot(point, side);
            float along = Mathf.Abs(Vector2.Dot(point, up) - 0.48f);
            // 刃先は、まるくふくらませる
            float edge = 0.56f - across - along * along * 0.5f;
            float blade = Mathf.Min(Mathf.Min(edge, across + 0.17f), 0.17f + 0.42f * Mathf.Max(across, 0f) - along);
            return Mathf.Max(handle, blade);
        }

        // 扇の形に広がる3枚の名刺
        private static float CardsShape(Vector2 point)
        {
            Vector2 hand = new Vector2(0f, -1.05f);
            float best = -1f;
            for (int i = -1; i <= 1; i++)
            {
                float angle = i * 36f * Mathf.Deg2Rad;
                Vector2 up = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                Vector2 offset = point - hand - up * 1.2f;
                float across = Mathf.Abs(offset.x * up.y - offset.y * up.x);
                best = Mathf.Max(best, Mathf.Min(0.25f - across, 0.42f - Mathf.Abs(Vector2.Dot(offset, up))));
            }

            return best;
        }

        // 左の口から、右へ広がる声の波
        private static float ScreamShape(Vector2 point)
        {
            Vector2 offset = point - new Vector2(-0.62f, 0f);
            float distance = offset.magnitude;
            float best = 0.24f - distance;
            float ahead = offset.x * 0.85f - Mathf.Abs(offset.y);
            for (int i = 0; i < 3; i++)
                best = Mathf.Max(best, Mathf.Min(0.09f - Mathf.Abs(distance - 0.58f - i * 0.36f), ahead));
            return best;
        }
    }
}
