using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 立っている所から、どの向きに、どこまで見えるかの地図。頭が隠れる高さの壁や大きな物が、その向こうを見えなくする。
    /// 低い壁や車の向こうは見える。木の幹や街灯のような細い柱と、壁ぎわの棚も、さえぎらない。
    /// </summary>
    public class SightMap
    {
        /// <summary>まわりをいくつの向きに分けるか。2の累乗にする。</summary>
        public const int Directions = 2048;

        // この高さ (m) をふさぐ物だけが、立っている者の頭を隠す
        private const float HideHeight = 1.65f;
        // 何にもさえぎられない向きの、見える距離 (m)。画面に映る範囲よりずっと遠くにする
        private const float Endless = 1000f;
        // 壁の角のように、これより近い (m) 物どうしは、つながった1つの物として扱う
        private const float JoinGap = 0.01f;
        // 自分より高い壁がこれより近い (m) 物は、後ろに隠れられないので、さえぎらない
        private const float WallGap = 0.3f;

        // 上から見た箱
        private struct Blocker
        {
            public Vector2 Center;
            public Vector2 Right; // 箱の横の向き
            public Vector2 Half;  // 横と縦の、半分の長さ
            public float Top;     // 上の面の高さ

            public Vector2 Forward => new Vector2(-Right.y, Right.x);

            // margin (m) だけ広げた箱に、pointが入っているか
            public bool Contains(Vector2 point, float margin)
            {
                Vector2 offset = point - Center;
                return Mathf.Abs(Vector2.Dot(offset, Right)) <= Half.x + margin
                    && Mathf.Abs(Vector2.Dot(offset, Forward)) <= Half.y + margin;
            }
        }

        private readonly List<Blocker> blockers = new List<Blocker>();
        private readonly Vector2[] directions = new Vector2[Directions];
        private Vector2 eye;

        /// <summary>
        /// 向きごとの、見える距離 (m)。xはさえぎる物の手前まで、yは向こう側まで。さえぎる物そのものは見えることにする。
        /// </summary>
        public Vector2[] Reach { get; } = new Vector2[Directions];

        /// <summary>boxesは動かない物だけにする。傾いた箱は使えない。</summary>
        public SightMap(IEnumerable<BoxCollider> boxes)
        {
            for (int i = 0; i < Directions; i++)
            {
                float turn = (i + 0.5f) / Directions;
                float x = turn < 0.5f ? 1f - 4f * turn : 4f * turn - 3f;
                float y = turn < 0.5f ? 1f - Mathf.Abs(x) : Mathf.Abs(x) - 1f;
                directions[i] = new Vector2(x, y).normalized;
            }

            List<Blocker> tall = new List<Blocker>();
            foreach (BoxCollider box in boxes)
            {
                Transform place = box.transform;
                Vector3 center = place.TransformPoint(box.center);
                Vector3 half = Vector3.Scale(box.size, place.lossyScale) * 0.5f;
                if (Mathf.Abs(center.y - HideHeight) >= half.y) continue;
                tall.Add(new Blocker
                {
                    Center = Flat(center),
                    Right = Flat(place.right),
                    Half = new Vector2(half.x, half.z),
                    Top = center.y + half.y
                });
            }

            foreach (Blocker blocker in tall)
            {
                if (!IsByWall(blocker, tall)) blockers.Add(blocker);
            }
        }

        /// <summary>fromに立って見まわし、地図を作り直す。</summary>
        public void Look(Vector3 from)
        {
            eye = Flat(from);
            Array.Fill(Reach, new Vector2(Endless, Endless));
            foreach (Blocker blocker in blockers) Cover(blocker, false);

            bool joined;
            do
            {
                joined = false;
                foreach (Blocker blocker in blockers) joined |= Cover(blocker, true);
            }
            while (joined);
        }

        /// <summary>最後に見まわした所から、pointが見えるかどうか。高さは考えない。</summary>
        public bool CanSee(Vector3 point)
        {
            Vector2 offset = Flat(point) - eye;
            return offset.magnitude <= Reach[(int)(TurnOf(offset) * Directions) % Directions].y;
        }

        // 4つの面のどれかが、自分より高い物のすぐそばにあるか
        private static bool IsByWall(in Blocker low, List<Blocker> tall)
        {
            Vector2 side = low.Right * low.Half.x;
            Vector2 front = low.Forward * low.Half.y;
            foreach (Blocker high in tall)
            {
                if (high.Top <= low.Top) continue;
                if (high.Contains(low.Center + side, WallGap) || high.Contains(low.Center - side, WallGap)
                    || high.Contains(low.Center + front, WallGap) || high.Contains(low.Center - front, WallGap)) return true;
            }

            return false;
        }

        // blockerがさえぎる向きをすべて調べる。joinなら、もう見えている物につながっているときだけ、見える距離を伸ばす
        private bool Cover(in Blocker blocker, bool join)
        {
            if (blocker.Contains(eye, 0f)) return false;
            Vector2 forward = blocker.Forward;
            Vector2 offset = blocker.Center - eye;
            float x = Vector2.Dot(offset, blocker.Right);
            float y = Vector2.Dot(offset, forward);

            // 箱の外からは、4つの角が必ず半周より狭い範囲に収まる
            float middle = TurnOf(offset);
            float from = 0f;
            float to = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 corner = offset + blocker.Right * (i % 2 == 0 ? blocker.Half.x : -blocker.Half.x)
                    + forward * (i < 2 ? blocker.Half.y : -blocker.Half.y);
                float turn = TurnOf(corner) - middle;
                turn -= Mathf.Round(turn);
                from = Mathf.Min(from, turn);
                to = Mathf.Max(to, turn);
            }

            bool changed = false;
            int last = Mathf.FloorToInt((middle + to) * Directions - 0.5f);
            for (int i = Mathf.CeilToInt((middle + from) * Directions - 0.5f); i <= last; i++)
            {
                int index = i & (Directions - 1);
                Vector2 direction = directions[index];
                float enter = 0f;
                float leave = Endless;
                Cross(x, blocker.Half.x, Vector2.Dot(direction, blocker.Right), ref enter, ref leave);
                Cross(y, blocker.Half.y, Vector2.Dot(direction, forward), ref enter, ref leave);
                if (enter >= leave) continue;

                Vector2 reach = Reach[index];
                if (!join)
                {
                    if (enter < reach.x) Reach[index] = new Vector2(enter, leave);
                }
                else if (enter <= reach.y + JoinGap && leave > reach.y)
                {
                    Reach[index] = new Vector2(reach.x, leave);
                    changed = true;
                }
            }

            return changed;
        }

        // 箱を1つの軸で見て、入る距離と出る距離をせばめる。centerは目から箱のまん中まで、speedは1m進む間に軸の向きに進む長さ
        private static void Cross(float center, float half, float speed, ref float enter, ref float leave)
        {
            if (Mathf.Abs(speed) < 1e-6f)
            {
                if (Mathf.Abs(center) > half) leave = 0f;
                return;
            }

            float a = (center - half) / speed;
            float b = (center + half) / speed;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            leave = Mathf.Min(leave, Mathf.Max(a, b));
        }

        // 向きを、1周で0から1まで増える数にする。角度と違って割り算だけで求まる。Sight.hlslと同じ式にする
        private static float TurnOf(Vector2 offset)
        {
            float size = Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
            float x = size > 0f ? offset.x / size : 1f;
            return offset.y >= 0f ? 0.25f - 0.25f * x : 0.75f + 0.25f * x;
        }

        private static Vector2 Flat(Vector3 point)
        {
            return new Vector2(point.x, point.z);
        }
    }
}
