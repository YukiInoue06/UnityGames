using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 試合中のメニュー。右上の地図の左にある小さいボタンか、Escで開き、試合に戻るか、ロビーに戻るかを選ぶ。
    /// 開いている間は、自分のゾンビを動かせない。1人で遊んでいるときは、試合も止まる。
    /// </summary>
    public class MatchMenu
    {
        // どれも、画面の短い辺の何%か。反応する範囲は、見た目より広くとる
        private const float ButtonRadius = 4f;
        private const float TouchRadius = 6.4f;
        private const float MapGap = 3f;

        private static readonly Color Blood = new Color(0.36f, 0.008f, 0.005f);

        private readonly LobbyButton resume;
        private readonly LobbyButton home;
        private readonly LobbyMenu choices;
        private readonly Texture2D disc = GuiShape.Create(64, GuiShape.Disc);
        private Phrase note;

        public MatchMenu(Action goHome)
        {
            Texture2D slab = LobbyButton.CreateSlab();
            resume = new LobbyButton(Words.Resume, Blood, slab, Close);
            home = new LobbyButton(Words.ReturnHome, LobbyItem.Stone, slab, goHome);
            choices = new LobbyMenu(null, resume, home);
        }

        public bool IsOpen { get; private set; }

        private static float Unit => LobbyLayout.Unit;

        // 下の端が0の、画面の座標
        private static Vector2 ButtonCenter =>
            Screen.safeArea.max - new Vector2(MiniMap.Margin + MiniMap.Size + MapGap + ButtonRadius, MiniMap.Margin + ButtonRadius) * Unit;

        /// <summary>pointが、メニューを開くボタンの上ならtrue。pointは、下の端が0の、画面の座標。</summary>
        public static bool IsOnButton(Vector2 point)
        {
            return (point - ButtonCenter).magnitude <= TouchRadius * Unit;
        }

        /// <summary>開いていないときに、開く操作をした瞬間だけtrue。</summary>
        public bool IsCalled =>
            !IsOpen && (GameInput.Cancel || (GameInput.PointerPressed && IsOnButton(GameInput.PointerPosition)));

        /// <summary>noteは、選ぶ前に知らせておくこと。なければnull。pausesなら、閉じるまで試合を止める。</summary>
        public void Open(Phrase note, bool pauses)
        {
            this.note = note;
            IsOpen = true;
            GameInput.IsLocked = true;
            if (pauses) Time.timeScale = 0f;
            Arrange();
            choices.Open();
        }

        public void Close()
        {
            IsOpen = false;
            Time.timeScale = 1f;
        }

        /// <summary>毎フレーム呼ぶ。</summary>
        public void Update()
        {
            if (!IsOpen)
            {
                // 「続ける」をSpaceで選んだときに、そのまま攻撃してしまわないように、キーを離すまで待つ
                if (GameInput.IsLocked && !GameInput.SubmitHeld) GameInput.IsLocked = false;
                return;
            }

            Arrange();
            if (GameInput.Cancel) Close();
            else choices.Update();
        }

        // 画面の大きさが変わってもよいように、毎回並べ直す
        private void Arrange()
        {
            resume.Place = PlaceAt(-5f, 11f);
            home.Place = PlaceAt(8.5f, 11f);
        }

        // 画面のまん中から、top%下に置く
        private static Rect PlaceAt(float top, float height)
        {
            float width = Unit * LobbyLayout.Width;
            return new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f + Unit * top, width, Unit * height);
        }

        /// <summary>OnGUIの中で呼ぶ。閉じているときは、開くボタンだけを描く。</summary>
        public void Draw()
        {
            if (!IsOpen)
            {
                DrawButton();
                return;
            }

            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GuiText.Draw(Words.Menu, PlaceAt(-26f, 9f), TextAnchor.MiddleCenter, Unit * 7f, LobbyLayout.Heading);
            if (note != null)
                GuiText.Draw(note, PlaceAt(-15f, 6f), TextAnchor.MiddleCenter, Unit * 3.2f, new Color(1f, 0.8f, 0.1f));
            choices.Draw(Unit, 1f);
        }

        // 横線を3本並べた印
        private void DrawButton()
        {
            Vector2 center = new Vector2(ButtonCenter.x, Screen.height - ButtonCenter.y);
            GuiShape.Draw(disc, center, Unit * ButtonRadius * 2f, new Color(1f, 1f, 1f, 0.25f));
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            for (int i = -1; i <= 1; i++)
            {
                Rect line = new Rect(center.x - Unit * 1.9f, center.y + Unit * (i * 1.35f - 0.3f), Unit * 3.8f, Unit * 0.6f);
                GUI.DrawTexture(line, Texture2D.whiteTexture);
            }

            if (TouchControls.Visible) return;
            Rect below = new Rect(center.x - Unit * 6f, center.y + Unit * (ButtonRadius + 0.6f), Unit * 12f, Unit * 3.4f);
            GuiText.Draw("ESC", below, TextAnchor.MiddleCenter, Unit * 2.4f, new Color(1f, 1f, 1f, 0.75f));
        }
    }
}
