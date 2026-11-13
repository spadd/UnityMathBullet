/*
 * ============================================================================
 *  BulletTweenWobbleHoming.cs —— 抖动追踪弹
 *  ---------------------------------------------------------------------------
 *  三段状态机（算法移植自 IdleWar 的 ProjectileWobblingHoming）：
 *
 *      Wobbling  斜着抛出去，航向随机乱晃，不理会目标
 *        │  晃完 wobbleTimeRange 随机时长
 *        ▼
 *      Turning   用 turningTime 平滑转向目标（t=1 时必然精确对准）
 *        │
 *        ▼
 *      Targeting 持续对准（可带提前量）并一路加速撞上去 → 到点触发 Impact
 *
 *  位移：完全接管 Tick，自己维护 velocity，不走基类的 MoveBy / EvaluateTween。
 *  *** 与其它 tween 不同，这个弹体是真正在 3D 里飞的（y 会变）*** —— 「斜着抛出去」
 *  必须有高度变化，压到 y=0 平面上就只剩左右晃了。参数和事件都和别的 tween 一致。
 *
 *  斜抛高度：launchArcHeight 直接填「比发射位置高多少米」，弧线形态由 launchArcMode 选。
 *  不要用「抬角 × 初速 × 随机时长」去推算高度 —— 抖动时长是随机的，那样每发的抛高都不一样，
 *  根本没法调。这里高度是常量，水平速度也保持 speed 全程不变。
 *
 *  基类字段在本组件里的含义：
 *      speed     初速（米/秒），水平速度恒定
 *      duration  最长存活时间（秒），超过就自动结束
 *      fireDegree 水平发射朝向；launchTowardTarget = false 时才起作用
 * ============================================================================
 */

using System;
using UnityEngine;

namespace AI2.BulletSystem
{
    public enum WobbleHomingState
    {
        /// <summary>斜抛 + 乱晃，还没开始追</summary>
        Wobbling = 0,

        /// <summary>从抖动姿态平滑转向目标</summary>
        Turning = 1,

        /// <summary>锁定：持续对准并加速</summary>
        Targeting = 2
    }

    [AddComponentMenu("Bullet/Tween/Wobble Homing")]
    public class BulletTweenWobbleHoming : BulletTweenTargetBase
    {
        [Header("加速（初速用基类的 speed）")]
        [Tooltip("进入锁定后的轴向加速度 米/秒²，0 = 匀速")]
        public float acceleration = 24f;

        [Tooltip("速度上限 米/秒，0 = 不限")]
        public float maxSpeed = 0f;

        [Header("发射")]
        [Tooltip("发射时直接瞄向目标。配合弹幕发射器打扇形时应该关掉，否则每发都奔同一个敌人")]
        public bool launchTowardTarget = true;

        [Tooltip("瞄准点相对目标原点的偏移，默认抬高 0.6 米打躯干")]
        public Vector3 aimOffset = new Vector3(0f, 0.6f, 0f);

        [Tooltip("斜抛的弧顶比发射位置高多少米（直接填高度，不用算角度）。0 = 平射")]
        public float launchArcHeight = 2.5f;

        [Tooltip("弧线形态：抛出去再落回（投石）/ 抛到高处保持（俯冲）")]
        public LaunchArcMode launchArcMode = LaunchArcMode.HoldPeak;

        [Header("抖动")]
        [Tooltip("抖动持续时间区间（秒），在区间内随机")]
        public Vector2 wobbleTimeRange = new Vector2(0.6f, 1.2f);

        [Tooltip("每秒更换抖动方向的次数")]
        public float wobbleDirectionChangeSpeed = 4f;

        [Tooltip("抖动的最大角度（度）")]
        public float wobbleMagnitude = 7f;

        [Header("转向")]
        [Tooltip("从抖动转为追踪所需的转向时间（秒），0 = 瞬间对准")]
        public float turningTime = 0.5f;

        [Header("提前量")]
        [Tooltip("按目标速度计算提前量（速度由位置差分估计，不依赖 Rigidbody）")]
        public bool leadTarget = true;

        [Range(0, 6)]
        [Tooltip("提前量的迭代次数")]
        public int leadingPrecision = 2;

        [Tooltip("目标速度估计的平滑速率（1/秒），越大越跟手、越小越稳")]
        public float velocitySmoothing = 12f;

        [Header("命中")]
        [Tooltip("判定命中的距离 米")]
        public float arriveDistance = 0.3f;

        [Tooltip("命中后销毁；关闭则命中后停下，等 duration 到期")]
        public bool destroyOnImpact = true;

        [Header("朝向")]
        [Tooltip("让弹体朝向飞行方向（会随抛物线抬头/低头）")]
        public bool alignToVelocity = true;

        [Header("运行状态（只读）")]
        [SerializeField] private WobbleHomingState state = WobbleHomingState.Wobbling;
        [SerializeField] private float currentSpeed;
        [SerializeField] private float wobbleDuration;
        [SerializeField] private float currentWobbleTime;
        [SerializeField] private float currentTurnTime;
        [SerializeField] private Vector3 wobbleEuler;
        [SerializeField] private Vector3 targetVelocity;

        /// <summary>命中时触发（参数：弹体, 目标）。伤害/特效在这里接。</summary>
        public event Action<BulletTweenWobbleHoming, GameObject> Impact;

        private Vector3 velocity;
        private Vector3 baseHeading = Vector3.forward;
        private Vector3 targetWobbleEuler;
        private Vector3 lastTargetPosition;
        private float launchOriginY;
        private float wobbleTimer;
        private bool targetTracked;

        public WobbleHomingState State { get { return state; } }
        public float CurrentSpeed { get { return currentSpeed; } }
        public Vector3 Velocity { get { return velocity; } }

        /// <summary>是否已经锁定（转向结束，正在加速撞过去）</summary>
        public bool IsLockedOn { get { return state == WobbleHomingState.Targeting; } }

        #region 生命周期

        protected override void OnLaunch()
        {
            base.OnLaunch(); // casterTeam + target = CaptureTarget()

            // 基类在调用 OnLaunch 之前已经把 fireDegree 写进 rotation，
            // 所以此刻 transform.forward 就是水平发射朝向
            currentSpeed = Mathf.Max(0.001f, speed);
            if (duration <= 0f) duration = 10f;

            wobbleDuration = Mathf.Max(0.01f, RandomWobbleDuration());
            currentWobbleTime = 0f;
            currentTurnTime = 0f;
            wobbleTimer = 0f;
            wobbleEuler = Vector3.zero;
            targetWobbleEuler = WobbleHomingMath.RandomWobbleEuler(wobbleMagnitude);

            targetVelocity = Vector3.zero;
            targetTracked = false;
            lastTargetPosition = target != null ? target.transform.position : Vector3.zero;

            // 斜抛弧线的基准高度：高度是「相对发射位置」的米数，发射点在哪都成立
            launchOriginY = transform.position.y;

            Vector3 direction = ResolveLaunchDirection();
            baseHeading = direction.sqrMagnitude > 1e-8f ? direction.normalized : transform.forward;

            velocity = baseHeading * currentSpeed;
            if (alignToVelocity) transform.rotation = Quaternion.LookRotation(baseHeading, Vector3.up);

            state = WobbleHomingState.Wobbling;
        }

        protected override void OnValidate()
        {
            base.OnValidate();

            // 注意：这里不能像魔法飞弹那样把 duration 归零，它是本弹体的最长存活时间

            acceleration = Mathf.Max(0f, acceleration);
            maxSpeed = Mathf.Max(0f, maxSpeed);
            launchArcHeight = Mathf.Max(0f, launchArcHeight);
            wobbleDirectionChangeSpeed = Mathf.Max(0.01f, wobbleDirectionChangeSpeed);
            wobbleMagnitude = Mathf.Max(0f, wobbleMagnitude);
            turningTime = Mathf.Max(0f, turningTime);
            arriveDistance = Mathf.Max(0.01f, arriveDistance);
            velocitySmoothing = Mathf.Max(0.01f, velocitySmoothing);
            leadingPrecision = Mathf.Clamp(leadingPrecision, 0, 6);

            if (wobbleTimeRange.x < 0f) wobbleTimeRange.x = 0f;
            if (wobbleTimeRange.y < wobbleTimeRange.x) wobbleTimeRange.y = wobbleTimeRange.x;
        }

        /// <summary>基类的位移模型在这里不适用（位置由 velocity 直接积分）</summary>
        protected override Vector3 EvaluateTween(float t)
        {
            return Vector3.forward;
        }

        protected override void Tick(float dt)
        {
            if (!isLaunched || dt <= 0f) return;

            timeElapsed += dt;

            if (timeElapsed >= duration)
            {
                Expire();
                return;
            }

            // 目标被销毁 / 阵亡：丢掉目标，之后保持当前速度直飞（与参考实现一致）
            if (target != null && !BulletTargeting.IsAlive(target)) target = null;

            if (target == null)
            {
                // 没有目标：抖动段把弧线走完，之后保持当前速度直飞
                if (state == WobbleHomingState.Wobbling)
                {
                    currentWobbleTime += dt;
                    if (currentWobbleTime >= wobbleDuration) state = WobbleHomingState.Turning;
                }

                Move(dt);

                if (state == WobbleHomingState.Wobbling) ApplyLaunchArc(dt);
                return;
            }

            TrackTargetVelocity(dt);

            switch (state)
            {
                case WobbleHomingState.Wobbling: TickWobbling(dt); break;
                case WobbleHomingState.Turning: TickTurning(dt); break;
                default: TickTargeting(dt); break;
            }
        }

        #endregion

        #region 三段状态

        private void TickWobbling(float dt)
        {
            currentWobbleTime += dt;
            if (currentWobbleTime >= wobbleDuration)
            {
                // 弧线收尾（u 会被 Clamp 到 1）：HoldPeak 停在高点，ReturnToStart 已落回发射高度。
                // 转向从下一帧开始，与参考实现一致；此时姿态就是最后一次抖动的姿态
                ApplyLaunchArc(dt);
                state = WobbleHomingState.Turning;
                currentTurnTime = 0f;
                return;
            }

            float cycle = 1f / Mathf.Max(0.01f, wobbleDirectionChangeSpeed);
            wobbleTimer += dt;
            if (wobbleTimer >= cycle)
            {
                wobbleTimer -= cycle;
                targetWobbleEuler = WobbleHomingMath.RandomWobbleEuler(wobbleMagnitude);
            }

            wobbleEuler = WobbleHomingMath.StepWobble(
                wobbleEuler, targetWobbleEuler, wobbleDirectionChangeSpeed, dt);

            Vector3 dir = WobbleHomingMath.ApplyWobble(baseHeading, wobbleEuler);
            velocity = dir * currentSpeed;

            if (alignToVelocity) transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            Move(dt);
            ApplyLaunchArc(dt);
        }

        private void TickTurning(float dt)
        {
            currentTurnTime += dt;

            float t = turningTime > 0.0001f ? Mathf.Clamp01(currentTurnTime / turningTime) : 1f;

            // 参考实现是 Quaternion.Slerp(rotation, aim, t)；本弹体不滚转，
            // 姿态只由 forward 决定，所以在方向空间插值，再回写 rotation
            Vector3 forward = WobbleHomingMath.SlerpDirection(transform.forward, GetHeading(), t);

            velocity = forward * currentSpeed;
            if (alignToVelocity) transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            Move(dt);

            if (t >= 1f) state = WobbleHomingState.Targeting;
        }

        private void TickTargeting(float dt)
        {
            currentSpeed = WobbleHomingMath.Accelerate(currentSpeed, acceleration, maxSpeed, dt);

            Vector3 heading = GetHeading();
            if (alignToVelocity)
            {
                transform.rotation = Quaternion.LookRotation(heading, Vector3.up);
                velocity = transform.forward * currentSpeed;
            }
            else
            {
                velocity = heading * currentSpeed;
            }

            Vector3 before = transform.position;
            Vector3 aimPoint = GetAimPoint();
            Move(dt);

            // 高速下一帧就可能跨过目标点，所以除了距离还要判「是否已经越过」
            float distance = Vector3.Distance(transform.position, aimPoint);
            bool crossed = Vector3.Dot(aimPoint - before, aimPoint - transform.position) <= 0f;

            if (distance <= arriveDistance || crossed) OnImpact();
        }

        #endregion

        #region 位移 / 朝向

        private void Move(float dt)
        {
            if (velocity.sqrMagnitude < 1e-8f) velocity = transform.forward * currentSpeed;
            transform.position += velocity * dt;
        }

        /// <summary>
        /// 斜抛段的垂直位置：直接按弧线高度赋值，而不是靠初速里的仰角慢慢积分。
        ///   - 高度只取决于 launchArcHeight 和进度 u，与初速、抖动幅度、帧率都无关；
        ///   - 水平位移仍由 velocity 决定（baseHeading 已清零 y，抖动只让它小幅偏摆）；
        ///   - 弧线走完时 HoldPeak 停在高处、ReturnToStart 已回到发射高度，
        ///     两者都能被 Turning 阶段的 3D 追踪无缝接住。
        ///   - 顺手把弧线的垂直切向写回 velocity，弹体姿态才会跟着抬头 / 俯冲，
        ///     否则会「平着往上平移」，看着像贴图在飘。
        /// </summary>
        private void ApplyLaunchArc(float dt)
        {
            if (launchArcHeight <= 0.0001f) return; // 平射，不动 y

            float u = wobbleDuration > 0.0001f
                ? Mathf.Clamp01(currentWobbleTime / wobbleDuration)
                : 1f;

            float offset = WobbleHomingMath.ArcHeight(u, launchArcHeight, launchArcMode);

            float uNext = wobbleDuration > 0.0001f
                ? Mathf.Clamp01(u + dt / wobbleDuration)
                : 1f;

            float verticalSpeed = dt > 0f
                ? (WobbleHomingMath.ArcHeight(uNext, launchArcHeight, launchArcMode) - offset) / dt
                : 0f;

            Vector3 p = transform.position;
            p.y = launchOriginY + offset;
            transform.position = p;

            velocity.y = verticalSpeed;

            if (alignToVelocity && velocity.sqrMagnitude > 1e-8f)
                transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        }

        /// <summary>
        /// 发射朝向只决定「往哪个水平方向飞」，垂直高度交给 launchArcHeight 的弧线，
        /// 因此这里把 y 清零 —— 否则角度抬升会和弧线叠加，高度又变成不可控的了。
        /// </summary>
        private Vector3 ResolveLaunchDirection()
        {
            Vector3 direction = transform.forward;

            if (launchTowardTarget && target != null)
            {
                Vector3 delta = target.transform.position + aimOffset - transform.position;
                if (delta.sqrMagnitude > 1e-6f) direction = delta;
            }

            direction.y = 0f;

            return direction.sqrMagnitude > 1e-6f ? direction.normalized : transform.forward;
        }

        /// <summary>当前应该瞄准的点（含偏移与提前量）</summary>
        public Vector3 GetAimPoint()
        {
            if (target == null) return transform.position + transform.forward;

            Vector3 point = target.transform.position + aimOffset;
            if (!leadTarget) return point;

            return WobbleHomingMath.LeadingTargetPoint(
                transform.position, point, targetVelocity,
                currentSpeed, Mathf.Max(0f, acceleration), Mathf.Max(0, leadingPrecision));
        }

        private Vector3 GetHeading()
        {
            if (target == null) return transform.forward;

            Vector3 heading = GetAimPoint() - transform.position;
            if (heading.sqrMagnitude < 1e-6f) return transform.forward;

            return heading.normalized;
        }

        #endregion

        #region 目标 / 命中

        private void TrackTargetVelocity(float dt)
        {
            if (!leadTarget || target == null) return;

            Vector3 position = target.transform.position;

            if (!targetTracked)
            {
                targetTracked = true;
                lastTargetPosition = position;
                targetVelocity = Vector3.zero;
                return;
            }

            targetVelocity = WobbleHomingMath.EstimateVelocity(
                targetVelocity, lastTargetPosition, position, velocitySmoothing, dt);
            lastTargetPosition = position;
        }

        private void OnImpact()
        {
            GameObject hit = target;

            if (Impact != null) Impact(this, hit);

            if (destroyOnImpact)
            {
                Kill();
                return;
            }

            velocity = Vector3.zero;
            Expire();
        }

        private float RandomWobbleDuration()
        {
            float lo = Mathf.Min(wobbleTimeRange.x, wobbleTimeRange.y);
            float hi = Mathf.Max(wobbleTimeRange.x, wobbleTimeRange.y);
            return UnityEngine.Random.Range(lo, hi);
        }

        #endregion
    }
}
