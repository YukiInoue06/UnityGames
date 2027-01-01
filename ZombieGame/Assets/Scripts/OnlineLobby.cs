using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ロビーの、オンラインで集まるページ。部屋を作るか入るかを選び、入るなら部屋の文字を入れ、部屋で全員がそろうのを待つ。
    /// </summary>
    public class OnlineLobby
    {
        private enum Page { Choose, Join, Room }

        private static readonly Color Bone = new Color(0.9f, 0.92f, 0.8f);
        private static readonly Color CodeColor = new Color(1f, 0.8f, 0.1f);

        private readonly LobbyPicker character;
        private readonly Action turn;
        private readonly Action close;
        private readonly Func<Room, MatchPlan> makePlan;
        private readonly Action<MatchPlan> begun;

        private readonly LobbyButton create;
        private readonly LobbyButton join;
        private readonly LobbyButton back;
        private readonly LobbyKeypad code = new LobbyKeypad();
        private readonly LobbyButton enter;
        private readonly LobbyButton start;
        private readonly LobbyButton leave;

        private readonly LobbyMenu chooseMenu;
        private readonly LobbyMenu joinMenu;
        private readonly LobbyMenu hostMenu;
        private readonly LobbyMenu guestMenu;

        private Page page;
        private Page previous; // 部屋に入れなかったときに戻るページ

        /// <summary>turnはページをめくるとき、closeは閉じるとき、begunは試合が始まったときに呼ばれる。</summary>
        public OnlineLobby(
            LobbyPicker character, Texture2D slab, Color startColor,
            Action turn, Action close, Func<Room, MatchPlan> makePlan, Action<MatchPlan> begun)
        {
            this.character = character;
            this.turn = turn;
            this.close = close;
            this.makePlan = makePlan;
            this.begun = begun;

            create = new LobbyButton(Words.CreateRoom, startColor, slab, CreateRoom);
            join = new LobbyButton(Words.JoinRoom, startColor, slab, OpenJoin);
            back = new LobbyButton(Words.Back, LobbyItem.Stone, slab, GoBack);
            enter = new LobbyButton(Words.Join, startColor, slab, EnterRoom) { CanChoose = () => code.IsComplete };
            start = new LobbyButton(Words.StartGame, startColor, slab, () => Room.Current.Begin(makePlan(Room.Current)))
            {
                CanChoose = () => Room.Current != null && Room.Current.CanBegin,
                Reason = () => WaitText(Room.Current)
            };
            leave = new LobbyButton(Words.LeaveRoom, LobbyItem.Stone, slab, LeaveRoom);

            chooseMenu = new LobbyMenu(null, create, join, back);
            joinMenu = new LobbyMenu(code, enter, back);
            hostMenu = new LobbyMenu(character, start, leave);
            guestMenu = new LobbyMenu(character, leave);
        }

        private LobbyMenu Menu => page switch
        {
            Page.Choose => chooseMenu,
            Page.Join => joinMenu,
            _ => Room.Current != null && Room.Current.IsHost ? hostMenu : guestMenu
        };

        /// <summary>オンラインのページを開く。試合が終わって戻ってきたときは、部屋のページから始まる。</summary>
        public void Open()
        {
            if (Room.Current != null)
            {
                Room.Current.Return();
                WaitInRoom();
            }
            else Show(Page.Choose);
        }

        public void Update()
        {
            if (page == Page.Room && Room.Current == null)
            {
                Show(previous); // わけは、戻った先のページに出る
                return;
            }

            // 部屋の文字にはWやDも入っているので、文字を入れたときは、選ぶものを動かさない
            if (page == Page.Join && code.Type()) return;
            if (GameInput.Cancel) GoBack();
            else Menu.Update();
        }

        private void Show(Page next)
        {
            page = next;
            Menu.Open();
            turn();
        }

        private void GoBack()
        {
            if (page == Page.Room)
            {
                LeaveRoom();
                return;
            }

            Room.Notice = null;
            if (page == Page.Join) Show(Page.Choose);
            else close();
        }

        private void OpenJoin()
        {
            Room.Notice = null;
            Show(Page.Join);
        }

        private void CreateRoom()
        {
            NetworkLink.CreateRoom(GameOptions.Character);
            WaitInRoom();
        }

        private void EnterRoom()
        {
            NetworkLink.JoinRoom(code.Text, GameOptions.Character);
            WaitInRoom();
        }

        private void WaitInRoom()
        {
            previous = page == Page.Join ? Page.Join : Page.Choose;
            Room.Current.Begun = begun;
            Show(Page.Room);
        }

        private void LeaveRoom()
        {
            Room.Leave();
            code.Clear();
            Show(Page.Choose);
        }

        // ---- 描く ----

        public void Draw(float unit, float alpha)
        {
            Arrange();
            if (page == Page.Choose) DrawChoose(unit, alpha);
            else if (page == Page.Join) DrawJoin(unit, alpha);
            else if (Room.Current != null) DrawRoom(Room.Current, unit, alpha);
        }

        /// <summary>画面の大きさが変わってもよいように、毎回並べ直す。</summary>
        public void Arrange()
        {
            create.Place = LobbyLayout.PlaceAt(48f, 11f);
            join.Place = LobbyLayout.PlaceAt(61.5f, 11f);
            code.Place = LobbyLayout.PlaceAt(31f, 42f);
            enter.Place = LobbyLayout.HalfAt(77f, 11f, true);
            back.Place = page == Page.Join ? LobbyLayout.HalfAt(77f, 11f, false) : LobbyLayout.PlaceAt(78f, 11f);
            start.Place = LobbyLayout.PlaceAt(69.5f, 11f);
            leave.Place = LobbyLayout.PlaceAt(82.5f, 10f);
            if (page == Page.Room) character.Place = LobbyLayout.PlaceAt(56f, 10f);
        }

        private void DrawChoose(float unit, float alpha)
        {
            DrawText(Words.Multiplayer, 27f, 8f, 6f, LobbyLayout.Heading, alpha);
            if (Room.Notice != null) DrawText(Room.Notice, 37f, 8f, 3.2f, CodeColor, alpha);
            else DrawText(Words.UpToFour, 37f, 8f, 3.2f, Bone, alpha);
            chooseMenu.Draw(unit, alpha);
        }

        private void DrawJoin(float unit, float alpha)
        {
            if (Room.Notice != null) DrawText(Room.Notice, 23f, 7f, 3.2f, CodeColor, alpha);
            else DrawText(Words.EnterCode, 23f, 7f, 4.4f, LobbyLayout.Heading, alpha);
            joinMenu.Draw(unit, alpha);
        }

        private void DrawRoom(Room room, float unit, float alpha)
        {
            character.ShowsStats = false;
            if (!room.IsOpen)
            {
                DrawText(room.IsHost ? Words.CreatingRoom : Words.JoiningRoom, 38f, 8f, 5f, Bone, alpha);
                leave.Draw(unit, false, false, alpha);
                return;
            }

            Rect line = LobbyLayout.PlaceAt(23f, 10f);
            GuiText.Draw(Words.RoomCode, line, TextAnchor.MiddleLeft, unit * 4f, Fade(LobbyLayout.Heading, alpha));
            GuiText.Draw(room.Code, line, TextAnchor.MiddleRight, unit * Mathf.Min(8f, 50f / room.Code.Length),
                Fade(CodeColor, alpha));
            for (int i = 0; i < Room.MaxMembers; i++) DrawMember(room, i, LobbyLayout.PlaceAt(34f + 5f * i, 4.9f), unit, alpha);

            Menu.Draw(unit, alpha);
            // 部屋の主には、始めるボタンの中に出る
            if (!room.IsHost)
                GuiText.Draw(WaitText(room), start.Place, TextAnchor.MiddleCenter, unit * 4.4f, Fade(Bone, alpha * 0.8f));
        }

        private static Phrase WaitText(Room room)
        {
            if (room.Members.Count < 2) return Words.WaitingForPlayers;
            return room.IsAllWaiting ? Words.WaitingForHost : Words.MatchStillOn;
        }

        private void DrawMember(Room room, int index, Rect line, float unit, float alpha)
        {
            bool empty = index >= room.Members.Count;
            float size = unit * 3.8f;
            Color color = Fade(Bone, empty ? alpha * 0.3f : alpha);
            GuiText.Draw($"P{index + 1}", line, TextAnchor.MiddleLeft, size, color);
            Rect name = new Rect(line.x + unit * 7f, line.y, line.width - unit * 7f, line.height);
            if (empty)
            {
                GuiText.Draw("---", name, TextAnchor.MiddleLeft, size, color);
                return;
            }

            Room.Member member = room.Members[index];
            GuiText.Draw(character.NameOf(member.Character), name, TextAnchor.MiddleLeft, size, color);
            Phrase note = member.Id == room.OwnId ? Words.You : !member.IsWaiting ? Words.Playing : index == 0 ? Words.Host : null;
            if (note != null) GuiText.Draw(note, line, TextAnchor.MiddleRight, size, Fade(CodeColor, alpha));
        }

        private static void DrawText(string text, float top, float height, float size, Color color, float alpha)
        {
            GuiText.Draw(text, LobbyLayout.PlaceAt(top, height), TextAnchor.MiddleLeft, LobbyLayout.Unit * size, Fade(color, alpha));
        }

        private static Color Fade(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, color.a * alpha);
        }
    }
}
