/*
 * ============================================================================
 *  MagicMissileMotion.cs
 *  ---------------------------------------------------------------------------
 *  魔法飞弹的几何与运动数学，纯静态、不依赖 MonoBehaviour，
 *  组件和数值测试调用同一份代码。
 *
 *  OrbitPoint     环上的点（角度 0 → +Z，90 → +X，与火球朝向约定一致）
 *  AdvanceAngle   推进盘旋角并归一到 [0, 360)，长时间盘旋不会累积误差
 *  AngleOf        由「相对圆心的向量」反推角度，归位后接续盘旋用它
 *  BobOffset      上下浮动
 *  Dive           俯冲单步（加速 + 到达判定）—— 关键是不许越界抖动
 *
 *  MissileDispatch 控制器的派发闸门（间隔 + 并发数 + 索敌距离）
 * ============================================================================
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    /// <summary>俯冲单步的结果</summary>
    public struct MissileDiveStep
    {
        /// <summary>本步结束后的位置</summary>
        public Vector3 Position;

        /// <summary>累积速度（已含 baseSpeed 下限与 maxSpeed 上限），下一帧原样传回</summary>
        public float Speed;

        /// <summary>本步是否已经到达瞄准点</summary>
        public bool Arrived;
    }

    public static class MagicMissileMotion
    {
        private const float Eps = 0.000001f;

        /// <summary>环上的点：center + (sin a, 0, cos a) * radius</summary>
        public static Vector3 OrbitPoint(Vector3 center, float radius, float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return center + new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);
        }

        /// <summary>推进盘旋角，结果归一到 [0, 360)</summary>
        public static float AdvanceAngle(float angleDeg, float angularSpeed, bool clockwise, float dt)
        {
            float next = angleDeg + angularSpeed * dt * (clockwise ? 1f : -1f);
            return Mathf.Repeat(next, 360f);
        }

        /// <summary>由「相对圆心的向量」反推盘旋角（度，[0,360)）</summary>
        public static float AngleOf(Vector3 fromCenter)
        {
            float deg = Mathf.Atan2(fromCenter.x, fromCenter.z) * Mathf.Rad2Deg;
            return Mathf.Repeat(deg, 360f);
        }

        /// <summary>上下浮动偏移</summary>
        public static float BobOffset(float time, float amplitude, float frequency, float phaseRad)
        {
            if (amplitude <= 0f || frequency <= 0f) return 0f;
            return amplitude * Mathf.Sin(time * frequency * Mathf.PI * 2f + phaseRad);
        }

        /// <summary>
        /// 俯冲单步。
        /// 速度从 baseSpeed 起按 accel 累积（不设上限时一路变快），
        /// 当剩余距离已经小于本步长度时直接贴到瞄准点并标记 Arrived ——
        /// 否则用 MoveTowards 会在最后几帧反复"跨过去再回来"，出现抖动。
        /// </summary>
        public static MissileDiveStep Dive(Vector3 position, Vector3 aim, float currentSpeed,
                                           float baseSpeed, float acceleration, float maxSpeed,
                                           float dt, float arriveDistance)
        {
            MissileDiveStep result;

            // 关键：以 baseSpeed 为起点加速，否则前几帧速度被 baseSpeed 撑着、看不出加速
            float speed = Mathf.Max(currentSpeed, baseSpeed) + acceleration * dt;
            if (maxSpeed > 0f) speed = Mathf.Min(speed, maxSpeed);

            Vector3 delta = aim - position;
            float dist = delta.magnitude;
            float step = speed * dt;

            result.Speed = speed;

            if (dist <= Mathf.Max(arriveDistance, step) || dist <= Eps)
            {
                result.Position = aim;
                result.Arrived = true;
                return result;
            }

            result.Position = position + delta / dist * step;
            result.Arrived = false;
            return result;
        }
    }

    /// <summary>飞弹派发闸门：控制「依次」「并发」以及「超出索敌距离不攻击」</summary>
    public static class MissileDispatch
    {
        /// <summary>
        /// 两点在 XZ 平面上的距离。
        /// 索敌口径是「地面距离」，不把高度算进去 —— 飞弹在头顶 2.2 米盘旋，
        /// 若用 3D 距离，半径 20 的目标会因为这点高度差被判成 20.07 而刚好超距。
        /// </summary>
        public static float PlanarDistance(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x;
            float dz = b.z - a.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// 目标点是否还在交战范围内（XZ 平面，与 BulletTargeting.FindNearestEnemy 的比较口径一致，
        /// 否则会出现「找得到但判定超距」的自相矛盾）。
        /// </summary>
        public static bool InRangeXZ(Vector3 origin, Vector3 targetPoint, float radius)
        {
            float dx = targetPoint.x - origin.x;
            float dz = targetPoint.z - origin.z;
            float r = Mathf.Max(0f, radius);
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>
        /// 这一帧能不能再派一发出去。
        /// now/lastDispatch 用同一个时间基准（组件里是 Time.time）。
        /// </summary>
        public static bool CanDispatch(float now, float lastDispatchTime, float interval,
                                       int divingCount, int maxConcurrent, int idleCount)
        {
            if (idleCount <= 0) return false;
            if (divingCount >= Mathf.Max(1, maxConcurrent)) return false;

            float iv = Mathf.Max(0f, interval);
            if (iv <= 0f) return true;

            return now - lastDispatchTime >= iv;
        }
    }
}
