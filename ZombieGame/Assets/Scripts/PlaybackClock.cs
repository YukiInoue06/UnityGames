using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 離れた端末から届いた動きを、なめらかに見せるための時計。送った人の時計より少しだけ遅らせて進める。
    /// 届く間隔がばらつく回線ほど、大きく遅らせて、次の動きが届く前に止まってしまわないようにする。
    /// </summary>
    public class PlaybackClock
    {
        private const float MaxDelay = 0.4f;
        // これ以上ずれたら、少しずつ直すのをやめて、すぐに合わせる (秒)
        private const float JumpError = 0.6f;

        private bool started;
        private float offset; // 送った人の時計が、こちらの時計よりどれだけ進んでいるか
        private float jitter = 0.02f;

        /// <summary>intervalは、相手が送ってくる間隔 (秒)。</summary>
        public PlaybackClock(float interval)
        {
            Interval = interval;
        }

        public float Interval { get; }

        /// <summary>今見せる時刻。送った人の時計で表す。</summary>
        public float Time { get; private set; } = float.NegativeInfinity;

        /// <summary>どれだけ遅らせているか (秒)。</summary>
        public float Delay => Mathf.Min(Interval * 1.5f + jitter * 2.5f, MaxDelay);

        /// <summary>sentに送られたデータが、nowに届いた。</summary>
        public void Receive(float sent, float now)
        {
            float measured = sent - now;
            if (!started || Mathf.Abs(measured - offset) > 1f)
            {
                started = true;
                offset = measured;
                Time = now + offset - Delay;
                return;
            }

            jitter = Mathf.Lerp(jitter, Mathf.Abs(measured - offset), 0.1f);
            offset = Mathf.Lerp(offset, measured, 0.1f);
        }

        /// <summary>毎フレーム呼ぶ。早回しか遅回しで、ちょうどよい遅れに近づける。</summary>
        public void Advance(float now, float step)
        {
            if (!started) return;
            float target = now + offset - Delay;
            Time += step;
            float error = target - Time;
            if (Mathf.Abs(error) > JumpError) Time = target;
            else Time += Mathf.Clamp(error * 2f * step, -0.4f * step, 0.4f * step);
        }
    }
}
