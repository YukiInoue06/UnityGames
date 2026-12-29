using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// プレイヤーから見て、壁や大きな物の向こうに隠れている者を、画面に描かないようにする。
    /// 低い壁や車のように、頭が見える高さの物には隠れられない。
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerSight : MonoBehaviour
    {
        private const float EyeHeight = 1.5f;
        private const float HeadHeight = 1.6f;
        private const float ShoulderHeight = 1.4f;
        // 体のまん中から肩までの幅 (m)。角から肩だけ出ていても、見えることにする
        private const float ShoulderWidth = 0.3f;
        // 人数が多いので、全員を何フレームかに分けて調べる
        private const int Turns = 4;
        // 物の端を通るときにちらつかないように、隠れてからもこの間 (秒) は描いておく
        private const float KeepTime = 0.2f;

        private class Other
        {
            public Health Health;
            public Renderer[] Parts; // 体と、手に持っている物
            public float LastSeenTime = float.NegativeInfinity;
        }

        private static PlayerSight current;

        private readonly List<Other> others = new List<Other>();
        private Health self;
        private int turn;

        private Vector3 Eye => transform.position + Vector3.up * EyeHeight;

        /// <summary>プレイヤーから見える所かどうか。飛んでいる弾のように、体のない物に使う。</summary>
        public static bool CanSee(Vector3 point)
        {
            return current == null || !IsBlocked(current.Eye, point);
        }

        private void Awake()
        {
            current = this;
        }

        private void Start()
        {
            self = GetComponent<Health>();
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health health = Health.All[i];
                if (health == self) continue;
                Other other = new Other { Health = health, Parts = health.GetComponentsInChildren<Renderer>() };
                others.Add(other);
                Look(other);
            }
        }

        // 全員が動き終わった後の位置で調べる
        private void LateUpdate()
        {
            turn = (turn + 1) % Turns;
            for (int i = turn; i < others.Count; i += Turns)
            {
                if (others[i].Health.isActiveAndEnabled) Look(others[i]);
            }
        }

        private void Look(Other other)
        {
            if (CanSee(other.Health)) other.LastSeenTime = Time.time;
            bool hidden = Time.time - other.LastSeenTime > KeepTime;
            if (hidden == other.Health.IsHidden) return;

            other.Health.IsHidden = hidden;
            foreach (Renderer part in other.Parts) part.enabled = !hidden;
        }

        // 頭か、どちらかの肩が見えればよい
        private bool CanSee(Health other)
        {
            Vector3 eye = Eye;
            Vector3 feet = other.transform.position;
            if (!IsBlocked(eye, feet + Vector3.up * HeadHeight)) return true;

            Vector3 side = Vector3.Cross(Vector3.up, self.OffsetTo(other).normalized) * ShoulderWidth;
            Vector3 shoulders = feet + Vector3.up * ShoulderHeight;
            return !IsBlocked(eye, shoulders + side) || !IsBlocked(eye, shoulders - side);
        }

        private static bool IsBlocked(Vector3 from, Vector3 to)
        {
            // 木の幹や街灯のような細い柱には隠れられないので、その先まで調べる
            Vector3 past = (to - from).normalized * 0.01f;
            while (Physics.Linecast(from, to, out RaycastHit hit))
            {
                if (!(hit.collider is CapsuleCollider)) return true;
                from = hit.point + past;
            }

            return false;
        }
    }
}
