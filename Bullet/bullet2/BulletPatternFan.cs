/*
 * BulletPatternFan.cs —— 扇形弹幕 + 扫射
 *
 * 每一轮在 arcAngle 张角内均分 bulletsPerVolley 发，扇形的中心角按 sweepMode 逐轮移动，
 * 于是连起来就是一条扫过去的扇形弹幕（火焰喷射、机枪扫射的观感）。
 *
 *      sweepRange = 90, sweepStep = 6, PingPong, startAngle = -45
 *      → 中心角 -45 → 0 → +45 → 0 → -45 ...（每轮挪 6°，扫满 90° 折返）
 *
 *      sweepRange = 120, sweepStep = 6, Once, startAngle = -60
 *      → 中心角从 -60 一路扫到 +60 后停住（配合 volleyCount = 21）
 *
 * startAngle 是「扫掠起点」，不是中心：区间 = [startAngle, startAngle + sweepRange]。
 * sweepStep 取负值就是反向扫。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Emitter/Fan")]
    public class BulletPatternFan : BulletEmitterBase
    {
        [Header("扇形")]
        [Tooltip("每轮发射数量（扇形内的条数），1 = 单条扫射线")]
        public int bulletsPerVolley = 3;

        [Tooltip("每轮扇形的张角（度）")]
        public float arcAngle = 40f;

        [Header("扫动")]
        [Tooltip("扇形中心扫过的总角度（度），<= 0 表示不扫动")]
        public float sweepRange = 90f;

        [Tooltip("每轮中心移动的角度（度），负值反向")]
        public float sweepStep = 6f;

        [Tooltip("扫动方式")]
        public BulletSweepMode sweepMode = BulletSweepMode.PingPong;

        [Tooltip("扫掠起点角（度），相对基准角；区间 = [起点, 起点 + sweepRange]")]
        public float startAngle = -45f;

        /// <summary>当前轮的扇形中心角（相对基准角），调试用</summary>
        public float CurrentCenter
        {
            get
            {
                return BulletPatternMath.FanCenter(
                    startAngle, sweepRange, sweepStep, sweepMode,
                    Mathf.Max(0, emitting ? volleyIndex - 1 : 0));
            }
        }

        protected override int FillVolleyAngles(float[] buffer, int index)
        {
            float center = BulletPatternMath.FanCenter(
                startAngle, sweepRange, sweepStep, sweepMode, index);

            return BulletPatternMath.Spread(buffer, bulletsPerVolley, arcAngle, center);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            bulletsPerVolley = Mathf.Clamp(bulletsPerVolley, 0, MaxAnglesPerVolley);
        }
    }
}
