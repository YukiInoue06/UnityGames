using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieGame
{
    /// <summary>
    /// オンラインの1試合。部屋の主の端末が、ほかのゾンビと人間を動かし、全員の体力を決めて、町の様子を配る。
    /// ほかの人の端末は、自分のゾンビだけを動かして、していることを部屋の主に送る。
    /// 当たったかどうかは、見えていたとおりになるように、遊んでいる本人の画面で決める。
    /// 自分が攻撃したときも、敵ゾンビや人間に攻撃されたときも、自分の画面で決まる。
    /// </summary>
    [DefaultExecutionOrder(-50)] // 時計を進めてから、ほかの端末の者を動かす
    public class OnlineMatch : MonoBehaviour
    {
        // 町の様子と、自分の様子を送る間隔 (秒)
        private const float SendInterval = 1f / 12f;
        // 何もしていなくても、これより長くは黙らない (秒)
        private const float MaxSilence = 1f;
        // 足音が聞こえる広さ (m)。画面に映る広さがこれより狭くても、ここまでは知らせてもらう
        private const float HearingDistance = 14f;

        private readonly List<OnlineBody> bodies = new List<OnlineBody>();
        private readonly Dictionary<GameObject, int> indices = new Dictionary<GameObject, int>();

        private Room room;
        private MatchPlan plan;
        private PlaybackClock[] clocks; // 部屋の主なら遊ぶ人ごとに1つ、ほかの人なら先頭の1つだけを使う
        private WorldFeed[] feeds;      // 部屋の主が、遊ぶ人ごとに送るもの
        private Camera view;
        private SentState mine;         // 部屋の主に送った、自分の様子
        private float mineTime = float.NegativeInfinity;
        private int sentWatched = -1;
        private int sentReach;
        private GameObject rival;       // 遊ぶ人が抜けた後の、敵ゾンビの手本
        private float startTime;
        private float nextSendTime;
        private float worldTime = float.NegativeInfinity; // 最後に受け取った町の様子の、送られた時刻
        private bool told; // 決着がついたことを、全員に送り終えた

        /// <summary>今しているオンラインの試合。1人で遊んでいるときはnull。</summary>
        public static OnlineMatch Current { get; private set; }

        /// <summary>体力と、吸い取り終わりを決める端末ならtrue。1人で遊んでいるときも、いつもtrue。</summary>
        public static bool IsReferee => Current == null || Current.IsHost;

        public bool IsHost => room.IsHost;

        /// <summary>遊ぶ人の中で、自分が何番目か。</summary>
        public int OwnSlot { get; private set; }

        /// <summary>始まってからの時間 (秒)。部屋の主の時計で数え、ほかの端末では、町の様子と同じだけ遅らせる。</summary>
        public float Elapsed => IsHost ? Time.time - startTime : clocks[0].Time;

        /// <summary>Elapsedが使える。部屋の主でない端末では、町の様子が初めて届くまでfalse。</summary>
        public bool HasClock => !float.IsNegativeInfinity(Elapsed);

        public int GasSeed => plan.GasSeed;
        public int ItemSeed => plan.ItemSeed;

        /// <summary>この画面で見ている者の番号。倒れて、ほかのゾンビを見て回るときに変わる。</summary>
        public int Watched { get; set; }

        /// <summary>町にいる全員。遊ぶ人、敵ゾンビ、人間の順。どの端末でも、同じ者が同じ番号になる。</summary>
        public IReadOnlyList<OnlineBody> Bodies => bodies;

        /// <summary>ゾンビが最後の1体になったか、遊ぶ人が全員倒れた。</summary>
        public bool IsOver
        {
            get
            {
                int zombies = 0;
                int players = 0;
                foreach (OnlineBody body in bodies)
                {
                    if (body.Health.IsDead || body.Health.Team != Team.Zombie) continue;
                    zombies++;
                    if (body.IsPlayer) players++;
                }

                return zombies <= 1 || players == 0;
            }
        }

        /// <summary>計画のとおりに、全員の場所と見た目を決める。まだだれも動き出していないときに呼ぶ。</summary>
        public static OnlineMatch Begin(Room room, MatchPlan plan, Health player)
        {
            OnlineMatch match = new GameObject(nameof(OnlineMatch)).AddComponent<OnlineMatch>();
            match.Prepare(room, plan, player);
            return match;
        }

        private void Prepare(Room joined, MatchPlan matchPlan, Health player)
        {
            Current = this;
            startTime = Time.time;
            room = joined;
            room.Match = this;
            plan = matchPlan;
            OwnSlot = System.Array.IndexOf(plan.Players, room.OwnId);
            Watched = OwnSlot;
            view = Camera.main;

            List<Health> zombies = MatchPlan.FindOthers(Team.Zombie, player);
            List<Health> humans = MatchPlan.FindOthers(Team.Human, player);
            for (int i = 0; i < zombies.Count; i++)
                MatchPlan.Dress(zombies[i].GetComponent<ZombieBody>(), plan.ZombieLooks[i]);
            for (int i = 0; i < humans.Count; i++)
                MatchPlan.Dress(humans[i].GetComponent<BodyLook>(), plan.HumanLooks[i]);

            clocks = new PlaybackClock[plan.Players.Length];
            for (int i = 0; i < clocks.Length; i++) clocks[i] = new PlaybackClock(SendInterval);

            PlacePlayers(player, zombies);
            for (int i = 0; i < zombies.Count; i++)
            {
                if (System.Array.IndexOf(plan.Starts, i) >= 0) continue;
                if (rival == null) rival = zombies[i].gameObject;
                Add(zombies[i], false, IsHost ? null : clocks[0]);
            }

            foreach (Health human in humans) Add(human, false, IsHost ? null : clocks[0]);
            if (!IsHost) return;
            feeds = new WorldFeed[plan.Players.Length];
            for (int i = 0; i < feeds.Length; i++) feeds[i] = new WorldFeed(bodies.Count, i);
        }

        // 自分は、いつものプレイヤーを使う。ほかの人は、その人数だけ敵ゾンビに代わってもらう
        private void PlacePlayers(Health player, List<Health> zombies)
        {
            Vector3[] places = new Vector3[plan.Players.Length];
            places[0] = player.transform.position;
            for (int i = 1; i < places.Length; i++) places[i] = zombies[plan.Starts[i - 1]].transform.position;

            int used = 0;
            for (int i = 0; i < places.Length; i++)
            {
                bool own = i == OwnSlot;
                Health health = own ? player : zombies[plan.Starts[used++]];
                health.GetComponent<ZombieBody>().Become(plan.Characters[i], 0);
                Place(health, places[i]);
                OnlineBody body = Add(health, true, own ? null : clocks[IsHost ? i : 0]);
                if (!own) body.LearnFrom(player.gameObject);
            }
        }

        // 有効なままのCharacterControllerは、外から位置を変えても、元の場所に戻してしまうことがある
        private static void Place(Health health, Vector3 position)
        {
            CharacterController controller = health.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            health.transform.position = position;
            if (controller != null) controller.enabled = true;
        }

        private OnlineBody Add(Health health, bool isPlayer, PlaybackClock clock)
        {
            OnlineBody body = health.gameObject.AddComponent<OnlineBody>();
            indices[health.gameObject] = bodies.Count;
            bodies.Add(body);
            body.Join(this, isPlayer, clock);
            return body;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (room != null && room.Match == this) room.Match = null;
        }

        /// <summary>だれかの番号。だれでもなければ-1。</summary>
        public int IndexOf(Component someone)
        {
            return someone != null && indices.TryGetValue(someone.gameObject, out int index) ? index : -1;
        }

        public Health HealthOf(int index)
        {
            return index >= 0 && index < bodies.Count ? bodies[index].Health : null;
        }

        /// <summary>結果に出す、ゾンビの呼び名。</summary>
        public string NameOf(OnlineBody body)
        {
            string character = body.GetComponent<ZombieBody>().Character.Name;
            int slot = bodies.IndexOf(body);
            if (slot == OwnSlot) return Words.OwnZombie.With(character);
            return slot < plan.Players.Length && body.IsPlayer ? $"P{slot + 1} ({character})" : Words.ComputerZombie.With(character);
        }

        // ---- 当たったかどうか ----

        /// <summary>
        /// 当たった攻撃を、この端末で決めてよいならtrue。
        /// 部屋の主でない人の画面で決まったときは、先に当たったように見せて、部屋の主に知らせる。
        /// </summary>
        public bool Judge(Health victim, int damage, Health attacker)
        {
            int victimIndex = IndexOf(victim);
            int attackerIndex = IndexOf(attacker);
            if (victimIndex < 0 || attackerIndex < 0) return false;

            bool decides = attackerIndex == OwnSlot
                || (!bodies[attackerIndex].IsPlayer
                    && (victimIndex == OwnSlot || (IsHost && !bodies[victimIndex].IsPlayer)));
            if (!decides || IsHost) return decides;

            victim.Foresee(damage, attacker);
            Packet packet = new Packet(PacketKind.Hit);
            packet.WriteIndex(victimIndex);
            packet.WriteIndex(attackerIndex);
            packet.WriteNumber(damage);
            room.SendToHost(packet, true);
            return false;
        }

        // ---- 落ちている物 ----

        /// <summary>
        /// この端末で、takerがitem番目の物を手に入れた。部屋の主なら、それで決まりなので、全員に知らせる。
        /// ほかの人は、自分のゾンビが触れたときだけ、部屋の主に知らせる。
        /// </summary>
        public void TellTaken(int item, Health taker)
        {
            int index = IndexOf(taker);
            Packet packet = new Packet(PacketKind.Take);
            packet.WriteIndex(item);
            packet.WriteIndex(index);
            if (IsHost) room.SendToAll(packet, true);
            else if (index == OwnSlot) room.SendToHost(packet, true);
        }

        // ---- やりとり ----

        private void Update()
        {
            float now = Time.time;
            foreach (PlaybackClock clock in clocks) clock.Advance(now, Time.deltaTime);
        }

        // 全員が動き終わった後の様子を送る
        private void LateUpdate()
        {
            if (IsHost && !told && IsOver)
            {
                // この後で部屋の主がロビーに戻っても、全員の画面で決着がつくように、確かに届ける
                told = true;
                SendWorld(true);
            }

            if (Time.time < nextSendTime) return;
            nextSendTime = Mathf.Max(nextSendTime + SendInterval, Time.time + SendInterval * 0.5f);
            if (IsHost) SendWorld(false);
            else SendMine();
        }

        private void SendWorld(bool isLast)
        {
            CharacterState[] states = new CharacterState[bodies.Count];
            for (int i = 0; i < states.Length; i++) states[i] = bodies[i].Capture();
            for (int i = 0; i < plan.Players.Length; i++)
            {
                if (i == OwnSlot || !room.IsPlaying(plan.Players[i])) continue;
                foreach (Packet packet in feeds[i].Make(states, Elapsed, isLast)) room.SendTo(plan.Players[i], packet, isLast);
            }
        }

        private void SendMine()
        {
            CharacterState state = bodies[OwnSlot].Capture();
            state.HasLife = false;
            int reach = Mathf.CeilToInt(Reach());
            if (!mine.IsNews(state, true) && Watched == sentWatched && reach == sentReach
                && Time.time - mineTime < MaxSilence) return;

            mine.Keep(state);
            mineTime = Time.time;
            sentWatched = Watched;
            sentReach = reach;
            Packet packet = new Packet(PacketKind.Mine);
            packet.WriteFloat(Time.time);
            packet.WriteIndex(Watched);
            packet.WriteByte(reach);
            state.Write(packet);
            room.SendToHost(packet, false);
        }

        // 画面のまん中から角までの、地面の上での距離。その外に体のはしが映ることもあるので、少し足す
        private float Reach()
        {
            float across = view.orthographicSize * view.aspect;
            float deep = view.orthographicSize / Mathf.Sin(view.transform.eulerAngles.x * Mathf.Deg2Rad);
            return Mathf.Clamp(Mathf.Sqrt(across * across + deep * deep) + 2f, HearingDistance, 255f);
        }

        /// <summary>試合のデータが届いた。</summary>
        public void Receive(ulong from, Packet packet)
        {
            switch (packet.Kind)
            {
                case PacketKind.World when !IsHost:
                    ReceiveWorld(packet);
                    break;
                case PacketKind.Mine when IsHost:
                    int slot = System.Array.IndexOf(plan.Players, from);
                    if (slot < 0 || !bodies[slot].IsRemote) break;
                    float time = packet.ReadFloat();
                    clocks[slot].Receive(time, Time.time);
                    feeds[slot].Watched = Mathf.Clamp(packet.ReadIndex(), 0, bodies.Count - 1);
                    feeds[slot].Reach = packet.ReadByte();
                    bodies[slot].Receive(CharacterState.Read(packet, time));
                    break;
                case PacketKind.Hit when IsHost:
                    Health victim = HealthOf(packet.ReadIndex());
                    Health attacker = HealthOf(packet.ReadIndex());
                    if (victim != null) victim.Hurt(packet.ReadNumber(), attacker);
                    break;
                case PacketKind.Take:
                    ItemField.Current.Take(packet.ReadIndex(), HealthOf(packet.ReadIndex()));
                    break;
            }
        }

        private void ReceiveWorld(Packet packet)
        {
            float time = packet.ReadFloat();
            if (time < worldTime) return; // 追い越されて、遅れて届いた。同じ時刻なら、分けて送られた続き
            worldTime = time;
            clocks[0].Receive(time, Time.time);
            while (!packet.IsFinished)
            {
                OnlineBody body = bodies[packet.ReadIndex()];
                CharacterState state = CharacterState.Read(packet, time);
                if (body.IsRemote) body.Receive(state);
                else body.TakeLife(state); // 自分の体力は、遅らせずにすぐ合わせる
            }
        }

        // ---- 人の出入り ----

        /// <summary>部屋の人が変わった。いなくなった人のゾンビは、敵ゾンビとして動き続ける。</summary>
        public void NoticeMembers()
        {
            for (int i = 0; i < plan.Players.Length; i++)
            {
                if (!bodies[i].IsPlayer || room.Has(plan.Players[i])) continue;
                if (IsHost) bodies[i].TakeOver(rival);
                else bodies[i].IsPlayer = false;
            }
        }

        /// <summary>部屋の主とのつながりが切れた。続けられないので、ロビーに戻る。</summary>
        public void Lose()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
