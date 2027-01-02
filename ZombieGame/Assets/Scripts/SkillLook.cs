using UnityEngine;

namespace ZombieGame
{
    /// <summary>スキルの、画面での名前、説明、絵。</summary>
    public static class SkillLook
    {
        /// <summary>画面のボタンに書く、短い名前。</summary>
        public static Phrase LabelOf(SkillKind kind)
        {
            return kind switch
            {
                SkillKind.Axe => Words.Axe,
                SkillKind.Pistol => Words.Pistol,
                SkillKind.Cards => Words.Cards,
                SkillKind.Scream => Words.Scream,
                _ => Words.Spit
            };
        }

        /// <summary>ロビーに出す名前。</summary>
        public static Phrase NameOf(SkillKind kind)
        {
            return kind switch
            {
                SkillKind.Axe => Words.AxeRampage,
                SkillKind.Pistol => Words.Pistol,
                SkillKind.Cards => Words.CardThrow,
                SkillKind.Scream => Words.StunScream,
                _ => Words.GreenSpit
            };
        }

        /// <summary>ロビーに出す説明。数字は、そのスキルの本当の値を入れる。行は改行で分ける。</summary>
        public static string DetailOf(Skill skill)
        {
            return skill switch
            {
                AxeRampage axe => Words.AxeDetail.With(axe.Duration, Mathf.RoundToInt(axe.Protection * 100f)),
                PistolAttack pistol => Words.PistolDetail.With(pistol.Stock),
                CardThrow thrower => Words.CardsDetail.With(thrower.Cards),
                ScreamAttack scream => Words.ScreamDetail.With(scream.Reach, scream.StunTime),
                _ => Words.SpitDetail
            };
        }

        /// <summary>当たったときに減る体力。何度も当たるスキルでは、1回分だと分かるように書く。</summary>
        public static string DamageOf(Skill skill)
        {
            return skill.Kind switch
            {
                SkillKind.Axe => Words.PerSwing.With(skill.Damage),
                SkillKind.Pistol => Words.PerShot.With(skill.Damage),
                SkillKind.Cards => Words.PerCard.With(skill.Damage),
                _ => skill.Damage.ToString()
            };
        }

        /// <summary>全部のスキルの絵を、SkillKindの順に作る。</summary>
        public static Texture2D[] CreateIcons()
        {
            Texture2D[] icons = new Texture2D[System.Enum.GetValues(typeof(SkillKind)).Length];
            for (int i = 0; i < icons.Length; i++)
            {
                SkillKind kind = (SkillKind)i;
                icons[i] = GuiShape.Create(128, (x, y) => ShapeOf(kind, x, y));
            }

            return icons;
        }

        private static float ShapeOf(SkillKind kind, float x, float y)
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
