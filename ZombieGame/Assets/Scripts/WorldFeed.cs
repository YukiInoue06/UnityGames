using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 部屋の主が、ほかの1人に送る町の様子。いつも全員の様子を送ると、通信の量がとても多くなる。
    /// そこで、その人の近くで動いている者と、攻撃を始めたり倒れたりした者だけをすぐに送り、ほかは順番に少しずつ送る。
    /// </summary>
    public class WorldFeed
    {
        // 順番が全員を一回りするまでの時間 (秒)。届かなかったデータがあっても、この間に正しくなる
        private const float RoundTime = 2f;
        // すぐに送ることがなくても、これより長くは黙らない (秒)
        private const float MaxSilence = 0.2f;

        private readonly SentState[] sent;
        private readonly bool[] news;
        private readonly List<Packet> packets = new List<Packet>();
        private float lastTime = float.NegativeInfinity;
        private int next;    // 次に順番が来る者
        private float turns; // 前に送ってから、何人の順番が来たか

        /// <summary>送る相手が見ている者の番号と、そのまわりの、見えるか聞こえるかもしれない広さ (m)。</summary>
        public int Watched { get; set; }
        public float Reach { get; set; } = 24f;

        public WorldFeed(int count, int watched)
        {
            sent = new SentState[count];
            news = new bool[count];
            Watched = watched;
        }

        /// <summary>
        /// 今送るデータを作る。まだ送らなくてよければ空。everythingなら、全員の様子を送る。
        /// 1つに入りきらなければ、同じ時刻のデータをいくつかに分ける。
        /// </summary>
        public IReadOnlyList<Packet> Make(CharacterState[] states, float now, bool everything)
        {
            packets.Clear();
            everything |= lastTime == float.NegativeInfinity;
            bool urgent = everything || now - lastTime >= MaxSilence;
            Vector3 center = states[Watched].Position;
            for (int i = 0; i < states.Length; i++)
            {
                news[i] = sent[i].IsNews(states[i], sent[i].IsNear(states[i], center, Reach));
                urgent |= news[i];
            }

            if (!urgent) return packets;

            turns = everything ? states.Length : Mathf.Min(turns + (now - lastTime) / RoundTime * states.Length, states.Length);
            lastTime = now;
            int due = (int)turns;
            turns -= due;
            Packet packet = Open(now);
            for (int i = 0; i < states.Length; i++)
            {
                bool turn = (i - next + states.Length) % states.Length < due;
                if (!turn && !news[i]) continue;
                CharacterState state = states[i];
                state.HasLife = turn || sent[i].HasNewLife(state);
                if (packet.Length + 1 + CharacterState.LargestSize > Packet.Capacity) packet = Open(now);
                packet.WriteIndex(i);
                state.Write(packet);
                sent[i].Keep(states[i]);
            }

            next = (next + due) % states.Length;
            return packets;
        }

        private Packet Open(float now)
        {
            Packet packet = new Packet(PacketKind.World);
            packet.WriteFloat(now);
            packets.Add(packet);
            return packet;
        }
    }
}
