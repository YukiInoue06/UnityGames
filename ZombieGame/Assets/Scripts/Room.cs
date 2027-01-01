using System;
using System.Collections.Generic;

namespace ZombieGame
{
    /// <summary>
    /// オンラインで集まる部屋。最大4人。だれがどのキャラクターで入っているかを、部屋の主がまとめて全員に知らせる。
    /// シーンを読み込み直しても残るので、試合が終わった後に、同じ部屋でもう1度遊べる。
    /// </summary>
    public class Room
    {
        public const int MaxMembers = 4;

        // 通信の中身か、シーンに置く物や場所を変えたら増やす。古いページを開いたままの人と、かみ合わないまま始めてしまわないようにする
        private const int Version = 5;

        // 部屋の主が、入ってこようとしている人を断るわけ
        private static readonly Phrase[] Refusals = { Words.OldPage, Words.RoomIsFull, Words.AlreadyStarted };

        public class Member
        {
            public ulong Id;
            public int Character;

            /// <summary>ロビーに戻ってきていて、次の試合を始められる。</summary>
            public bool IsWaiting;
        }

        private readonly List<Member> members = new List<Member>();
        private readonly IRoomLink link;
        private int character;

        public Room(IRoomLink link, bool isHost, int character)
        {
            this.link = link;
            this.character = character;
            IsHost = isHost;
            Current = this;
            Notice = null;
        }

        /// <summary>今入っている部屋。1人で遊んでいるときはnull。</summary>
        public static Room Current { get; private set; }

        /// <summary>部屋に入れなかったり、部屋がなくなったりしたわけ。何もなければnull。</summary>
        public static Phrase Notice { get; set; }

        /// <summary>部屋を作った人ならtrue。この人の端末が、全員の体力や、ほかのゾンビと人間を受け持つ。</summary>
        public bool IsHost { get; }

        /// <summary>部屋に入り終わったらtrue。つなぎに行っている間はfalse。</summary>
        public bool IsOpen { get; private set; }

        /// <summary>ほかの人に教えて、入ってきてもらうための文字。</summary>
        public string Code { get; private set; } = "";

        public ulong OwnId { get; private set; }
        public IReadOnlyList<Member> Members => members;

        /// <summary>試合が始まったら呼ばれる。</summary>
        public Action<MatchPlan> Begun { get; set; }

        /// <summary>今している試合。ロビーにいる間はnull。</summary>
        public OnlineMatch Match { get; set; }

        /// <summary>部屋の主が、試合を始められる。</summary>
        public bool CanBegin => IsHost && members.Count >= 2 && IsAllWaiting;

        /// <summary>全員がロビーにいて、試合をしている人がいない。</summary>
        public bool IsAllWaiting => members.TrueForAll(member => member.IsWaiting);

        /// <summary>シーンを再生し直したときに、前の部屋が残らないようにする。</summary>
        public static void Forget()
        {
            Current = null;
            Notice = null;
        }

        /// <summary>自分から部屋を出る。</summary>
        public static void Leave()
        {
            Room room = Current;
            Current = null;
            room?.link.Close();
        }

        /// <summary>つながりが切れたか、入れなかった。</summary>
        public void Fail(Phrase reason)
        {
            if (Current != this) return;
            Current = null;
            Notice = reason;
            if (Match != null) Match.Lose();
            link.Close();
        }

        // ---- 入ってくる人 ----

        /// <summary>入るときに、最初に部屋の主へ渡すデータ。</summary>
        public byte[] Greeting => new[] { (byte)Version, (byte)character };

        /// <summary>部屋の主が、入ってこようとしている人を断るわけ。入れてよければnull。</summary>
        public Phrase Refusal(byte[] greeting)
        {
            if (greeting == null || greeting.Length != 2 || greeting[0] != Version) return Words.OldPage;
            if (members.Count >= MaxMembers) return Words.RoomIsFull;
            return Match != null ? Words.AlreadyStarted : null;
        }

        /// <summary>部屋の主から届いた英語の文字が、断られたわけなら、それを返す。違えばnull。</summary>
        public static Phrase RefusalOf(string reason)
        {
            return Array.Find(Refusals, refusal => refusal.English == reason);
        }

        /// <summary>部屋の主が、部屋を作り終えた。</summary>
        public void Open(ulong ownId, string code)
        {
            Code = code;
            IsOpen = true;
            OwnId = ownId;
            members.Add(new Member { Id = ownId, Character = character, IsWaiting = true });
        }

        /// <summary>入る側が、部屋の主とつながった。だれがいるかを教えてもらうと、入り終わる。</summary>
        public void Connect(ulong ownId, string code)
        {
            Code = code;
            OwnId = ownId;
        }

        /// <summary>だれかが入ってきた。部屋の主だけで呼ばれる。</summary>
        public void Add(ulong id, byte[] greeting)
        {
            members.Add(new Member { Id = id, Character = greeting[1], IsWaiting = true });
            Announce();
        }

        /// <summary>だれかが出て行った。部屋の主だけで呼ばれる。</summary>
        public void Remove(ulong id)
        {
            if (members.RemoveAll(member => member.Id == id) == 0) return;
            Announce();
            if (Match != null) Match.NoticeMembers();
        }

        public bool Has(ulong id)
        {
            return members.Exists(member => member.Id == id);
        }

        /// <summary>部屋にいて、まだ試合を見ている。</summary>
        public bool IsPlaying(ulong id)
        {
            return members.Exists(member => member.Id == id && !member.IsWaiting);
        }

        // ---- 待っている間 ----

        /// <summary>自分のキャラクターを変えて、全員に知らせる。</summary>
        public void Choose(int index)
        {
            character = index;
            Report();
        }

        /// <summary>試合を終えて、ロビーに戻ってきた。</summary>
        public void Return()
        {
            Report();
        }

        private void Report()
        {
            if (IsHost) Update(OwnId, character);
            else
            {
                Packet packet = new Packet(PacketKind.Here);
                packet.WriteByte(character);
                link.Send(0, packet, true);
            }
        }

        private void Update(ulong id, int index)
        {
            Member member = members.Find(m => m.Id == id);
            if (member == null) return;
            member.Character = index;
            member.IsWaiting = true;
            Announce();
        }

        private void Announce()
        {
            Packet packet = new Packet(PacketKind.Members);
            packet.WriteByte(members.Count);
            foreach (Member member in members)
            {
                packet.WriteId(member.Id);
                packet.WriteByte(member.Character);
                packet.WriteByte(member.IsWaiting ? 1 : 0);
            }

            SendToAll(packet, true);
        }

        private void ReadMembers(Packet packet)
        {
            members.Clear();
            for (int count = packet.ReadByte(); count > 0; count--)
            {
                members.Add(new Member
                {
                    Id = packet.ReadId(), Character = packet.ReadByte(), IsWaiting = packet.ReadByte() != 0
                });
            }

            IsOpen = true;
            if (Match != null) Match.NoticeMembers();
        }

        // ---- 試合 ----

        /// <summary>部屋の主が、全員で試合を始める。</summary>
        public void Begin(MatchPlan plan)
        {
            Packet packet = new Packet(PacketKind.Begin);
            plan.Write(packet);
            SendToAll(packet, true);
            Start(plan);
        }

        private void Start(MatchPlan plan)
        {
            foreach (Member member in members) member.IsWaiting = false;
            Begun?.Invoke(plan);
        }

        public void SendToHost(Packet packet, bool reliable)
        {
            link.Send(0, packet, reliable);
        }

        /// <summary>部屋の主から、1人に送る。</summary>
        public void SendTo(ulong id, Packet packet, bool reliable)
        {
            link.Send(id, packet, reliable);
        }

        /// <summary>部屋の主から、ほかの全員に送る。</summary>
        public void SendToAll(Packet packet, bool reliable)
        {
            foreach (Member member in members)
            {
                if (member.Id != OwnId) link.Send(member.Id, packet, reliable);
            }
        }

        /// <summary>データが届いた。</summary>
        public void Receive(ulong from, Packet packet)
        {
            switch (packet.Kind)
            {
                case PacketKind.Here when IsHost:
                    Update(from, packet.ReadByte());
                    break;
                case PacketKind.Members when !IsHost:
                    ReadMembers(packet);
                    break;
                case PacketKind.Begin when !IsHost:
                    Start(MatchPlan.Read(packet));
                    break;
                default:
                    if (Match != null) Match.Receive(from, packet);
                    break;
            }
        }
    }
}
