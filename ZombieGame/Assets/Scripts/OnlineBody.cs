using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// オンラインの試合での、町にいる1人。この端末で動いている者なら、していることを書き出す。
    /// ほかの端末で動いている者なら、届いた様子を少し遅れてたどり、同じ動きと攻撃をさせる。
    /// 動きの絵、音、足音の波は、攻撃や速さから決まるので、ここで攻撃を始めるだけで、同じように出る。
    /// </summary>
    public class OnlineBody : MonoBehaviour
    {
        // 始まってからこの間は、攻撃を送り続ける (秒)。1回だけだと、そのデータが届かなかったときに見えなくなる
        private const float ActionMemory = 0.5f;
        // 始まってからこれより長くたって届いた攻撃は、今さら始めない (秒)
        private const float LateAction = 0.8f;
        // 1回の間にこれより遠くへ動いていたら、歩かせずに、その場所へ移す (m)
        private const float JumpDistance = 4f;
        // 続けて届いた場所の違いがこれより小さければ、止まっている (m)
        private const float RestDistance = 0.02f;
        // 遅れを取り戻すときの速さ。どの飛びつきよりも速い (m/秒)
        private const float CatchUpSpeed = 20f;
        // 次の様子が届くまで、同じ速さで進んでいるとみなす、いちばん長い時間 (秒)
        private const float MaxGuess = 0.1f;

        private readonly List<CharacterState> states = new List<CharacterState>();

        private OnlineMatch match;
        private PlaybackClock clock; // この端末で動いている者はnull
        private Health health;
        private MeleeAttack attack;
        private LeapAttack leap;     // できない者はnull
        private ZombieBody character;
        private GunAttack gun;
        private WeaponSwitch weapons;
        private Absorber absorber;
        private ZombieLevel level;
        private BodyAnimator body;
        private HumanRemains remains; // 人間でなければnull
        private Npc npc;              // プレイヤーはnull

        private int shown = -1; // 今たどっている様子が、statesの何番目か
        private float receivedTime;
        private bool isResting; // 続けて届いた2つの様子が、同じ場所だった

        private ActionKind action;
        private int actionNumber;
        private float actionStart = float.NegativeInfinity;

        public Health Health => health;

        private Skill Skill => character != null ? character.Skill : null;

        /// <summary>この端末か、ほかの端末で、人が動かしている。</summary>
        public bool IsPlayer { get; set; }

        /// <summary>ほかの端末で動いている。</summary>
        public bool IsRemote => clock != null;

        public void Join(OnlineMatch onlineMatch, bool isPlayer, PlaybackClock playbackClock)
        {
            match = onlineMatch;
            IsPlayer = isPlayer;
            clock = playbackClock;
            health = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
            leap = GetComponent<LeapAttack>();
            character = GetComponent<ZombieBody>();
            gun = GetComponent<GunAttack>();
            weapons = GetComponent<WeaponSwitch>();
            absorber = GetComponent<Absorber>();
            level = GetComponent<ZombieLevel>();
            body = GetComponent<BodyAnimator>();
            remains = GetComponent<HumanRemains>();
            npc = GetComponent<Npc>();
        }

        /// <summary>攻撃の速さや届く距離を、手本と同じにする。遊ぶ人と敵ゾンビでは、少し違う。</summary>
        public void LearnFrom(GameObject model)
        {
            attack.LearnFrom(model.GetComponent<MeleeAttack>());
            leap.LearnFrom(model.GetComponent<LeapAttack>());
            foreach (Skill skill in GetComponents<Skill>()) skill.LearnFrom((Skill)model.GetComponent(skill.GetType()));
        }

        /// <summary>遊んでいた人がいなくなったので、この端末が、敵ゾンビとして動かし始める。</summary>
        public void TakeOver(GameObject model)
        {
            clock = null;
            states.Clear();
            IsPlayer = false;
            actionStart = Time.time; // これまでの攻撃を、今始めたことにしない
            if (health.IsDead) return;
            LearnFrom(model);
            absorber.Follow(null, false);
            npc.enabled = true;
        }

        // ---- 書き出す ----

        public CharacterState Capture()
        {
            // ほかの人が動かしている者は、届いたばかりの様子をそのまま回す。たどった後のものを送ると、遅れが重なる
            CharacterState state = IsRemote && states.Count > 0 ? CaptureLatest() : CaptureMotion();
            state.HasLife = true;
            state.Health = health.Amount;
            state.Hits = health.Hits & 255;
            state.Attacker = match.IndexOf(health.LastAttacker);
            state.Eaten = remains != null ? Mathf.FloorToInt(remains.Drained * 255f) : level.Total;
            state.Meals = absorber != null ? absorber.Count & 255 : 0;
            state.IsGone = !gameObject.activeSelf;
            return state;
        }

        private CharacterState CaptureLatest()
        {
            CharacterState state = states[states.Count - 1];
            float age = Time.time - receivedTime;
            state.ActionAge += age;
            if (states.Count < 2) return state;
            // 届いてからたった時間はばらつくので、その間に進んだはずの分を足さないと、がたがたと動いて見える
            CharacterState before = states[states.Count - 2];
            Vector3 moved = state.Position - before.Position;
            if (moved.magnitude < JumpDistance)
                state.Position += moved / (state.Time - before.Time) * Mathf.Min(age, MaxGuess);
            return state;
        }

        private CharacterState CaptureMotion()
        {
            NoticeAction();
            float age = Time.time - actionStart;
            CharacterState state = new CharacterState
            {
                Position = transform.position,
                Yaw = transform.eulerAngles.y,
                Action = age < ActionMemory ? action : ActionKind.None,
                ActionNumber = actionNumber,
                ActionAge = age,
                Target = -1,
                Focus = match.IndexOf(body.Focus),
                Food = absorber != null ? match.IndexOf(absorber.Target) : -1,
                IsDraining = absorber != null && absorber.IsDraining
            };
            Health target = null;
            Vector3 direction = transform.forward;
            switch (state.Action)
            {
                case ActionKind.Claw:
                    target = attack.Target;
                    break;
                case ActionKind.Leap:
                    target = leap.Target;
                    direction = leap.Direction;
                    break;
                case ActionKind.Skill:
                    target = Skill.Target;
                    direction = Skill.Direction;
                    break;
                case ActionKind.Shoot:
                    target = gun.Target;
                    direction = gun.Direction;
                    break;
            }

            state.Target = match.IndexOf(target);
            state.Direction = direction != Vector3.zero ? Quaternion.LookRotation(direction).eulerAngles.y : state.Yaw;
            return state;
        }

        // いちばん新しく始めた攻撃を覚える
        private void NoticeAction()
        {
            Notice(ActionKind.Claw, attack.StartTime);
            if (leap != null) Notice(ActionKind.Leap, leap.StartTime);
            if (Skill != null) Notice(ActionKind.Skill, Skill.StartTime);
            if (gun != null) Notice(ActionKind.Shoot, gun.StartTime);
            if (weapons != null) Notice(weapons.IsMelee ? ActionKind.TakeBlade : ActionKind.TakeGun, weapons.StartTime);
        }

        private void Notice(ActionKind kind, float start)
        {
            if (start <= actionStart) return;
            action = kind;
            actionStart = start;
            actionNumber = (actionNumber + 1) & 255;
        }

        // ---- 受け取る ----

        public void Receive(CharacterState state)
        {
            if (states.Count > 0 && state.Time <= states[states.Count - 1].Time) return;
            receivedTime = Time.time;
            if (states.Count > 0)
            {
                // 止まっている間は、何も届かない。動き出す直前まで、そこにいたことにする
                CharacterState last = states[states.Count - 1];
                float start = state.Time - clock.Interval;
                if (isResting && last.Time < start)
                {
                    CharacterState still = last;
                    still.Time = start;
                    still.Action = ActionKind.None;
                    still.HasLife = false;
                    states.Add(still);
                }

                isResting = (state.Position - last.Position).magnitude < RestDistance;
            }

            states.Add(state);
        }

        /// <summary>体力、受けた攻撃、吸い取った量を、部屋の主が決めたとおりにする。</summary>
        public void TakeLife(CharacterState state)
        {
            if (!state.HasLife) return;
            // 経験値を先に足す。レベルが上がると、体力の上限が変わる
            if (absorber != null)
            {
                if (state.Meals != (absorber.Count & 255)) absorber.Finish(state.Meals);
                if (state.Eaten > level.Total) level.Gain(state.Eaten - level.Total);
            }

            health.Follow(state.Health, state.Hits, match.HealthOf(state.Attacker));
            if (remains == null) return;
            remains.Follow(state.Eaten / 255f);
            if (state.IsGone) remains.Vanish();
        }

        private void Update()
        {
            if (clock == null) return;
            float now = clock.Time;
            while (shown + 1 < states.Count && states[shown + 1].Time <= now)
            {
                shown++;
                if (!match.IsHost) TakeLife(states[shown]);
                if (!health.IsDead) TryBegin(states[shown], now); // コマが飛んで通り過ぎた攻撃も、見逃さない
            }

            if (shown < 0) return;
            CharacterState last = states[shown];
            CharacterState next = shown + 1 < states.Count ? states[shown + 1] : last;
            Move(last, next, now);
            if (!health.IsDead) Act(last, next, now);

            states.RemoveRange(0, shown);
            shown = 0;
        }

        private void Move(CharacterState last, CharacterState next, float now)
        {
            float length = next.Time - last.Time;
            float t = length > 0f ? Mathf.Clamp01((now - last.Time) / length) : 1f;
            if ((next.Position - last.Position).magnitude > JumpDistance) t = 0f;
            Vector3 position = Vector3.Lerp(last.Position, next.Position, t);
            // 回線がつまって少し飛んだときは、一瞬で移さずに、速く走って追いつかせる
            if ((position - transform.position).magnitude < JumpDistance)
                position = Vector3.MoveTowards(transform.position, position, CatchUpSpeed * Time.deltaTime);
            transform.SetPositionAndRotation(
                position, Quaternion.Euler(0f, Mathf.LerpAngle(last.Yaw, next.Yaw, t), 0f));
        }

        private void Act(CharacterState last, CharacterState next, float now)
        {
            TryBegin(next, now); // 始まったのが、最後に届いた様子より前のこともある

            bool leaping = leap != null && leap.IsActive;
            bool skilling = Skill != null && Skill.IsActive;
            bool shooting = gun != null && gun.IsActive;
            bool busy = attack.IsActive || leaping || skilling || shooting;
            if (attack.IsActive) attack.Tick();
            if (leaping) leap.Tick();
            if (skilling) Skill.Tick();
            if (shooting) gun.Tick();

            // 殴られてよろけるのは、人間と敵ゾンビだけ。気絶は、だれでもする
            body.IsStaggering = health.IsStunned || (!IsPlayer && !busy && Time.time - health.LastHitTime < Npc.StaggerTime);
            body.Focus = match.HealthOf(last.Focus);
            if (absorber == null) return;
            Health food = match.HealthOf(last.Food);
            absorber.Follow(food != null ? food.GetComponent<HumanRemains>() : null, last.IsDraining);
        }

        // その時刻になったら、相手の端末で始まったのと同じ攻撃を始める
        private void TryBegin(CharacterState state, float now)
        {
            float age = now - (state.Time - state.ActionAge);
            int ahead = (state.ActionNumber - actionNumber) & 255;
            if (state.Action == ActionKind.None || ahead == 0 || ahead > 127 || age < 0f) return;
            actionNumber = state.ActionNumber;
            if (age > LateAction) return;

            Health target = match.HealthOf(state.Target);
            Vector3 direction = Quaternion.Euler(0f, state.Direction, 0f) * Vector3.forward;
            switch (state.Action)
            {
                case ActionKind.Claw:
                    HoldWeapon(true);
                    attack.Begin(target);
                    break;
                case ActionKind.Leap:
                    leap.Begin(target, direction);
                    break;
                case ActionKind.Skill:
                    Skill.Begin(target, direction);
                    break;
                case ActionKind.Shoot when target != null:
                    HoldWeapon(false);
                    gun.Begin(target);
                    break;
                case ActionKind.TakeBlade:
                    HoldWeapon(true);
                    break;
                case ActionKind.TakeGun:
                    HoldWeapon(false);
                    break;
            }
        }

        // 持ち替えたという知らせが届かなくても、殴ったり撃ったりしたことが届けば、武器は合う
        private void HoldWeapon(bool melee)
        {
            if (weapons == null) return;
            weapons.Hold(melee);
            if (melee) gun.Cancel(); // 近づかれて、撃つのをやめた
        }
    }
}
