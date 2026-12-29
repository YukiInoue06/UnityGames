using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ロビーの、縦に並んだボタンや目盛り。指、マウス、キーボードのどれでも操作できる。
    /// ボタンは、押した指をその上で離した時に決まる。ずらしてから離すと、やめられる。
    /// </summary>
    public class LobbyMenu
    {
        private readonly LobbyItem[] items;
        private int selected;
        private LobbyItem held;
        private Vector2 lastPoint;

        /// <summary>上から順に並べる。いちばん上が、はじめに選ばれている。</summary>
        public LobbyMenu(params LobbyItem[] items)
        {
            this.items = items;
        }

        /// <summary>画面に出したときに呼ぶ。前に選んでいたことを忘れる。</summary>
        public void Open()
        {
            selected = 0;
            held = null;
            lastPoint = Point;
        }

        public void Update()
        {
            FollowPointer();
            if (GameInput.StepDown != 0)
                selected = (selected + GameInput.StepDown + items.Length) % items.Length;
            if (GameInput.StepRight != 0) items[selected].Adjust(GameInput.StepRight);
            if (GameInput.Submit) items[selected].Choose();
        }

        public void Draw(float unit, float alpha)
        {
            for (int i = 0; i < items.Length; i++)
            {
                // 指で触るときは、選んでいる印はいらない
                bool marked = i == selected && !TouchControls.Visible;
                items[i].Draw(unit, marked, items[i] == held, alpha);
            }
        }

        // 画面の座標は下が0、GUIの座標は上が0なので、上下を入れ替える
        private static Vector2 Point =>
            new Vector2(GameInput.PointerPosition.x, Screen.height - GameInput.PointerPosition.y);

        private void FollowPointer()
        {
            Vector2 point = Point;
            if (point != lastPoint || GameInput.PointerPressed)
            {
                // マウスが止まっている間は、キーボードで選んだものを変えない
                lastPoint = point;
                int under = IndexAt(point);
                if (under >= 0 && held == null) selected = under;
                if (GameInput.PointerPressed)
                {
                    held = under >= 0 ? items[under] : null;
                    held?.Press(point);
                }
            }

            if (held == null) return;
            if (GameInput.PointerHeld)
            {
                held.Drag(point);
                return;
            }

            LobbyItem released = held;
            held = null;
            if (released.Place.Contains(point)) released.Choose();
        }

        private int IndexAt(Vector2 point)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Place.Contains(point)) return i;
            }

            return -1;
        }
    }
}
