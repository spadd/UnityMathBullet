using UnityEngine;

namespace AIProjectiles
{
    /// <summary>
    /// 抛物线弹体：发射瞬间算好初速，之后完全交给物理引擎，飞行中不再制导。
    /// 适合迫击炮、投石车这类「打提前量」的武器。
    ///
    /// 使用：挂到带 Rigidbody 的预制体上，勾选 autoLaunchOnStart 即可直接播放。
    /// 需要重力参与运算，脚本会自动把 Rigidbody 的 useGravity 设为 true。
    /// </summary>
    [AddComponentMenu("AI/Projectile/Projectile Ballistic")]
    [DisallowMultipleComponent]
    public class ProjectileBallistic : ProjectileBase
    {
        [Header("弹道")]
        [Tooltip("定速求角，还是定角求速")]
        public BallisticFireMode fireMode = BallisticFireMode.UseLaunchSpeed;

        [Tooltip("高抛 / 低抛偏好")]
        public BallisticArcHeight arcPreference = BallisticArcHeight.PreferHigh;

        [Range(-89f, 89f)]
        [Tooltip("定角模式下的发射角（度）")]
        public float firingAngle = 45f;

        [Tooltip("定速模式下的初速（米/秒）")]
        public float startSpeed = 15f;

        [Tooltip("提前量的迭代次数，0 表示不提前")]
        [Range(0, 8)]
        public int leadingPrecision = 4;

        [Header("兜底")]
        [Tooltip("找不到目标时，朝正前方飞出的距离")]
        public float fallbackDistance = 20f;

        protected override void Awake()
        {
            base.Awake();

            ClearDamping(rb);
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public override void Launch()
        {
            Transform aimTarget = ResolveTarget();

            Vector3 targetPoint = aimTarget != null
                ? aimTarget.position
                : transform.position + transform.forward * fallbackDistance;

            Vector3 targetVelocity = GetTargetVelocity(aimTarget);

            FireAtPoint(transform.position, targetPoint, targetVelocity);
        }

        /// <summary>朝静态坐标发射。</summary>
        public void FireAtPoint(Vector3 startPoint, Vector3 targetPoint)
        {
            FireAtPoint(startPoint, targetPoint, Vector3.zero);
        }

        /// <summary>朝移动中的目标发射，会自动计算提前量。</summary>
        public void FireAtPoint(Vector3 startPoint, Vector3 targetPoint, Vector3 targetVelocity)
        {
            transform.position = startPoint;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float speedOrAngle = fireMode == BallisticFireMode.UseLaunchSpeed ? startSpeed : firingAngle;

            Vector3 aimPoint = BallisticMath.CalculateBallisticLeadingTargetPoint(
                startPoint, targetPoint, targetVelocity, speedOrAngle,
                fireMode, arcPreference, gravity, leadingPrecision);

            Vector3 fireVector = fireMode == BallisticFireMode.UseLaunchSpeed
                ? BallisticMath.CalculateBallisticFireVectorFromVelocity(startPoint, aimPoint, startSpeed, arcPreference, gravity)
                : BallisticMath.CalculateBallisticFireVectorFromAngle(startPoint, aimPoint, firingAngle, gravity);

            // 超出射程（无解）时退化为直线，避免弹体原地掉落或朝世界原点飞
            if (fireVector.sqrMagnitude < 1e-6f)
            {
                fireVector = BallisticMath.CalculateLinearFireVector(startPoint, aimPoint, startSpeed);
            }

            ApplyVelocity(fireVector);
        }

        protected override void Tick(float deltaTime)
        {
            if (!launched)
            {
                return;
            }

            // 让弹头始终顺着速度方向，视觉上贴合抛物线
            Vector3 velocity = GetVelocity(rb);
            if (velocity.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(velocity);
            }
        }
    }
}
