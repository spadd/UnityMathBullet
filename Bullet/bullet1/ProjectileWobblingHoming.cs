using UnityEngine;

namespace AIProjectiles
{
    /// <summary>
    /// 抖动追踪弹体：先斜着抛出去乱晃，再转向目标，最后锁定航向一路加速撞上去。
    /// 适合导弹、魔法飞弹这类「有演出感」的武器。
    ///
    /// 使用：挂到带 Rigidbody 的预制体上，勾选 autoLaunchOnStart 即可直接播放。
    /// 飞行完全不依赖重力，脚本会自动把 useGravity 设为 false。
    /// </summary>
    [AddComponentMenu("AI/Projectile/Projectile Wobbling Homing")]
    [DisallowMultipleComponent]
    public class ProjectileWobblingHoming : ProjectileBase
    {
        [Header("追踪")]
        [Tooltip("初始速度（米/秒）")]
        public float startSpeed = 10f;

        [Tooltip("进入锁定后的轴向加速度（米/秒²），0 表示不加速")]
        public float acceleration = 0f;

        [Tooltip("是否计算移动目标的提前量")]
        public bool leadTarget = true;

        [Tooltip("提前量的迭代次数")]
        [Range(0, 6)]
        public int leadingPrecision = 2;

        [Header("抖动")]
        [Tooltip("抖动持续时间区间（秒），在区间内随机")]
        public Vector2 wobbleTimeRange = new Vector2(0.6f, 1.2f);

        [Tooltip("每秒改变抖动方向的次数")]
        public float wobbleDirectionChangeSpeed = 4f;

        [Tooltip("抖动的最大角度（度）")]
        public float wobbleMagnitude = 7f;

        [Header("转向")]
        [Tooltip("从抖动转为追踪所需的转向时间（秒）")]
        public float turningTime = 0.5f;

        [Range(0f, 89f)]
        [Tooltip("发射时绕水平副法线抬起的角度（度），做出上扬手感")]
        public float launchAngleAdjustment = 45f;

        [Header("兜底")]
        [Tooltip("找不到目标时，朝正前方飞出的距离")]
        public float fallbackDistance = 20f;

        enum State
        {
            Wobbling,
            Turning,
            Targeting
        }

        State state = State.Wobbling;

        float currentWobbleTime;
        float wobbleDuration;
        float currentTurnTime;
        float wobbleChangeTime;

        Vector3 wobbleVector;
        Vector3 targetWobbleVector;

        protected override void Awake()
        {
            base.Awake();

            ClearDamping(rb);
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            wobbleDuration = Random.Range(wobbleTimeRange.x, wobbleTimeRange.y);
        }

        protected override void OnDisable()
        {
            UnbindTarget();
        }

        public override void Launch()
        {
            Vector3 startPoint = transform.position;

            Transform aimTarget = ResolveTarget();
            Vector3 direction;

            if (aimTarget != null)
            {
                // 自动搜索到的目标要写回字段，FireInDirection 里才能真正绑定
                target = aimTarget;

                Vector3 aimPoint = BallisticMath.CalculateLinearLeadingTargetPoint(
                    startPoint, aimTarget.position, GetTargetVelocity(aimTarget),
                    startSpeed, acceleration, Mathf.Max(0, leadingPrecision));

                direction = aimPoint - startPoint;
            }
            else
            {
                direction = transform.forward * fallbackDistance;
            }

            if (direction.sqrMagnitude < 1e-6f)
            {
                direction = transform.forward;
            }

            // 绕水平副法线抬起一个角度，斜着窜出去
            Vector3 binormal = Vector3.Cross(direction, Vector3.up);
            if (binormal.sqrMagnitude > 1e-6f)
            {
                direction = Quaternion.AngleAxis(launchAngleAdjustment, binormal.normalized) * direction;
            }

            FireInDirection(startPoint, direction);
        }

        /// <summary>指定起点与方向发射。</summary>
        public void FireInDirection(Vector3 startPoint, Vector3 direction)
        {
            transform.position = startPoint;

            if (startSpeed < 0.001f)
            {
                startSpeed = 0.001f;
            }

            Vector3 normalized = direction.sqrMagnitude > 1e-6f ? direction.normalized : transform.forward;

            ResetWobble();
            state = State.Wobbling;

            ApplyVelocity(normalized * startSpeed);
            BindTarget(target);
        }

        protected override void Tick(float deltaTime)
        {
            if (!launched)
            {
                return;
            }

            // 目标丢失或已进入锁定：沿当前朝向直飞，不再转向
            if (state == State.Targeting || target == null)
            {
                if (target == null)
                {
                    Vector3 current = GetVelocity(rb);
                    if (current.sqrMagnitude > 0.0001f)
                    {
                        transform.rotation = Quaternion.LookRotation(current);
                    }

                    return;
                }

                transform.rotation = Quaternion.LookRotation(GetHeading());
                SetVelocity(rb, transform.forward * GetVelocity(rb).magnitude);
                return;
            }

            switch (state)
            {
                case State.Wobbling:
                    TickWobbling(deltaTime);
                    break;

                case State.Turning:
                    TickTurning(deltaTime);
                    break;
            }
        }

        void TickWobbling(float deltaTime)
        {
            currentWobbleTime += deltaTime;
            if (currentWobbleTime >= wobbleDuration)
            {
                state = State.Turning;
                currentTurnTime = 0f;
                return;
            }

            wobbleChangeTime += deltaTime * wobbleDirectionChangeSpeed;
            if (wobbleChangeTime >= 1f)
            {
                wobbleChangeTime = 0f;
                targetWobbleVector = new Vector3(
                    Random.Range(-wobbleMagnitude, wobbleMagnitude),
                    Random.Range(-wobbleMagnitude, wobbleMagnitude),
                    0f);
                wobbleVector = Vector3.zero;
            }

            wobbleVector = Vector3.Lerp(wobbleVector, targetWobbleVector, wobbleChangeTime);

            Vector3 velocity = Quaternion.Euler(wobbleVector) * GetVelocity(rb);
            SetVelocity(rb, velocity);

            if (velocity.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(velocity);
            }
        }

        void TickTurning(float deltaTime)
        {
            currentTurnTime += deltaTime;

            float t = turningTime > 0.0001f ? Mathf.Clamp01(currentTurnTime / turningTime) : 1f;
            Quaternion aim = Quaternion.LookRotation(GetHeading());
            transform.rotation = Quaternion.Slerp(transform.rotation, aim, t);

            SetVelocity(rb, transform.forward * GetVelocity(rb).magnitude);

            if (t >= 1f)
            {
                state = State.Targeting;
            }
        }

        void FixedUpdate()
        {
            if (!launched || paused || consumed)
            {
                return;
            }

            if (state != State.Targeting || target == null)
            {
                return;
            }

            if (Mathf.Abs(acceleration) < 0.0001f)
            {
                return;
            }

            SetVelocity(rb, GetVelocity(rb) + transform.forward * acceleration * Time.fixedDeltaTime);
        }

        /// <summary>当前应飞的方向：可选带提前量。</summary>
        Vector3 GetHeading()
        {
            if (target == null)
            {
                return transform.forward;
            }

            Vector3 heading;

            if (leadTarget)
            {
                Vector3 aimPoint = BallisticMath.CalculateLinearLeadingTargetPoint(
                    transform.position, target.position, GetTargetVelocity(target),
                    GetVelocity(rb).magnitude, acceleration, Mathf.Max(1, leadingPrecision));

                heading = aimPoint - transform.position;
            }
            else
            {
                heading = target.position - transform.position;
            }

            if (heading.sqrMagnitude < 1e-6f)
            {
                return transform.forward;
            }

            return heading.normalized;
        }

        void ResetWobble()
        {
            currentWobbleTime = 0f;
            currentTurnTime = 0f;
            wobbleChangeTime = 0f;
            wobbleVector = Vector3.zero;

            wobbleDuration = Random.Range(wobbleTimeRange.x, wobbleTimeRange.y);
            targetWobbleVector = new Vector3(
                Random.Range(-wobbleMagnitude, wobbleMagnitude),
                Random.Range(-wobbleMagnitude, wobbleMagnitude),
                0f);
        }

        void BindTarget(Transform newTarget)
        {
            UnbindTarget();
            target = newTarget;

            if (target == null)
            {
                return;
            }

            Health health = target.GetComponentInParent<Health>();
            if (health != null)
            {
                health.OnDeath += HandleTargetDeath;
            }
        }

        void UnbindTarget()
        {
            if (target == null)
            {
                return;
            }

            Health health = target.GetComponentInParent<Health>();
            if (health != null)
            {
                health.OnDeath -= HandleTargetDeath;
            }
        }

        void HandleTargetDeath(Health health)
        {
            UnbindTarget();
            target = null;
        }
    }
}
