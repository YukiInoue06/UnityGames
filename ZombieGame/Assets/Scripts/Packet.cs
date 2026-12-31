using System;
using UnityEngine;

namespace ZombieGame
{
    public enum PacketKind { Here, Members, Begin, World, Mine, Hit, Take }

    /// <summary>通信で送る、短いデータ。書いた順と同じ順に読む。どれも、見た目に困らない細かさに丸めて小さくする。</summary>
    public class Packet
    {
        /// <summary>1つに書ける大きさ (バイト)。これより大きいと、途中で分けられて届くのが遅くなる。</summary>
        public const int Capacity = 1200;

        private const int NoOne = byte.MaxValue;
        // 町の端までが収まる広さと、地面の高さの違いが収まる幅 (m)
        private const float HalfTown = 128f;
        private const float Lowest = -0.5f;
        private const float HeightStep = 0.005f;

        private int position;

        public Packet(PacketKind kind)
        {
            Data = new byte[Capacity];
            Kind = kind;
            WriteByte((int)kind);
        }

        /// <summary>届いたデータを読む。</summary>
        public Packet(byte[] data)
        {
            Data = data;
            Length = data.Length;
            Kind = (PacketKind)ReadByte();
        }

        public PacketKind Kind { get; }
        public byte[] Data { get; }
        public int Length { get; private set; }

        /// <summary>届いたデータを、最後まで読み終えた。</summary>
        public bool IsFinished => position >= Length;

        /// <summary>0〜255。</summary>
        public void WriteByte(int value)
        {
            Data[Length++] = (byte)value;
        }

        public int ReadByte()
        {
            return Data[position++];
        }

        /// <summary>0〜65535。</summary>
        public void WriteNumber(int value)
        {
            WriteByte(value & 255);
            WriteByte(value >> 8);
        }

        public int ReadNumber()
        {
            int low = ReadByte();
            return low | (ReadByte() << 8);
        }

        /// <summary>だれかの番号。だれでもなければ-1。</summary>
        public void WriteIndex(int index)
        {
            WriteByte(index < 0 ? NoOne : index);
        }

        public int ReadIndex()
        {
            int index = ReadByte();
            return index == NoOne ? -1 : index;
        }

        public void WriteFloat(float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            WriteNumber(bits & 65535);
            WriteNumber((bits >> 16) & 65535);
        }

        public float ReadFloat()
        {
            int low = ReadNumber();
            return BitConverter.Int32BitsToSingle(low | (ReadNumber() << 16));
        }

        public void WriteId(ulong id)
        {
            for (int i = 0; i < 64; i += 8) WriteByte((int)((id >> i) & 255));
        }

        public ulong ReadId()
        {
            ulong id = 0;
            for (int i = 0; i < 64; i += 8) id |= (ulong)ReadByte() << i;
            return id;
        }

        /// <summary>向き (度)。</summary>
        public void WriteAngle(float degrees)
        {
            WriteNumber(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 65536f) & 65535);
        }

        public float ReadAngle()
        {
            return ReadNumber() / 65536f * 360f;
        }

        /// <summary>町の中の位置。</summary>
        public void WritePosition(Vector3 place)
        {
            WriteNumber(ToSteps(place.x));
            WriteNumber(ToSteps(place.z));
            WriteByte(Mathf.Clamp(Mathf.RoundToInt((place.y - Lowest) / HeightStep), 0, 255));
        }

        public Vector3 ReadPosition()
        {
            float x = FromSteps(ReadNumber());
            float z = FromSteps(ReadNumber());
            return new Vector3(x, Lowest + ReadByte() * HeightStep, z);
        }

        private static int ToSteps(float place)
        {
            return Mathf.Clamp(Mathf.RoundToInt((place / HalfTown + 1f) * 32767.5f), 0, 65535);
        }

        private static float FromSteps(int steps)
        {
            return (steps / 32767.5f - 1f) * HalfTown;
        }
    }
}
