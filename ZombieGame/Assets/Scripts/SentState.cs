using UnityEngine;

namespace ZombieGame
{
    /// <summary>相手に最後に送った、1人の様子の控え。変わっていないものを、何度も送らないために使う。</summary>
    public struct SentState
    {
        private CharacterState last;
        private bool exists;
        private bool moving;

        /// <summary>centerからreachより近くにいるか、相手の画面では、まだそこにいるように見えている。</summary>
        public bool IsNear(CharacterState state, Vector3 center, float reach)
        {
            return (state.Position - center).magnitude < reach || (last.Position - center).magnitude < reach;
        }

        /// <summary>すぐに送る方がよい様子ならtrue。nearは、相手から見えるか聞こえるかもしれない近さにいること。</summary>
        public bool IsNews(CharacterState state, bool near)
        {
            if (!exists || state.HasBegun(last) || state.HasFallen(last)) return true;
            // 止まったときは、もう1回だけ同じ場所を送って、そこで止まったことを伝える
            return near && (moving || !state.LooksLike(last) || !state.SharesLife(last));
        }

        /// <summary>体力や経験値が、前に送ったものと違う。</summary>
        public bool HasNewLife(CharacterState state)
        {
            return !exists || !state.SharesLife(last);
        }

        public void Keep(CharacterState state)
        {
            moving = !exists || !state.LooksLike(last);
            last = state;
            exists = true;
        }
    }
}
