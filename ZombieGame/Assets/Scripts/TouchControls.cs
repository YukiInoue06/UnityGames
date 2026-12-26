using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ZombieGame
{
    /// <summary>
    /// スマホ用のタッチ操作。画面の左半分が移動、右半分が構え、右上のボタンがズーム。
    /// 起動時に自動で作られるので、シーンに置く必要はない。値はGameInputから読む。
    /// </summary>
    [DefaultExecutionOrder(-100)] // プレイヤーやカメラが読む前に、その回の値を決めておく
    public class TouchControls : MonoBehaviour
    {
        private const float DeadZone = 0.2f;
        private const float RunThreshold = 0.9f;

        /// <summary>移動。xが画面の右、yが画面の上。長さは0〜1。</summary>
        public static Vector2 Move { get; private set; }

        /// <summary>移動スティックを端まで倒している間はtrue。</summary>
        public static bool Run => Move.magnitude >= RunThreshold;

        /// <summary>構える方向。構えていないときは長さ0。</summary>
        public static Vector2 Aim { get; private set; }

        /// <summary>ズームボタンを押した瞬間だけ1 (拡大) か-1 (縮小)。</summary>
        public static float Zoom { get; private set; }

        /// <summary>trueの間はスティックとボタンを描かない。タップは受け付ける。</summary>
        public static bool Hidden { get; set; }

        /// <summary>画面のどこかに新しく指が触れた瞬間だけtrue。</summary>
        public static bool Tapped { get; private set; }

        private class Stick
        {
            public bool Held;
            public int TouchId;
            public Vector2 Origin;
            public Vector2 Tilt;

            public Vector2 Value => Held && Tilt.magnitude >= DeadZone ? Tilt : Vector2.zero;
        }

        private readonly Stick moveStick = new Stick();
        private readonly Stick aimStick = new Stick();
        private bool visible;
        private Texture2D disc;

        // 画面の短い辺を基準にすると、縦持ちでも横持ちでも指に対して同じ大きさになる
        private static float ShortSide => Mathf.Min(Screen.width, Screen.height);
        private static float StickRadius => ShortSide * 0.15f;
        private static float ButtonRadius => ShortSide * 0.065f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            Move = Aim = Vector2.zero;
            Zoom = 0f;
            Tapped = Hidden = false;
            DontDestroyOnLoad(new GameObject(nameof(TouchControls), typeof(TouchControls)));
        }

        private void Awake()
        {
            visible = Application.isMobilePlatform;
            disc = CreateDisc(128);
            useGUILayout = false; // 描くだけなので、配置の計算は省く
        }

        private void Update()
        {
            Zoom = 0f;
            Tapped = false;
            if (Touchscreen.current == null)
            {
                moveStick.Held = aimStick.Held = false;
            }
            else
            {
                // 離した指を先に片付ける。同じフレームに置かれた別の指が、続けてスティックをつかめる
                Follow(moveStick);
                Follow(aimStick);
                foreach (TouchControl touch in Touchscreen.current.touches)
                {
                    if (touch.press.wasPressedThisFrame) Begin(touch);
                }
            }

            Move = moveStick.Value;
            Aim = aimStick.Value;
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
                    (touch.position.ReadValue() - stick.Origin) / StickRadius, 1f);
            }
        }

        private void Begin(TouchControl touch)
        {
            visible = true;
            Tapped = true;
            Vector2 position = touch.startPosition.ReadValue();

            if (IsOnButton(position, ZoomInCenter)) Zoom = 1f;
            else if (IsOnButton(position, ZoomOutCenter)) Zoom = -1f;
            else Grab(position.x < Screen.width * 0.5f ? moveStick : aimStick, touch, position);
        }

        private static void Grab(Stick stick, TouchControl touch, Vector2 position)
        {
            if (stick.Held) return;
            stick.Held = true;
            stick.TouchId = touch.touchId.ReadValue();
            stick.Origin = position;
            stick.Tilt = Vector2.zero;
        }

        // ボタンは指で押しやすいように、見た目より少し広く反応させる
        private static bool IsOnButton(Vector2 position, Vector2 center)
        {
            return (position - center).magnitude <= ButtonRadius * 1.3f;
        }

        // ノッチや角の丸みを避けて、右上に縦に並べる
        private static Vector2 ZoomInCenter =>
            Screen.safeArea.max - new Vector2(ButtonRadius * 1.8f, ButtonRadius * 1.8f);

        private static Vector2 ZoomOutCenter => ZoomInCenter - new Vector2(0f, ButtonRadius * 2.7f);

        private void OnGUI()
        {
            if (!visible || Hidden || Event.current.type != EventType.Repaint) return;

            Rect safe = Screen.safeArea;
            float margin = StickRadius * 1.6f;
            DrawStick(moveStick, new Vector2(safe.xMin + margin, safe.yMin + margin));
            DrawStick(aimStick, new Vector2(safe.xMax - margin, safe.yMin + margin));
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
        }

        private void DrawZoomButton(Vector2 center, bool plus)
        {
            float length = ButtonRadius * 0.9f;
            float thickness = ButtonRadius * 0.16f;
            DrawDisc(center, ButtonRadius, 0.25f);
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

        private static Texture2D CreateDisc(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            float radius = size * 0.5f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = i % size + 0.5f - radius;
                float y = i / size + 0.5f - radius;
                float edge = Mathf.Clamp01(radius - Mathf.Sqrt(x * x + y * y));
                pixels[i] = new Color32(255, 255, 255, (byte)(edge * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
