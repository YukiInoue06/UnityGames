using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// オンラインの試合の、始まりの決まりごと。だれがどこから始めるかと、町にいる全員の見た目。
    /// 部屋の主が決めて、全員に配る。町にいる者の並びは、どの端末でも同じになるように、立っている場所の順にする。
    /// </summary>
    public class MatchPlan
    {
        // 見た目の番号は、体の種類と服の番号を1つにまとめて送る
        private const int LookBase = 16;

        private MatchPlan() { }

        /// <summary>遊ぶ人。部屋の主が最初。</summary>
        public ulong[] Players { get; private set; }

        /// <summary>遊ぶ人のキャラクターが、一覧の何番目か。</summary>
        public int[] Characters { get; private set; }

        /// <summary>2人目からの遊ぶ人が、何番目の敵ゾンビに代わって、その場所から始めるか。</summary>
        public int[] Starts { get; private set; }

        /// <summary>ガスがどこへ向かってせまくなるかを決める番号。</summary>
        public int GasSeed { get; private set; }

        /// <summary>落ちている物を、どこに置くかを決める番号。</summary>
        public int ItemSeed { get; private set; }

        public int[] ZombieLooks { get; private set; }
        public int[] HumanLooks { get; private set; }

        public static MatchPlan Make(IReadOnlyList<Room.Member> members, Health player)
        {
            List<Health> zombies = FindOthers(Team.Zombie, player);
            List<Health> humans = FindOthers(Team.Human, player);
            MatchPlan plan = new MatchPlan
            {
                Players = new ulong[members.Count],
                Characters = new int[members.Count],
                Starts = ChooseStarts(members.Count - 1, player, zombies),
                GasSeed = Random.Range(0, ushort.MaxValue),
                ItemSeed = Random.Range(0, ushort.MaxValue),
                ZombieLooks = new int[zombies.Count],
                HumanLooks = new int[humans.Count]
            };
            for (int i = 0; i < members.Count; i++)
            {
                plan.Players[i] = members[i].Id;
                plan.Characters[i] = members[i].Character;
            }

            for (int i = 0; i < zombies.Count; i++)
            {
                ZombieBody body = zombies[i].GetComponent<ZombieBody>();
                plan.ZombieLooks[i] = body.Index * LookBase + body.Outfit;
            }

            for (int i = 0; i < humans.Count; i++)
            {
                BodyLook look = humans[i].GetComponent<BodyLook>();
                plan.HumanLooks[i] = look.Index * LookBase + look.Outfit;
            }

            return plan;
        }

        /// <summary>プレイヤーを除いた、ゾンビか人間の全員。立っている場所の順に並べる。</summary>
        public static List<Health> FindOthers(Team team, Health player)
        {
            List<Health> found = new List<Health>();
            foreach (Health health in Health.All)
            {
                if (health != player && health.Team == team) found.Add(health);
            }

            found.Sort((a, b) =>
            {
                Vector3 p = a.transform.position;
                Vector3 q = b.transform.position;
                return p.x != q.x ? p.x.CompareTo(q.x) : p.z.CompareTo(q.z);
            });
            return found;
        }

        // いきなり出会わないように、もう決まった人たちからいちばん遠い場所を、順に選ぶ
        private static int[] ChooseStarts(int count, Health player, List<Health> zombies)
        {
            List<Vector3> taken = new List<Vector3> { player.transform.position };
            int[] starts = new int[count];
            for (int i = 0; i < count; i++)
            {
                float farthest = -1f;
                for (int k = 0; k < zombies.Count; k++)
                {
                    float nearest = float.PositiveInfinity;
                    foreach (Vector3 place in taken)
                        nearest = Mathf.Min(nearest, (zombies[k].transform.position - place).magnitude);
                    if (nearest <= farthest) continue;
                    farthest = nearest;
                    starts[i] = k;
                }

                taken.Add(zombies[starts[i]].transform.position);
            }

            return starts;
        }

        public static void Dress(ZombieBody body, int look)
        {
            body.Become(look / LookBase, look % LookBase);
        }

        public static void Dress(BodyLook body, int look)
        {
            body.Become(look / LookBase, look % LookBase);
        }

        public void Write(Packet packet)
        {
            packet.WriteByte(Players.Length);
            foreach (ulong id in Players) packet.WriteId(id);
            WriteAll(packet, Characters);
            WriteAll(packet, Starts);
            packet.WriteNumber(GasSeed);
            packet.WriteNumber(ItemSeed);
            WriteAll(packet, ZombieLooks);
            WriteAll(packet, HumanLooks);
        }

        public static MatchPlan Read(Packet packet)
        {
            ulong[] players = new ulong[packet.ReadByte()];
            for (int i = 0; i < players.Length; i++) players[i] = packet.ReadId();
            return new MatchPlan
            {
                Players = players,
                Characters = ReadAll(packet),
                Starts = ReadAll(packet),
                GasSeed = packet.ReadNumber(),
                ItemSeed = packet.ReadNumber(),
                ZombieLooks = ReadAll(packet),
                HumanLooks = ReadAll(packet)
            };
        }

        private static void WriteAll(Packet packet, int[] values)
        {
            packet.WriteByte(values.Length);
            foreach (int value in values) packet.WriteByte(value);
        }

        private static int[] ReadAll(Packet packet)
        {
            int[] values = new int[packet.ReadByte()];
            for (int i = 0; i < values.Length; i++) values[i] = packet.ReadByte();
            return values;
        }
    }
}
