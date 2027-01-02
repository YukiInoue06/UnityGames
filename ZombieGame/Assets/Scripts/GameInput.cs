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
        /// <summary>trueの間は、ゾンビとカメラの操作を受け付けない。試合中にメニューを開いているときに使う。</summary>
        public static bool IsLocked { get; set; }

        /// <summary>WASD / 矢印キー / 左スティック。xが画面の右、yが画面の上。斜めでも長さは1を超えない。</summary>
        public static Vector2 Move
        {
            get
            {
                if (IsLocked) return Vector2.zero;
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
            !IsLocked && (TouchControls.Run || (Keyboard.current != null && Keyboard.current.shiftKey.isPressed));

        /// <summary>左クリックかSpaceを押している間、または画面の右半分に触れている間は攻撃する。</summary>
        public static bool Attack =>
            !IsLocked
            && (TouchControls.Attack
                || (!TouchControls.RecentlyTouched && Mouse.current != null && Mouse.current.leftButton.isPressed
                    && !MatchMenu.IsOnButton(Mouse.current.position.ReadValue()))
                || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed));

        /// <summary>E か右クリックを押している間、または飛びつきのボタンに触れている間は飛びつく。</summary>
        public static bool Leap =>
            !IsLocked
            && (TouchControls.Leap
                || (!TouchControls.RecentlyTouched && Mouse.current != null && Mouse.current.rightButton.isPressed)
                || (Keyboard.current != null && Keyboard.current.eKey.isPressed));

        /// <summary>Q を押している間、またはスキルのボタンに触れている間は、キャラクターのスキルを使う。</summary>
        public static bool Skill =>
            !IsLocked && (TouchControls.Skill || (Keyboard.current != null && Keyboard.current.qKey.isPressed));

        /// <summary>決定。タップ、左クリック、Enter、Spaceのどれかを押した瞬間だけtrue。</summary>
        public static bool Confirm =>
            TouchControls.Tapped
            || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || Submit;

        /// <summary>メニューで選んでいるものに決める。EnterかSpaceを押した瞬間だけtrue。</summary>
        public static bool Submit =>
            Keyboard.current != null
            && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);

        /// <summary>EnterかSpaceを押している間はtrue。</summary>
        public static bool SubmitHeld =>
            Keyboard.current != null && (Keyboard.current.enterKey.isPressed || Keyboard.current.spaceKey.isPressed);

        /// <summary>メニューで1つ前に戻る。Escを押した瞬間だけtrue。</summary>
        public static bool Cancel => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        /// <summary>入れた文字を1つ消す。Backspaceを押した瞬間だけtrue。</summary>
        public static bool Erase => Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame;

        /// <summary>lettersの中の何番目の文字が、キーボードで今押されたか。どれも押されていなければ-1。</summary>
        public static int TypedLetter(string letters)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return -1;
            for (int i = 0; i < letters.Length; i++)
            {
                char letter = letters[i];
                bool typed = char.IsDigit(letter)
                    ? keyboard[Key.Digit1 + (letter - '1')].wasPressedThisFrame
                        || keyboard[Key.Numpad0 + (letter - '0')].wasPressedThisFrame
                    : keyboard[Key.A + (letter - 'A')].wasPressedThisFrame;
                if (typed) return i;
            }

            return -1;
        }

        /// <summary>メニューで上下を選ぶ。下のキーを押した瞬間だけ1、上なら-1。</summary>
        public static int StepDown
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard == null) return 0;
                if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) return 1;
                return keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame ? -1 : 0;
            }
        }

        /// <summary>メニューで大きさを変える。右のキーを押した瞬間だけ1、左なら-1。</summary>
        public static int StepRight
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard == null) return 0;
                if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) return 1;
                return keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame ? -1 : 0;
            }
        }

        /// <summary>指かマウスの左ボタンで、押した瞬間だけtrue。</summary>
        public static bool PointerPressed =>
            TouchControls.PointerPressed
            || (!TouchControls.RecentlyTouched && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        /// <summary>指かマウスの左ボタンで、押している間はtrue。</summary>
        public static bool PointerHeld =>
            TouchControls.Pointing
            || (!TouchControls.RecentlyTouched && Mouse.current != null && Mouse.current.leftButton.isPressed);

        /// <summary>指かマウスのある所。下の端が0の、画面の座標。指を離した後は、離した所のまま。</summary>
        public static Vector2 PointerPosition =>
            TouchControls.RecentlyTouched || Mouse.current == null
                ? TouchControls.PointerPosition
                : Mouse.current.position.ReadValue();

        /// <summary>
        /// ホイールの回転かズームボタン。奥に回すか「+」を押すとプラス。
        /// 1目盛りの値がOSやブラウザによって1だったり120だったりするため、-1〜1に収める。
        /// </summary>
        public static float Zoom
        {
            get
            {
                if (IsLocked) return 0f;
                if (TouchControls.Zoom != 0f) return TouchControls.Zoom;
                return Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f) : 0f;
            }
        }
    }
}
