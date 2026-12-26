using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 人の体を動かす。歩く・走る動きは、実際に進んだ速さに合わせて関節の角度を計算する。
    /// それ以外の姿勢は、外から CurrentPose で指定する。
    /// </summary>
    public class BodyAnimator : MonoBehaviour
    {
        public enum Pose
        {
            Stand,
            /// <summary>ゾンビがうろつく姿勢。背を丸め、首をかしげて、片足を引きずる。</summary>
            Shamble,
            /// <summary>ゾンビが両腕を前に伸ばして追いかける姿勢。</summary>
            Reach,
            Windup,
            Strike,
            /// <summary>殴られて、のけぞった姿勢。</summary>
            Hurt,
            Dead
        }

        // どの向きの角度も、Xはマイナスで前、Zは左右の開き
        private struct Limb
        {
            public Vector3 Upper;
            public float Bend;

            public Limb(float forward, float side, float bend)
            {
                Upper = new Vector3(-forward, 0f, side);
                Bend = bend;
            }
        }

        [SerializeField] private Transform hips;
        [SerializeField] private Transform torso;
        [SerializeField] private Transform head;

        [Header("腕と脚 (左、右の順)")]
        [SerializeField] private Transform[] upperArms;
        [SerializeField] private Transform[] lowerArms;
        [SerializeField] private Transform[] upperLegs;
        [SerializeField] private Transform[] lowerLegs;

        [Tooltip("姿勢が切り替わる速さ。大きいほどきびきび動く")]
        [SerializeField] private float sharpness = 16f;

        private Vector3 lastPosition;
        private Vector3 hipsRest;
        private float speed;
        private float phase;
        private float timeOffset;

        public Pose CurrentPose { get; set; }

        private void Awake()
        {
            lastPosition = transform.position;
            hipsRest = hips.localPosition;
            // 何体も並んだときに、動きがそろわないようにする
            timeOffset = Random.value * 10f;
            phase = Random.value * Mathf.PI * 2f;
        }

        // 移動が終わった後の位置から速さを求めるため、LateUpdateで動かす
        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            float blend = 1f - Mathf.Exp(-sharpness * Time.deltaTime);

            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            speed = Mathf.Lerp(speed, step.magnitude / Time.deltaTime, blend);

            // 速いほど歩幅が広い。1周で左右1歩ずつ進む
            float stride = 0.9f + 0.34f * speed;
            phase = Mathf.Repeat(phase + speed / stride * Mathf.PI * 2f * Time.deltaTime, Mathf.PI * 2f);

            ApplyLegs(blend);
            ApplyUpperBody(blend);
        }

        private void ApplyLegs(float blend)
        {
            float moving = CurrentPose == Pose.Dead ? 0f : Mathf.Clamp01(speed / 0.4f);
            float swing = Mathf.Min(14f + 6.5f * speed, 48f) * moving;
            float lift = Mathf.Min(24f + 11f * speed, 80f) * moving;

            for (int side = 0; side < 2; side++)
            {
                float angle = phase + side * Mathf.PI;
                // うろつくゾンビは右足を引きずる
                float effort = CurrentPose == Pose.Shamble && side == 1 ? 0.45f : 1f;
                Limb leg = new Limb(
                    swing * effort * Mathf.Sin(angle),
                    Outward(side, CurrentPose == Pose.Dead ? 10f : 2f),
                    lift * effort * Mathf.Max(0f, Mathf.Cos(angle)) + 3f);
                Set(upperLegs[side], leg.Upper, blend);
                Set(lowerLegs[side], new Vector3(leg.Bend, 0f, 0f), blend);
            }

            // 脚を開いているときほど腰が下がる
            float drop = swing / 48f * 0.09f * Mathf.Pow(Mathf.Sin(phase), 2f);
            hips.localPosition = Vector3.Lerp(hips.localPosition, hipsRest + Vector3.down * drop, blend);
        }

        private void ApplyUpperBody(float blend)
        {
            float time = Time.time + timeOffset;
            float sway = Mathf.Sin(phase);
            float breath = Mathf.Sin(time * 1.7f);
            float armSwing = Mathf.Min(speed * 11f, 46f);
            float running = Mathf.InverseLerp(2.8f, 4.5f, speed);

            Vector3 torsoAngle = new Vector3(2f + speed * 2.2f + breath, sway * Mathf.Min(speed * 3f, 9f), 0f);
            Vector3 headAngle = new Vector3(-speed * 1.6f, -torsoAngle.y * 0.6f, 0f);
            Limb left = new Limb(-sway * armSwing, -6f - breath, 14f + 70f * running);
            Limb right = new Limb(sway * armSwing, 6f + breath, 14f + 70f * running);

            switch (CurrentPose)
            {
                case Pose.Shamble:
                    torsoAngle = new Vector3(20f + breath * 2f, 8f + sway * 6f, 4f + sway * 5f);
                    headAngle = new Vector3(4f, -10f, -14f + Mathf.Sin(time * 0.9f) * 8f);
                    left = new Limb(12f - sway * 8f, -6f, 14f);
                    right = new Limb(26f + sway * 6f, 8f, 36f);
                    break;
                case Pose.Reach:
                    torsoAngle = new Vector3(16f, sway * 9f, sway * 4f);
                    headAngle = new Vector3(-14f, 0f, 8f);
                    left = new Limb(92f + Mathf.Sin(time * 5f) * 7f, 6f, 8f);
                    right = new Limb(78f + Mathf.Sin(time * 4.3f) * 8f, -8f, 26f);
                    break;
                case Pose.Windup:
                    torsoAngle = new Vector3(-14f, 0f, 0f);
                    headAngle = new Vector3(6f, 0f, 0f);
                    left = new Limb(150f, 8f, 34f);
                    right = new Limb(158f, -8f, 40f);
                    break;
                case Pose.Strike:
                    torsoAngle = new Vector3(36f, 0f, 0f);
                    headAngle = new Vector3(-26f, 0f, 0f);
                    left = new Limb(62f, 10f, 6f);
                    right = new Limb(56f, -10f, 6f);
                    break;
                case Pose.Hurt:
                    torsoAngle = new Vector3(-24f, 14f, 0f);
                    headAngle = new Vector3(-18f, 20f, 0f);
                    left = new Limb(34f, -34f, 50f);
                    right = new Limb(22f, 40f, 44f);
                    break;
                case Pose.Dead:
                    torsoAngle = Vector3.zero;
                    headAngle = new Vector3(0f, 65f, 0f);
                    left = new Limb(0f, -128f, 24f);
                    right = new Limb(0f, 58f, 30f);
                    break;
            }

            Set(torso, torsoAngle, blend);
            Set(head, headAngle, blend);
            Set(upperArms[0], left.Upper, blend);
            Set(upperArms[1], right.Upper, blend);
            Set(lowerArms[0], new Vector3(-left.Bend, 0f, 0f), blend);
            Set(lowerArms[1], new Vector3(-right.Bend, 0f, 0f), blend);
        }

        private static float Outward(int side, float angle)
        {
            return side == 0 ? -angle : angle;
        }

        private static void Set(Transform joint, Vector3 angles, float blend)
        {
            joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(angles), blend);
        }
    }
}
