using UnityEngine;

namespace ZombieGame
{
    /// <summary>始めた動き。TakeBladeとTakeGunは、近接武器と銃への持ち替え。</summary>
    public enum ActionKind { None, Claw, Leap, Skill, Shoot, TakeBlade, TakeGun }

    /// <summary>オンラインの試合で、ある時刻に1人がどうしているか。相手の画面では、これをたどって同じ動きをさせる。</summary>
    public struct CharacterState
    {
        // 送るデータの、最初の1バイトの使い方。下の3ビットは攻撃の種類
        private const int KindBits = 7;
        private const int DrainingBit = 8;
        private const int FocusBit = 16;
        private const int FoodBit = 32;
        private const int GoneBit = 64;
        private const int LifeBit = 128;
        private const float AgeStep = 0.01f;
        /// <summary>1人分を書いたときの、いちばん長い場合の長さ (バイト)。</summary>
        public const int LargestSize = 22;

        // これより小さい違いは、動いたうちに入れない (m、度)
        private const float SamePlace = 0.01f;
        private const float SameYaw = 2f;

        /// <summary>送った人の時計での時刻 (秒)。</summary>
        public float Time;

        public Vector3 Position;
        public float Yaw;

        /// <summary>しているか、終えたばかりの攻撃。始めるたびに、ActionNumberが1つ増える (255の次は0)。</summary>
        public ActionKind Action;
        public int ActionNumber;

        /// <summary>攻撃を始めてから、Timeまでの時間 (秒)。</summary>
        public float ActionAge;

        /// <summary>攻撃でねらっている相手の番号と、攻撃の向き。いなければ-1。</summary>
        public int Target;
        public float Direction;

        /// <summary>気にしている相手と、吸い取ろうとしている体の番号。いなければ-1。</summary>
        public int Focus;
        public int Food;
        public bool IsDraining;

        /// <summary>吸い取られて、消えた。</summary>
        public bool IsGone;

        /// <summary>ここから下の、部屋の主が決めることも入っている。</summary>
        public bool HasLife;

        public int Health;

        /// <summary>これまでに攻撃を受けた回数 (255の次は0) と、最後に攻撃してきた相手の番号。</summary>
        public int Hits;
        public int Attacker;

        /// <summary>ゾンビなら、これまでにもらった経験値の合計。人間なら、吸い取られた割合 (0〜255)。</summary>
        public int Eaten;

        /// <summary>これまでに吸い取った人数 (255の次は0)。</summary>
        public int Meals;

        /// <summary>前の様子の後で、新しい攻撃を始めた。</summary>
        public bool HasBegun(CharacterState before)
        {
            return Action != ActionKind.None && ActionNumber != before.ActionNumber;
        }

        /// <summary>前の様子の後で、倒れたか、消えた。</summary>
        public bool HasFallen(CharacterState before)
        {
            return HasLife && (IsGone != before.IsGone || Health == 0 != (before.Health == 0));
        }

        public bool LooksLike(CharacterState other)
        {
            return (Position - other.Position).sqrMagnitude < SamePlace * SamePlace
                && Mathf.Abs(Mathf.DeltaAngle(Yaw, other.Yaw)) < SameYaw
                && Focus == other.Focus && Food == other.Food && IsDraining == other.IsDraining;
        }

        public bool SharesLife(CharacterState other)
        {
            return !HasLife
                || (Health == other.Health && Hits == other.Hits && Attacker == other.Attacker
                    && Eaten == other.Eaten && Meals == other.Meals && IsGone == other.IsGone);
        }

        public void Write(Packet packet)
        {
            packet.WriteByte((int)Action
                | (IsDraining ? DrainingBit : 0) | (Focus >= 0 ? FocusBit : 0)
                | (Food >= 0 ? FoodBit : 0) | (IsGone ? GoneBit : 0) | (HasLife ? LifeBit : 0));
            packet.WritePosition(Position);
            packet.WriteAngle(Yaw);
            if (Action != ActionKind.None)
            {
                packet.WriteByte(ActionNumber);
                packet.WriteByte(Mathf.Clamp(Mathf.RoundToInt(ActionAge / AgeStep), 0, 255));
                packet.WriteIndex(Target);
                packet.WriteAngle(Direction);
            }

            if (Focus >= 0) packet.WriteIndex(Focus);
            if (Food >= 0) packet.WriteIndex(Food);
            if (!HasLife) return;
            packet.WriteNumber(Health);
            packet.WriteByte(Hits);
            packet.WriteIndex(Attacker);
            packet.WriteNumber(Eaten);
            packet.WriteByte(Meals);
        }

        public static CharacterState Read(Packet packet, float time)
        {
            int bits = packet.ReadByte();
            CharacterState state = new CharacterState
            {
                Time = time,
                Action = (ActionKind)(bits & KindBits),
                IsDraining = (bits & DrainingBit) != 0,
                IsGone = (bits & GoneBit) != 0,
                HasLife = (bits & LifeBit) != 0,
                Position = packet.ReadPosition(),
                Yaw = packet.ReadAngle(),
                Target = -1
            };
            if (state.Action != ActionKind.None)
            {
                state.ActionNumber = packet.ReadByte();
                state.ActionAge = packet.ReadByte() * AgeStep;
                state.Target = packet.ReadIndex();
                state.Direction = packet.ReadAngle();
            }

            state.Focus = (bits & FocusBit) != 0 ? packet.ReadIndex() : -1;
            state.Food = (bits & FoodBit) != 0 ? packet.ReadIndex() : -1;
            state.Attacker = -1;
            if (!state.HasLife) return state;
            state.Health = packet.ReadNumber();
            state.Hits = packet.ReadByte();
            state.Attacker = packet.ReadIndex();
            state.Eaten = packet.ReadNumber();
            state.Meals = packet.ReadByte();
            return state;
        }
    }
}
