/*
 * ============================================================================
 *  WobbleHomingMath.cs
 *  ---------------------------------------------------------------------------
 *  抖动追踪弹的数学层：纯静态、不依赖 MonoBehaviour，
 *  组件与数值测试调用同一份实现。
 *
 *  LinearFlightTime      匀加速直线飞行时间 t = 2d / (u + sqrt(u² + 2ad))
 *  LeadingTargetPoint    移动目标的提前量落点（不动点迭代，移植自 BallisticMath）
 *  ArcHeight             斜抛弧线的相对高度（按「米」自定义，而不是按角度推算）
 *  TiltUp                绕水平副法线抬起角度（按角度抬升，供需要方向抬角的场景）
 *  StepWobble/ApplyWobble 随机抖动的平滑与施加（幅度有界、与帧率无关）
 *  TurnTowards→SlerpDirection  按进度 t 把朝向球面插值到目标方向
 *  Accelerate            带限速的加速
 *  EstimateVelocity      用位置差分估计目标速度（带平滑）
 *
 *  与原 ProjectileWobblingHoming 的差别只有一处，但很重要：
 *  参考实现是每帧 velocity = R(wobbleVector) * velocity，旋转会逐帧累乘，
 *  幅度随帧率线性变化（50fps 下约 350°/s、120fps 就减半），而且航向会随机漂移。
 *  这里改成「把固定的基准航向旋转一个平滑随机量」，幅度有界 ±wobbleMagnitude，
 *  与帧率无关，视觉上才是真的「在航线上乱晃」而不是「整体转圈跑偏」。
 * ============================================================================
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    /// <summary>斜抛弧线的形态</summary>
    public enum LaunchArcMode
    {
        /// <summary>升到弧顶再落回发射高度：投石式，抛出→落地→平飞追击</summary>
        ReturnToStart = 0,

        /// <summary>升到弧顶后保持该高度：从高处俯冲追击</summary>
        HoldPeak = 1
    }

    public static class WobbleHomingMath
    {
        private const float MinDistance = 0.0001f;
        private const float MinSpeed = 0.0001f;

        /// <summary>抖动平滑走完一个变换周期所需的「时间常数倍数」：4 → 约 98%</summary>
        public const float WobbleSmoothingCycles = 4f;

        #region 弹道时间 / 提前量

        /// <summary>
        /// 匀加速直线运动的飞行时间：t = 2d / (u + v_end)，其中 v_end = sqrt(u² + 2ad)。
        /// 减速到不了（判别式 &lt; 0）时返回 NaN。
        /// </summary>
        public static float LinearFlightTime(Vector3 from, Vector3 to, float launchSpeed, float acceleration)
        {
            float distance = Vector3.Distance(from, to);
            if (distance < MinDistance) return 0f;

            float u = Mathf.Max(launchSpeed, MinSpeed);
            float endSqr = u * u + 2f * acceleration * distance;
            if (endSqr < 0f) return float.NaN;

            float end = Mathf.Sqrt(endSqr);
            float denominator = u + end;
            if (denominator < 1e-6f) return float.NaN;

            return 2f * distance / denominator;
        }

        /// <summary>
        /// 移动目标的提前量落点：反复迭代「算飞行时间 → 推目标新位置」。
        /// 解算失败时退回目标当前位置，保证调用方永远拿到可用的落点。
        /// </summary>
        public static Vector3 LeadingTargetPoint(Vector3 from, Vector3 to, Vector3 targetVelocity,
                                                 float launchSpeed, float acceleration, int precision)
        {
            if (precision <= 0 || targetVelocity.sqrMagnitude < 1e-8f) return to;

            Vector3 testPosition = to;
            for (int i = 0; i < precision; i++)
            {
                float impactTime = LinearFlightTime(from, testPosition, launchSpeed, acceleration);
                if (float.IsNaN(impactTime) || float.IsInfinity(impactTime)) return to;

                testPosition = to + targetVelocity * impactTime;
            }

            return testPosition;
        }

        #endregion

        #region 发射

        /// <summary>
        /// 斜抛弧线在进度 u（0~1）处「比发射点高多少米」。
        ///
        ///     ReturnToStart  4h·u(1-u)      对称抛物线，u=0.5 处到顶 h，两端归零
        ///     HoldPeak       h·sin(πu/2)    u=0 起步为 0，u=1 时正好到 h 且斜率为 0
        ///
        /// 与「按角度抬升」的区别：抬高多少米是常量，不随初速和抖动时长漂移 ——
        /// 按角度抬升时，实际高度 = 角度 × 初速 × 抖动时长，而抖动时长是随机的，
        /// 于是每一发的抛高都不一样，根本没法调。
        /// </summary>
        public static float ArcHeight(float u, float peakHeight, LaunchArcMode mode)
        {
            if (peakHeight <= 0f) return 0f;

            float k = Mathf.Clamp01(u);

            if (mode == LaunchArcMode.HoldPeak)
                return peakHeight * Mathf.Sin(k * Mathf.PI * 0.5f);

            return 4f * peakHeight * k * (1f - k);
        }

        /// <summary>
        /// 把方向绕「水平副法线」抬起 angleDeg 度，做出斜着窜出去的手感。
        /// 抬角为 0 或方向本身竖直（无水平副法线）时原样返回。
        /// 注意：抖动追踪弹已改用 ArcHeight 按米控制高度，这里保留给需要方向抬角的场景。
        /// </summary>
        public static Vector3 TiltUp(Vector3 direction, float angleDeg)
        {
            if (direction.sqrMagnitude < 1e-8f) return Vector3.forward;

            Vector3 dir = direction.normalized;

            Vector3 binormal = Vector3.Cross(dir, Vector3.up);
            if (binormal.sqrMagnitude < 1e-8f) return dir; // 竖直方向没有水平副法线

            return RotateAround(dir, binormal.normalized, angleDeg);
        }

        /// <summary>
        /// 绕单位轴旋转，等价于 Quaternion.AngleAxis。
        /// 这里手算四元数而不是调 AngleAxis —— 后者是 ECall 原生绑定，
        /// 脱离 Unity 运行时会抛 SecurityException，数学层就没法做数值验证了。
        /// </summary>
        private static Vector3 RotateAround(Vector3 direction, Vector3 unitAxis, float angleDeg)
        {
            float half = angleDeg * Mathf.Deg2Rad * 0.5f;
            float s = Mathf.Sin(half);

            Quaternion q = new Quaternion(
                unitAxis.x * s, unitAxis.y * s, unitAxis.z * s, Mathf.Cos(half));

            return q * direction;
        }

        #endregion

        #region 抖动

        /// <summary>帧率无关的指数趋近系数：1 - e^(-rate·dt)</summary>
        public static float SmoothFactor(float ratePerSecond, float dt)
        {
            if (ratePerSecond <= 0f || dt <= 0f) return 0f;
            return 1f - Mathf.Exp(-ratePerSecond * dt);
        }

        /// <summary>随机一个抖动欧拉角（只有 X/Y，Z 恒为 0，不产生滚转）</summary>
        public static Vector3 RandomWobbleEuler(float magnitude)
        {
            float m = Mathf.Abs(magnitude);
            return new Vector3(
                Random.Range(-m, m),
                Random.Range(-m, m),
                0f);
        }

        /// <summary>
        /// 抖动量的平滑推进。
        /// 注意不把当前值清零再重新长：绝对角度下清零就是「瞬间回正」，会看到明显抽动。
        /// </summary>
        public static Vector3 StepWobble(Vector3 current, Vector3 target, float changeSpeed, float dt)
        {
            return Vector3.Lerp(current, target,
                SmoothFactor(Mathf.Max(0.01f, changeSpeed) * WobbleSmoothingCycles, dt));
        }

        /// <summary>
        /// 把基准航向按抖动欧拉角旋转，返回单位方向。
        /// 与 Quaternion.Euler(x, y, 0) 等价（Unity 的 ZXY 序在 z=0 时即 Ry·Rx），
        /// 但手算可以避免 ECall，方便脱离 Unity 校验。
        /// </summary>
        public static Vector3 ApplyWobble(Vector3 baseDirection, Vector3 wobbleEuler)
        {
            if (baseDirection.sqrMagnitude < 1e-8f) return Vector3.forward;

            Vector3 dir = baseDirection.normalized;
            dir = RotateAround(dir, Vector3.right, wobbleEuler.x);
            dir = RotateAround(dir, Vector3.up, wobbleEuler.y);

            return dir.sqrMagnitude < 1e-8f ? baseDirection.normalized : dir.normalized;
        }

        #endregion

        #region 转向 / 加速

        /// <summary>
        /// 按进度 t（0~1）把朝向从 current 球面插值到 aim，返回单位方向。
        /// 对应参考实现的 Quaternion.Slerp(rotation, aim, t) —— 因为本弹体不滚转，
        /// 朝向完全可以只由一个 forward 向量决定，这里就在方向空间做，
        /// 顺带避免 Quaternion.LookRotation/Slerp 的 ECall 依赖，便于脱离 Unity 校验。
        /// t=1 时精确返回 aim。
        /// </summary>
        public static Vector3 SlerpDirection(Vector3 current, Vector3 aim, float t)
        {
            if (aim.sqrMagnitude < 1e-8f) return current.sqrMagnitude < 1e-8f ? Vector3.forward : current.normalized;
            if (current.sqrMagnitude < 1e-8f) return aim.normalized;

            Vector3 a = current.normalized;
            Vector3 b = aim.normalized;

            float k = Mathf.Clamp01(t);
            float dot = Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f);
            float theta = Mathf.Acos(dot);

            // 几乎同向 / 反向到无法插值：直接给终值，避免除以 sin≈0
            if (theta < 1e-4f || Mathf.Sin(theta) < 1e-6f) return b;

            float sinTheta = Mathf.Sin(theta);
            float wa = Mathf.Sin((1f - k) * theta) / sinTheta;
            float wb = Mathf.Sin(k * theta) / sinTheta;

            Vector3 result = a * wa + b * wb;
            return result.sqrMagnitude < 1e-8f ? b : result.normalized;
        }

        /// <summary>带限速的加速（maxSpeed &lt;= 0 表示不限）</summary>
        public static float Accelerate(float speed, float acceleration, float maxSpeed, float dt)
        {
            float next = speed + Mathf.Max(0f, acceleration) * dt;
            if (maxSpeed > 0f) next = Mathf.Min(next, maxSpeed);
            return Mathf.Max(next, 0f);
        }

        #endregion

        #region 目标速度估计

        /// <summary>
        /// 用两帧位置差估计目标速度并做平滑。
        /// 目标移动来自动画位移/脚本位移都能覆盖，不依赖 Rigidbody 或 NavMeshAgent。
        /// </summary>
        public static Vector3 EstimateVelocity(Vector3 previousVelocity, Vector3 from, Vector3 to,
                                               float smoothing, float dt)
        {
            if (dt <= 0f) return previousVelocity;

            Vector3 raw = (to - from) / dt;
            return Vector3.Lerp(previousVelocity, raw, SmoothFactor(Mathf.Max(0.01f, smoothing), dt));
        }

        #endregion
    }
}
