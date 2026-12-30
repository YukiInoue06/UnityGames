using UnityEngine;

namespace ZombieGame
{
    /// <summary>人間や敵ゾンビ1人が、ガスに気づいて、いつ、どこへ逃げるかを決める。みんなが一斉に動き出さないように、早さは人によって違う。</summary>
    public class GasSense
    {
        // 縁がこれより近づいたら (m)、ほかのことをやめて逃げる
        private const float NearEdge = 1.5f;
        // 逃げ始めたら、縁からこれだけ離れるまで走る (m)
        private const float FarFromEdge = 4f;
        // ガスのない範囲がこれより小さくなったら (m)、もう逃げても仕方がない
        private const float NoRoom = 3f;
        // せまくなり始める何秒前から、次の範囲へ歩き出すか。人によって、この間で違う
        private const float LongestLead = 20f;
        // 立てこもっている者は、縁がこれより近づくまで動かない (m)。人によって、この間で違う
        private const float NearestPatience = 7f;
        private const float FarthestPatience = 16f;

        private readonly Transform self;
        private readonly float lead = Random.Range(0f, LongestLead);
        private readonly float patience = Random.Range(NearestPatience, FarthestPatience);
        private Vector3 place;
        private int placeStage = -1; // placeを選んだのが、何回目にせまくなるときか
        private bool isUrgent;

        public GasSense(Transform self)
        {
            this.self = self;
        }

        /// <summary>ガスの中にいるか、すぐそばまで来ている。</summary>
        public bool IsUrgent
        {
            get
            {
                GasZone zone = GasZone.Current;
                if (zone == null) return false;

                GasCircle circle = zone.State.Circle;
                float edge = !zone.State.IsShrinking ? 0f : isUrgent ? FarFromEdge : NearEdge;
                isUrgent = circle.Radius > NoRoom && circle.DepthAt(self.position) < edge;
                return isUrgent;
            }
        }

        /// <summary>このままだとガスに包まれるので、そろそろ次の範囲へ向かうほうがよい。isSettledは、家に立てこもっていること。</summary>
        public bool ShouldLeave(bool isSettled)
        {
            GasZone zone = GasZone.Current;
            if (zone == null || !GasZone.IsDoomed(self.position)) return false;

            GasState state = zone.State;
            if (state.Next.Radius < NoRoom) return state.IsShrinking && state.Next.DepthAt(self.position) < -NoRoom;
            if (isSettled) return state.Circle.DepthAt(self.position) < patience;
            return state.IsShrinking || state.Remaining < lead;
        }

        /// <summary>逃げて行く先。そこもガスに包まれると分かるまでは、同じ所を目指す。</summary>
        public Vector3 Place
        {
            get
            {
                GasZone zone = GasZone.Current;
                bool isLast = zone.State.Next.Radius < NoRoom;
                if (placeStage < 0 || (isLast ? placeStage != zone.State.Stage : GasZone.IsDoomed(place)))
                {
                    placeStage = zone.State.Stage;
                    place = zone.ChoosePlace(self.position);
                }

                return place;
            }
            set
            {
                placeStage = GasZone.Current.State.Stage;
                place = value;
            }
        }
    }
}
