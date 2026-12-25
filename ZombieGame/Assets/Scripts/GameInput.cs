using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieGame
{
    /// <summary>
    /// キーボードとマウスの割り当てをここに集める。操作を変えるときはこのファイルだけを直す。
    /// </summary>
    public static class GameInput
    {
        /// <summary>WASD / 矢印キー。xが画面の右、yが画面の上。斜めでも長さは1を超えない。</summary>
        public static Vector2 Move
        {
            get
            {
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

        /// <summary>Shiftを押している間は走る。</summary>
        public static bool Run => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        /// <summary>右クリックを押している間は構える。</summary>
        public static bool Aim => Mouse.current != null && Mouse.current.rightButton.isPressed;

        /// <summary>マウスカーソルの位置 (画面左下が原点のピクセル座標)。</summary>
        public static Vector2 PointerPosition =>
            Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        /// <summary>
        /// ホイールの回転。奥に回すとプラス。
        /// 1目盛りの値がOSやブラウザによって1だったり120だったりするため、-1〜1に収める。
        /// </summary>
        public static float Zoom =>
            Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f) : 0f;
    }
}
