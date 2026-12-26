using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieGame
{
    /// <summary>
    /// キーボード、マウス、タッチの操作をここに集める。ゲーム側はこのクラスだけを見る。
    /// タッチの画面配置はTouchControlsにある。
    /// </summary>
    public static class GameInput
    {
        /// <summary>WASD / 矢印キー / 左スティック。xが画面の右、yが画面の上。斜めでも長さは1を超えない。</summary>
        public static Vector2 Move
        {
            get
            {
                if (TouchControls.Move != Vector2.zero) return TouchControls.Move;

                Keyboard keyboard = Keyboard.current;
                if (keyboard == null) return Vector2.zero;

                Vector2 move = Vector2.zero;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
                return Vector2.ClampMagnitude(move, 1f);
            }
        }

        /// <summary>Shiftを押している間、または左スティックを端まで倒している間は走る。</summary>
        public static bool Run =>
            TouchControls.Run || (Keyboard.current != null && Keyboard.current.shiftKey.isPressed);

        /// <summary>右クリックを押している間、または右スティックを倒している間は構える。</summary>
        public static bool Aim =>
            AimStick != Vector2.zero || (Mouse.current != null && Mouse.current.rightButton.isPressed);

        /// <summary>右スティックで構えている方向。xが画面の右、yが画面の上。使っていないときは長さ0。</summary>
        public static Vector2 AimStick => TouchControls.Aim;

        /// <summary>決定。タップ、左クリック、Enter、Spaceのどれかを押した瞬間だけtrue。</summary>
        public static bool Confirm =>
            TouchControls.Tapped
            || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame));

        /// <summary>マウスカーソルの位置 (画面左下が原点のピクセル座標)。</summary>
        public static Vector2 PointerPosition =>
            Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        /// <summary>
        /// ホイールの回転かズームボタン。奥に回すか「+」を押すとプラス。
        /// 1目盛りの値がOSやブラウザによって1だったり120だったりするため、-1〜1に収める。
        /// </summary>
        public static float Zoom
        {
            get
            {
                if (TouchControls.Zoom != 0f) return TouchControls.Zoom;
                return Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f) : 0f;
            }
        }
    }
}
