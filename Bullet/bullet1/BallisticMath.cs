using UnityEngine;

namespace AIProjectiles
{
    /// <summary>
    /// 发射模式。
    /// </summary>
    public enum BallisticFireMode
    {
        /// <summary>已知初速，反解发射角。</summary>
        UseLaunchSpeed,

        /// <summary>已知发射角，反解初速。</summary>
        UseLaunchAngle
    }

    /// <summary>
    /// 抛物线的两条解（高抛 / 低抛）之间的取舍策略。
    /// </summary>
    public enum BallisticArcHeight
    {
        /// <summary>强制使用高抛解。</summary>
        UseHigh,

        /// <summary>强制使用低抛解（直射）。</summary>
        UseLow,

        /// <summary>优先高抛，无解时退回低抛。</summary>
        PreferHigh,

        /// <summary>优先低抛，无解时退回高抛。</summary>
        PreferLow
    }

    /// <summary>
    /// 弹道数学工具：全部为纯静态函数，不依赖场景对象，可在编辑器里直接做单元测试。
    /// 约定：所有 gravity 参数一律为「正数大小」，内部不做符号翻转。
    /// </summary>
    public static class BallisticMath
    {
        public const float DefaultGravity = 9.81f;

        const float MinDistance = 0.0001f;
        const float MinSpeed = 0.0001f;

        /// <summary>把外部传入的重力统一成正值大小，非法值退回地球重力。</summary>
        public static float SafeGravity(float gravity)
        {
            return gravity > MinDistance ? gravity : DefaultGravity;
        }

        // ------------------------------------------------------------------
        // 线性（无重力）
        // ------------------------------------------------------------------

        /// <summary>由起点指向目标的单位方向乘以初速。</summary>
        public static Vector3 CalculateLinearFireVector(Vector3 firePosition, Vector3 targetPosition, float launchSpeed)
        {
            if (launchSpeed < MinSpeed)
            {
                launchSpeed = MinSpeed;
            }

            Vector3 delta = targetPosition - firePosition;
            if (delta.sqrMagnitude < 1e-8f)
            {
                return Vector3.forward * launchSpeed;
            }

            return delta.normalized * launchSpeed;
        }

        /// <summary>
        /// 匀加速直线运动的飞行时间：t = 2s / (u + v_end)，其中 v_end = sqrt(u² + 2as)。
        /// 无解（减速到不了）时返回 NaN。
        /// </summary>
        public static float CalculateLinearFlightTime(Vector3 firePosition, Vector3 targetPosition, float launchSpeed, float acceleration)
        {
            float distance = Vector3.Distance(firePosition, targetPosition);
            if (distance < MinDistance)
            {
                return 0f;
            }

            float endSpeedSqr = launchSpeed * launchSpeed + 2f * acceleration * distance;
            if (endSpeedSqr < 0f)
            {
                return float.NaN;
            }

            float endSpeed = Mathf.Sqrt(endSpeedSqr);
            float denominator = launchSpeed + endSpeed;
            if (denominator < 1e-6f)
            {
                return float.NaN;
            }

            return 2f * distance / denominator;
        }

        /// <summary>
        /// 用不动点迭代求移动目标的提前量落点。precision 为迭代次数，0 表示不提前。
        /// </summary>
        public static Vector3 CalculateLinearLeadingTargetPoint(Vector3 firePosition, Vector3 targetPosition, Vector3 targetVelocity,
                                                                float launchSpeed, float acceleration, int precision = 2)
        {
            if (precision <= 0 || targetVelocity.sqrMagnitude < 1e-8f)
            {
                return targetPosition;
            }

            Vector3 testPosition = targetPosition;
            for (int i = 0; i < precision; i++)
            {
                float impactTime = CalculateLinearFlightTime(firePosition, testPosition, launchSpeed, acceleration);
                if (float.IsNaN(impactTime) || float.IsInfinity(impactTime))
                {
                    return targetPosition;
                }

                testPosition = targetPosition + targetVelocity * impactTime;
            }

            return testPosition;
        }

        // ------------------------------------------------------------------
        // 抛物线（受重力）
        // ------------------------------------------------------------------

        /// <summary>
        /// 由指定角度与起止点构建初始速度向量。
        /// 由 x = v·cosθ·t 与 y = v·sinθ·t - ½g t² 消去 t 得：
        /// v² = g·d² / (2cos²θ·(d·tanθ + dropHeight))，其中 dropHeight = 发射点.y - 目标.y（正数=目标在下方）。
        /// 无解时返回 Vector3.zero。
        /// </summary>
        public static Vector3 CalculateBallisticFireVectorFromAngle(Vector3 firePosition, Vector3 targetPosition, float launchAngle, float gravity)
        {
            gravity = SafeGravity(gravity);
            float angle = Mathf.Clamp(launchAngle, -89.5f, 89.5f);

            Vector3 flatTarget = targetPosition;
            flatTarget.y = firePosition.y;
            float distance = Vector3.Distance(flatTarget, firePosition);
            float dropHeight = firePosition.y - targetPosition.y;

            float theta = angle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(theta);
            if (cos < MinDistance)
            {
                return Vector3.zero;
            }

            float denominator = 2f * distance * Mathf.Sin(theta) + 2f * dropHeight * cos;
            if (denominator < MinDistance)
            {
                return Vector3.zero;
            }

            float speed = distance * Mathf.Sqrt(gravity) * Mathf.Sqrt(1f / cos) / Mathf.Sqrt(denominator);
            if (float.IsNaN(speed) || float.IsInfinity(speed) || speed < MinSpeed)
            {
                return Vector3.zero;
            }

            return DirectionFromAngle(firePosition, targetPosition, angle) * speed;
        }

        /// <summary>
        /// 已知初速，反解发射角。判别式 b = sqrt(v⁴ - g(g·d² + 2·y·v²))，y 为「目标减去发射点」的高度差。
        /// 超出射程 / 目标过高时返回 NaN。
        /// </summary>
        public static float CalculateBallisticFireAngle(Vector3 firePosition, Vector3 targetPosition, float launchSpeed,
                                                        BallisticArcHeight arcHeight, float gravity)
        {
            gravity = SafeGravity(gravity);
            if (launchSpeed < MinSpeed)
            {
                return float.NaN;
            }

            Vector3 flatTarget = targetPosition;
            flatTarget.y = firePosition.y;
            float distance = Vector3.Distance(flatTarget, firePosition);
            float relativeHeight = targetPosition.y - firePosition.y;

            // 目标与发射点在水平面上重合：只能垂直打。
            if (distance < MinDistance)
            {
                if (relativeHeight < 0f && arcHeight == BallisticArcHeight.UseLow)
                {
                    return -90f;
                }

                return 90f;
            }

            float vSquared = launchSpeed * launchSpeed;
            float discriminant = vSquared * vSquared
                                 - gravity * (gravity * distance * distance + 2f * relativeHeight * vSquared);
            if (discriminant < 0f)
            {
                return float.NaN;
            }

            float b = Mathf.Sqrt(discriminant);
            float denominator = gravity * distance;

            float highAngle = Mathf.Atan((vSquared + b) / denominator) * Mathf.Rad2Deg;
            float lowAngle = Mathf.Atan((vSquared - b) / denominator) * Mathf.Rad2Deg;

            switch (arcHeight)
            {
                case BallisticArcHeight.UseHigh:
                    return highAngle;
                case BallisticArcHeight.UseLow:
                    return lowAngle;
                case BallisticArcHeight.PreferHigh:
                    return float.IsNaN(highAngle) ? lowAngle : highAngle;
                case BallisticArcHeight.PreferLow:
                    return float.IsNaN(lowAngle) ? highAngle : lowAngle;
                default:
                    return highAngle;
            }
        }

        /// <summary>已知初速，直接给出初始速度向量。</summary>
        public static Vector3 CalculateBallisticFireVectorFromVelocity(Vector3 firePosition, Vector3 targetPosition, float launchSpeed,
                                                                      BallisticArcHeight arcHeight, float gravity)
        {
            float angle = CalculateBallisticFireAngle(firePosition, targetPosition, launchSpeed, arcHeight, gravity);
            if (float.IsNaN(angle))
            {
                return Vector3.zero;
            }

            return DirectionFromAngle(firePosition, targetPosition, angle) * launchSpeed;
        }

        /// <summary>
        /// 抛体飞行时间：t = [v·sinθ ± sqrt(v²sin²θ + 2g·dropHeight)] / g。
        /// 两根都存在时，取水平位移更接近真实距离的那一支。
        /// </summary>
        public static float CalculateBallisticFlightTime(Vector3 firePosition, Vector3 targetPosition, float launchSpeed,
                                                        float fireAngle, float gravity)
        {
            gravity = SafeGravity(gravity);

            float dropHeight = firePosition.y - targetPosition.y;

            Vector3 flatDelta = targetPosition - firePosition;
            flatDelta.y = 0f;
            float distance = flatDelta.magnitude;

            float theta = fireAngle * Mathf.Deg2Rad;
            float vSin = launchSpeed * Mathf.Sin(theta);

            float inner = vSin * vSin + 2f * gravity * dropHeight;
            if (inner < 0f)
            {
                return float.NaN;
            }

            float b = Mathf.Sqrt(inner) / gravity;
            float a = vSin / gravity;

            float time1 = a + b;
            float time2 = a - b;

            if (time2 > 0f)
            {
                float cos = Mathf.Cos(theta);
                float distance1 = launchSpeed * cos * time1;
                float distance2 = launchSpeed * cos * time2;
                if (Mathf.Abs(distance - distance2) < Mathf.Abs(distance - distance1))
                {
                    return time2;
                }
            }

            return time1;
        }

        /// <summary>
        /// 抛物线提前量：迭代「算角度 → 算飞行时间 → 推目标新位置」。
        /// 解算失败时退回目标当前位置（而不是世界原点），保证调用方永远拿到可用的落点。
        /// </summary>
        public static Vector3 CalculateBallisticLeadingTargetPoint(Vector3 firePosition, Vector3 targetPosition, Vector3 targetVelocity,
                                                                  float speedOrAngle, BallisticFireMode fireMode,
                                                                  BallisticArcHeight arcHeight, float gravity, int precision = 4)
        {
            if (precision <= 0 || targetVelocity.sqrMagnitude < 1e-8f)
            {
                return targetPosition;
            }

            gravity = SafeGravity(gravity);

            Vector3 testPosition = targetPosition;
            for (int i = 0; i < precision; i++)
            {
                float speed;
                float angle;

                if (fireMode == BallisticFireMode.UseLaunchSpeed)
                {
                    speed = speedOrAngle;
                    angle = CalculateBallisticFireAngle(firePosition, testPosition, speed, arcHeight, gravity);
                }
                else
                {
                    angle = speedOrAngle;
                    speed = CalculateBallisticFireVectorFromAngle(firePosition, testPosition, angle, gravity).magnitude;
                }

                if (float.IsNaN(angle) || speed < MinSpeed)
                {
                    return targetPosition;
                }

                float impactTime = CalculateBallisticFlightTime(firePosition, testPosition, speed, angle, gravity);
                if (float.IsNaN(impactTime) || float.IsInfinity(impactTime) || impactTime <= 0f)
                {
                    return targetPosition;
                }

                testPosition = targetPosition + targetVelocity * impactTime;
            }

            return testPosition;
        }

        /// <summary>
        /// 把水平朝向绕副法线抬起 angle 度，得到带仰角的方向向量。
        /// </summary>
        static Vector3 DirectionFromAngle(Vector3 firePosition, Vector3 targetPosition, float angleDegrees)
        {
            Vector3 flatTarget = targetPosition;
            flatTarget.y = firePosition.y;

            Vector3 direction = flatTarget - firePosition;
            direction.y = 0f;

            if (direction.sqrMagnitude < 1e-8f)
            {
                direction = Vector3.forward;
            }

            direction = direction.normalized;

            Vector3 axis = Vector3.Cross(direction, Vector3.up);
            if (axis.sqrMagnitude < 1e-8f)
            {
                axis = Vector3.right;
            }

            return Quaternion.AngleAxis(angleDegrees, axis.normalized) * direction;
        }
    }
}
