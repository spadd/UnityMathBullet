/*
 * ============================================================================
 *  BulletPatternMath.cs
 *  ---------------------------------------------------------------------------
 *  弹幕形态的角度数学，纯静态、不依赖 MonoBehaviour，组件和测试调用同一份代码。
 *  所有角度单位都是「度」，都是相对基准角（fireDegree / 自身朝向）的偏移。
 *
 *  Spread      均分一个张角，中心可偏
 *  Ring        按间距铺满一圈 / 一段弧，可逐轮整体旋转
 *  FanCenter   扇形中心角的扫动轨迹（直线 / 往复 / 循环 / 一次性）
 *  Spiral      每轮整体加固定角步 + 多臂均分
 *  WaveCount   第 index 波的弹数（线性递增）
 * ============================================================================
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    /// <summary>扇形中心角的扫动方式</summary>
    public enum BulletSweepMode
    {
        /// <summary>不扫动，扇形固定在 startAngle</summary>
        None = 0,

        /// <summary>单向循环扫掠，到头瞬间回到起点</summary>
        Loop = 1,

        /// <summary>来回扫掠（默认），到端点折返</summary>
        PingPong = 2,

        /// <summary>只扫一遍，之后停在终点</summary>
        Once = 3
    }

    public static class BulletPatternMath
    {
        private const float Epsilon = 0.0001f;

        /// <summary>
        /// 把 count 发弹丸均分在 arcAngle 张角内，中心为 centerAngle。
        /// count == 1 时直接落在中心。返回实际写入数量。
        /// </summary>
        public static int Spread(float[] buffer, int count, float arcAngle, float centerAngle)
        {
            if (buffer == null) return 0;

            int n = Mathf.Clamp(count, 1, buffer.Length);
            if (n == 1)
            {
                buffer[0] = centerAngle;
                return 1;
            }

            float step = arcAngle / (n - 1);
            float start = centerAngle - arcAngle * 0.5f;

            for (int i = 0; i < n; i++) buffer[i] = start + step * i;
            return n;
        }

        /// <summary>
        /// 环形角：间距 = arcAngle / divisor。
        /// 整圈（|arcAngle| ≥ 359.99）或 closeLoop 时 divisor = count，首尾不重叠；
        /// 否则 divisor = count - 1，让首尾正好落在弧的两端。
        /// </summary>
        public static int Ring(float[] buffer, int count, float arcAngle, float startAngle,
                               bool closeLoop, float spinPerVolley, int volleyIndex)
        {
            if (buffer == null) return 0;

            int n = Mathf.Clamp(count, 1, buffer.Length);
            bool fullCircle = Mathf.Abs(arcAngle) >= 359.99f;
            int divisor = (fullCircle || closeLoop) ? n : Mathf.Max(1, n - 1);

            float spacing = arcAngle / divisor;
            float baseAngle = startAngle + spinPerVolley * volleyIndex;

            for (int i = 0; i < n; i++) buffer[i] = baseAngle + spacing * i;
            return n;
        }

        /// <summary>
        /// 第 volleyIndex 轮的扇形中心角。
        /// 记 x = volleyIndex * sweepStep / sweepRange（单位：整个扫掠范围）：
        ///     Loop       u = frac(x)                    扫到终点后瞬间回到起点
        ///     PingPong   u = 1 - |frac(x, 2) - 1|       到端点折返
        ///     Once       u = clamp01(x)                 扫一遍后停在终点
        /// 返回值 = startAngle + u * sweepRange，即 startAngle 是扫掠的起点角。
        /// </summary>
        public static float FanCenter(float startAngle, float sweepRange, float sweepStep,
                                      BulletSweepMode mode, int volleyIndex)
        {
            if (mode == BulletSweepMode.None) return startAngle;
            if (sweepRange <= Epsilon || Mathf.Abs(sweepStep) <= Epsilon) return startAngle;

            float x = volleyIndex * sweepStep / sweepRange;
            float u;

            switch (mode)
            {
                case BulletSweepMode.Loop:
                    u = Mathf.Repeat(x, 1f);
                    break;

                case BulletSweepMode.PingPong:
                    u = 1f - Mathf.Abs(Mathf.Repeat(x, 2f) - 1f);
                    break;

                case BulletSweepMode.Once:
                    u = Mathf.Clamp01(x);
                    break;

                default:
                    u = 0f;
                    break;
            }

            return startAngle + u * sweepRange;
        }

        /// <summary>
        /// 螺旋角：每轮整体加 angleStep，同一轮内的多条臂按臂间距铺开。
        /// evenArms = true 时臂间距 = 360 / arms（均分整圈），否则用 armSpacing。
        /// angleStep 取负值即反向螺旋。
        /// </summary>
        public static int Spiral(float[] buffer, int arms, float angleStep, float armSpacing,
                                 bool evenArms, float startAngle, int volleyIndex)
        {
            if (buffer == null) return 0;

            int n = Mathf.Clamp(arms, 1, buffer.Length);
            float spacing = evenArms ? 360f / n : armSpacing;
            float baseAngle = startAngle + angleStep * volleyIndex;

            for (int i = 0; i < n; i++) buffer[i] = baseAngle + spacing * i;
            return n;
        }

        /// <summary>第 waveIndex 波的弹数 = baseCount + growth * index，夹在 [1, maxCount]</summary>
        public static int WaveCount(int baseCount, int growth, int waveIndex, int maxCount)
        {
            int n = baseCount + growth * waveIndex;
            return Mathf.Clamp(n, 1, Mathf.Max(1, maxCount));
        }
    }
}
