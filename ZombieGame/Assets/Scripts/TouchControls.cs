using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ZombieGame
{
    /// <summary>
    /// スマホ用のタッチ操作。画面の左半分が移動、右半分が攻撃、右下の小さい2つのボタンが飛びつきとスキル、右上の地図の下のボタンがズーム。
    /// 見た目は小さく描き、反応する範囲はそれより広くとる。
    /// 起動時に自動で作られるので、シーンに置く必要はない。値はGameInputから読む。
    /// </summary>
    [DefaultExecutionOrder(-100)] // プレイヤーやカメラが読む前に、その回の値を決めておく
    public class TouchControls : MonoBehaviour
    {
        private const float DeadZone = 0.2f;
        private const float RunThreshold = 0.9f;

        private static float lastTouchTime = float.NegativeInfinity;

        /// <summary>移動。xが画面の右、yが画面の上。長さは0〜1。</summary>
        public static Vector2 Move { get; private set; }

        /// <summary>移動スティックを端まで倒している間はtrue。</summary>
        public static bool Run => Move.magnitude >= RunThreshold;

        /// <summary>画面の右半分の、ほかのボタンのない所に触れている間はtrue。</summary>
        public static bool Attack { get; private set; }

        /// <summary>飛びつきのボタンに触れている間はtrue。</summary>
        public static bool Leap { get; private set; }

        /// <summary>次に飛びつけるようになるまでの、たまり具合 (0〜1)。ボタンの見た目に使う。</summary>
        public static float LeapCharge { get; set; } = 1f;

        /// <summary>スキルのボタンに触れている間はtrue。</summary>
        public static bool Skill { get; private set; }

        // スキルのボタンの見た目に使う。ShowSkillで決まる
        private static SkillKind skillKind;
        private static float skillCharge;
        private static int skillCount;
        private static int skillStock;

        /// <summary>タッチで操作していて、ボタンを描いているならtrue。キーボードとマウスだけのときはfalse。</summary>
        public static bool Visible { get; private set; }

        /// <summary>画面のどこかに指が触れている間はtrue。</summary>
        public static bool Touched { get; private set; }

        /// <summary>どれかの指が離れた瞬間だけtrue。ほかの指が触れたままでもよい。</summary>
        public static bool Lifted { get; private set; }

        /// <summary>指が触れている間と、離してから少しの間はtrue。ブラウザがタップをクリックとしても送ってくるのを見分ける。</summary>
        public static bool RecentlyTouched => Time.unscaledTime - lastTouchTime < 1f;

        /// <summary>ズームボタンを押した瞬間だけ1 (拡大) か-1 (縮小)。</summary>
        public static float Zoom { get; private set; }

        /// <summary>trueの間はスティックとボタンを描かない。タップは受け付ける。</summary>
        public static bool Hidden { get; set; }

        /// <summary>画面のどこかに新しく指が触れた瞬間だけtrue。</summary>
        public static bool Tapped { get; private set; }

        /// <summary>メニューを押す指が触れた瞬間だけtrue。</summary>
        public static bool PointerPressed { get; private set; }

        /// <summary>メニューを押す指が触れている間はtrue。最後に触れた指を、離すまで追う。</summary>
        public static bool Pointing { get; private set; }

        /// <summary>メニューを押す指の位置。下の端が0の、画面の座標。離した後も残る。</summary>
        public static Vector2 PointerPosition { get; private set; }

        private class Stick
        {
            public bool Held;
            public int TouchId;
            public Vector2 Origin;
            public Vector2 Tilt;

            public Vector2 Value => Held && Tilt.magnitude >= DeadZone ? Tilt : Vector2.zero;
        }

        private readonly Stick moveStick = new Stick();
        private int attackTouchId;
        private int leapTouchId;
        private int skillTouchId;
        private int pointerTouchId;
        private bool pointerLifted; // メニューを押していた指が、この回に離れた
        private Texture2D disc;
        private Texture2D claw;
        private Texture2D pounce;
        private Texture2D[] skillIcons; // SkillKindの順

        // 画面の短い辺を基準にすると、縦持ちでも横持ちでも指に対して同じ大きさになる
        private static float ShortSide => Mathf.Min(Screen.width, Screen.height);
        private static float StickRadius => ShortSide * 0.1f;
        private static float AttackRadius => ShortSide * 0.075f;
        private static float LeapRadius => ShortSide * 0.06f; // スキルのボタンも同じ大きさ
        private static float ZoomRadius => ShortSide * 0.04f;
        // スティックは、描いた大きさより大きく倒せる。小さすぎると、歩きと走りを使い分けにくい
        private static float StickTravel => ShortSide * 0.15f;
        private static float LabelSize => ShortSide * 0.024f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            Move = Vector2.zero;
            Zoom = 0f;
            Attack = Leap = Skill = Tapped = Touched = Lifted = PointerPressed = Pointing = Hidden = false;
            LeapCharge = 1f;
            ShowSkill(SkillKind.Spit, 1f, 1, 1);
            lastTouchTime = float.NegativeInfinity;
            DontDestroyOnLoad(new GameObject(nameof(TouchControls), typeof(TouchControls)));
        }

        /// <summary>スキルのボタンの絵と、たまり具合 (0〜1) を変える。続けて使えるスキルなら、stock回のうち残りのcount回を点で出す。</summary>
        public static void ShowSkill(SkillKind kind, float charge, int count, int stock)
        {
            skillKind = kind;
            skillCharge = charge;
            skillCount = count;
            skillStock = stock;
        }

        private void Awake()
        {
            Visible = Application.isMobilePlatform;
            disc = GuiShape.Create(128, GuiShape.Disc);
            claw = GuiShape.Create(128, ClawShape);
            pounce = GuiShape.Create(128, PounceShape);
            skillIcons = new Texture2D[System.Enum.GetValues(typeof(SkillKind)).Length];
            for (int i = 0; i < skillIcons.Length; i++)
            {
                SkillKind kind = (SkillKind)i;
                skillIcons[i] = GuiShape.Create(128, (x, y) => SkillLook.ShapeOf(kind, x, y));
            }

            useGUILayout = false; // 描くだけなので、配置の計算は省く
        }

        private void Update()
        {
            Zoom = 0f;
            Tapped = Touched = Lifted = PointerPressed = false;
            if (Touchscreen.current == null)
            {
                moveStick.Held = Attack = Leap = Skill = Pointing = false;
            }
            else
            {
                // 離した指を先に片付ける。同じフレームに置かれた別の指が、続けてスティックをつかめる
                Follow(moveStick);
                Attack = Attack && IsHeld(attackTouchId);
                Leap = Leap && IsHeld(leapTouchId);
                Skill = Skill && IsHeld(skillTouchId);
                FollowPointer();
                foreach (TouchControl touch in Touchscreen.current.touches)
                {
                    if (touch.press.isPressed)
                    {
                        Touched = true;
                        lastTouchTime = Time.unscaledTime;
                    }

                    if (touch.press.wasReleasedThisFrame) Lifted = true;
                    if (touch.press.wasPressedThisFrame) Begin(touch);
                }
            }

            Move = moveStick.Value;
        }

        private static bool IsHeld(int touchId)
        {
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                if (touch.press.isPressed && touch.touchId.ReadValue() == touchId) return true;
            }

            return false;
        }

        private void FollowPointer()
        {
            pointerLifted = false;
            if (!Pointing) return;
            Pointing = false;
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                if (touch.touchId.ReadValue() != pointerTouchId) continue;
                Pointing = touch.press.isPressed;
                PointerPosition = touch.position.ReadValue();
            }

            pointerLifted = !Pointing;
        }

        private static void Follow(Stick stick)
        {
            if (!stick.Held) return;
            stick.Held = false;
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                if (!touch.press.isPressed || touch.touchId.ReadValue() != stick.TouchId) continue;
                stick.Held = true;
                stick.Tilt = Vector2.ClampMagnitude(
                    (touch.position.ReadValue() - stick.Origin) / StickTravel, 1f);
            }
        }

        private void Begin(TouchControl touch)
        {
            Visible = true;
            Tapped = true;
            Vector2 position = touch.startPosition.ReadValue();
            if (!pointerLifted) // 離したのと同時に別の指が触れても、離したことが消えないようにする
            {
                PointerPressed = Pointing = true;
                PointerPosition = position;
                pointerTouchId = touch.touchId.ReadValue();
            }

            lastTouchTime = Time.unscaledTime; // 1コマの中で離れた、ごく短いタップも覚えておく

            if (IsOnButton(position, ZoomInCenter, ZoomRadius * 1.6f)) Zoom = 1f;
            else if (IsOnButton(position, ZoomOutCenter, ZoomRadius * 1.6f)) Zoom = -1f;
            else if (IsOnButton(position, LeapCenter, LeapRadius * 1.6f))
            {
                Leap = true;
                leapTouchId = touch.touchId.ReadValue();
            }
            else if (IsOnButton(position, SkillCenter, LeapRadius * 1.6f))
            {
                Skill = true;
                skillTouchId = touch.touchId.ReadValue();
            }
            else if (position.x < Screen.width * 0.5f) Grab(moveStick, touch, position);
            else
            {
                Attack = true;
                attackTouchId = touch.touchId.ReadValue();
            }
        }

        private static void Grab(Stick stick, TouchControl touch, Vector2 position)
        {
            if (stick.Held) return;
            stick.Held = true;
            stick.TouchId = touch.touchId.ReadValue();
            stick.Origin = position;
            stick.Tilt = Vector2.zero;
        }

        private static bool IsOnButton(Vector2 position, Vector2 center, float radius)
        {
            return (position - center).magnitude <= radius;
        }

        // どれも、ノッチや角の丸みを避けて置く
        private static Vector2 StickCenter =>
            Screen.safeArea.min + Vector2.one * (ShortSide * 0.19f);

        private static Vector2 AttackCenter =>
            new Vector2(Screen.safeArea.xMax - ShortSide * 0.15f, Screen.safeArea.yMin + ShortSide * 0.17f);

        // 右手の親指が、攻撃のボタンから自然に動く、左上に置く
        private static Vector2 LeapCenter => AttackCenter + new Vector2(-ShortSide * 0.19f, ShortSide * 0.06f);

        // 攻撃のボタンの真上。飛びつきのボタンと同じ弧の上に並べる
        private static Vector2 SkillCenter => AttackCenter + new Vector2(-ShortSide * 0.02f, ShortSide * 0.22f);

        // 右上の地図のすぐ下に、2つ並べる
        private static Vector2 ZoomCenter =>
            Screen.safeArea.max - new Vector2(MiniMap.Margin + MiniMap.Size * 0.5f, MiniMap.Margin + MiniMap.Size + 6.5f)
            * (ShortSide * 0.01f);

        private static Vector2 ZoomInCenter => ZoomCenter + new Vector2(ShortSide * 0.07f, 0f);

        private static Vector2 ZoomOutCenter => ZoomCenter - new Vector2(ShortSide * 0.07f, 0f);

        private void OnGUI()
        {
            if (!Visible || Hidden || Event.current.type != EventType.Repaint) return;

            DrawStick(moveStick, StickCenter);
            DrawAttackButton(AttackCenter);
            DrawChargeButton(LeapCenter, pounce, Words.Leap, Leap, LeapCharge);
            DrawChargeButton(SkillCenter, skillIcons[(int)skillKind], SkillLook.LabelOf(skillKind), Skill, skillCharge);
            DrawCount(SkillCenter);
            DrawZoomButton(ZoomInCenter, true);
            DrawZoomButton(ZoomOutCenter, false);
        }

        // 触っていない間は、決まった位置に薄く表示しておく
        private void DrawStick(Stick stick, Vector2 restPosition)
        {
            Vector2 center = stick.Held ? stick.Origin : restPosition;
            Vector2 knob = stick.Held ? center + stick.Tilt * StickRadius : center;
            DrawDisc(center, StickRadius, 0.15f);
            DrawDisc(knob, StickRadius * 0.45f, stick.Held ? 0.6f : 0.3f);
            if (!stick.Held) DrawLabel(Words.Move, center, StickRadius, 0.8f);
        }

        private void DrawAttackButton(Vector2 center)
        {
            DrawDisc(center, AttackRadius, Attack ? 0.5f : 0.25f);
            Draw(claw, center, Vector2.one * (AttackRadius * 1.5f), Attack ? 1f : 0.8f);
            DrawLabel(Words.Attack, center, AttackRadius, 0.8f);
        }

        // 使った後は暗くなり、中の丸が元の大きさに戻ると、また使える
        private void DrawChargeButton(Vector2 center, Texture2D icon, string label, bool held, float charge)
        {
            bool ready = charge >= 1f;
            DrawDisc(center, LeapRadius, held ? 0.5f : ready ? 0.25f : 0.1f);
            if (!ready) DrawDisc(center, LeapRadius * charge, 0.12f);
            Draw(icon, center, Vector2.one * (LeapRadius * 1.5f), ready ? 0.8f : 0.3f);
            DrawLabel(label, center, LeapRadius, ready ? 0.8f : 0.4f);
        }

        // ボタンの上の縁に沿って、残りの回数を点で出す
        private void DrawCount(Vector2 center)
        {
            if (skillStock < 2) return;
            for (int i = 0; i < skillStock; i++)
            {
                float angle = (i - (skillStock - 1) * 0.5f) * 24f * Mathf.Deg2Rad;
                Vector2 point = center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (LeapRadius * 1.22f);
                DrawDisc(point, LeapRadius * 0.12f, i < skillCount ? 0.9f : 0.25f);
            }
        }

        // ボタンのすぐ下に、小さく名前を書く
        private static void DrawLabel(string text, Vector2 center, float radius, float alpha)
        {
            float width = LabelSize * 8f;
            Rect line = new Rect(
                center.x - width * 0.5f, Screen.height - center.y + radius + LabelSize * 0.3f, width, LabelSize * 1.4f);
            GuiText.Draw(text, line, TextAnchor.MiddleCenter, LabelSize, new Color(1f, 1f, 1f, alpha));
        }

        private void DrawZoomButton(Vector2 center, bool plus)
        {
            float length = ZoomRadius * 0.9f;
            float thickness = ZoomRadius * 0.16f;
            DrawDisc(center, ZoomRadius, 0.25f);
            Draw(Texture2D.whiteTexture, center, new Vector2(length, thickness), 0.8f);
            if (plus) Draw(Texture2D.whiteTexture, center, new Vector2(thickness, length), 0.8f);
        }

        private void DrawDisc(Vector2 center, float radius, float alpha)
        {
            Draw(disc, center, Vector2.one * (radius * 2f), alpha);
        }

        // タッチの座標は下が0、GUIの座標は上が0なので、上下を入れ替える
        private static void Draw(Texture texture, Vector2 center, Vector2 size, float alpha)
        {
            Rect rect = new Rect(
                center.x - size.x * 0.5f, Screen.height - center.y - size.y * 0.5f, size.x, size.y);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, texture);
        }

        // 弧を描いて右下へ飛ぶ矢印
        private static float PounceShape(float x, float y)
        {
            Vector2 point = new Vector2(x + 0.1f, y + 0.45f);
            float arc = point.y > 0f ? 0.1f - Mathf.Abs(point.magnitude - 0.62f) : -1f;
            // 矢じりは、弧の右の端に付いた下向きの三角
            float tip = Mathf.Min(0.12f - point.y, (point.y + 0.35f) * 0.6f - Mathf.Abs(point.x - 0.62f));
            return Mathf.Max(arc, tip);
        }

        /// <summary>ななめに並んだ3本の爪あと。まん中が太く、両端がとがる。攻撃の印に使う。</summary>
        public static float ClawShape(float x, float y)
        {
            float best = -1f;
            for (int i = -1; i <= 1; i++)
            {
                float length = i == 0 ? 0.85f : 0.65f;
                float width = 0.11f * (1f - y * y / (length * length));
                best = Mathf.Max(best, width - Mathf.Abs(x - i * 0.42f - y * 0.3f));
            }

            return best;
        }
    }
}
