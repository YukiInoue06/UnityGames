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

        /// <summary>左クリックかSpaceを押している間、または画面の右半分に触れている間は攻撃する。</summary>
        public static bool Attack =>
            TouchControls.Attack
            || (!TouchControls.RecentlyTouched && Mouse.current != null && Mouse.current.leftButton.isPressed)
            || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed);

        /// <summary>E か右クリックを押している間、または飛びつきのボタンに触れている間は飛びつく。</summary>
        public static bool Leap =>
            TouchControls.Leap
            || (!TouchControls.RecentlyTouched && Mouse.current != null && Mouse.current.rightButton.isPressed)
            || (Keyboard.current != null && Keyboard.current.eKey.isPressed);

        /// <summary>Q を押している間、または弾のボタンに触れている間は、緑の弾を吐く。</summary>
        public static bool Spit =>
            TouchControls.Spit || (Keyboard.current != null && Keyboard.current.qKey.isPressed);

        /// <summary>決定。タップ、左クリック、Enter、Spaceのどれかを押した瞬間だけtrue。</summary>
        public static bool Confirm =>
            TouchControls.Tapped
            || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame));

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
