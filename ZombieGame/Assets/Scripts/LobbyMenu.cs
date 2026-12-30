using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ロビーの、縦に並んだボタンや目盛り。指、マウス、キーボードのどれでも操作できる。
    /// ボタンは、押した指をその上で離した時に決まる。ずらしてから離すと、やめられる。
    /// </summary>
    public class LobbyMenu
    {
        private readonly LobbyItem side; // なければnull
        private readonly LobbyItem[] items;
        private int selected;
        private LobbyItem held;
        private Vector2 lastPoint;

        /// <summary>
        /// itemsは上から順に並べる。いちばん上が、はじめに選ばれている。
        /// sideは、何を選んでいても左右のキーで変えられるもの。上下のキーでは選べない。
        /// </summary>
        public LobbyMenu(LobbyItem side, params LobbyItem[] items)
        {
            this.side = side;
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
            if (GameInput.StepRight != 0) (side ?? items[selected]).Adjust(GameInput.StepRight);
            if (GameInput.Submit) items[selected].Choose();
        }

        public void Draw(float unit, float alpha)
        {
            side?.Draw(unit, false, side == held, alpha);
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
                LobbyItem under = ItemAt(point);
                int index = Array.IndexOf(items, under);
                if (index >= 0 && held == null) selected = index;
                if (GameInput.PointerPressed)
                {
                    held = under;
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

        // 何もなければnull
        private LobbyItem ItemAt(Vector2 point)
        {
            foreach (LobbyItem item in items)
            {
                if (item.Place.Contains(point)) return item;
            }

            return side != null && side.Place.Contains(point) ? side : null;
        }
    }
}
