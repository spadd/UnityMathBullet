/*
 * BulletPatternWave.cs —— 波次发射
 *
 * 一波一轮：每波在 spreadAngle 内均分 bulletsPerWave 发，波与波之间隔 waveInterval 秒，
 * 每波的弹数按 bulletGrowth 线性递增 —— 典型的「一波比一波猛」压迫感弹幕。
 *
 *      volleyCount = 4（波数，用基类字段）, bulletsPerWave = 3, bulletGrowth = 2
 *      → 3 发、5 发、7 发、9 发，每波间隔 waveInterval 秒
 *
 * 注意：
 *   - 波数用基类的 volleyCount，不是另起字段；
 *   - 波间隔用 waveInterval，基类的 interval 在本脚本里不生效；
 *   - 想要波内也连发，用基类的 bulletInterval。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Emitter/Wave")]
    public class BulletPatternWave : BulletEmitterBase
    {
        [Header("波次")]
        [Tooltip("第 0 波的弹数")]
        public int bulletsPerWave = 5;

        [Tooltip("每波比上一波多几发，0 = 每波数量相同，负值递减")]
        public int bulletGrowth = 1;

        [Tooltip("每波的张角（度）")]
        public float spreadAngle = 30f;

        [Tooltip("每波整体旋转的角度（度），做错位叠加")]
        public float rotatePerWave = 0f;

        [Tooltip("波与波之间的间隔（秒），覆盖基类 interval")]
        public float waveInterval = 0.8f;

        protected override int FillVolleyAngles(float[] buffer, int index)
        {
            int n = BulletPatternMath.WaveCount(bulletsPerWave, bulletGrowth, index, MaxAnglesPerVolley);
            float center = rotatePerWave * index;
            return BulletPatternMath.Spread(buffer, n, spreadAngle, center);
        }

        protected override float GetInterval(int nextVolleyIndex)
        {
            return waveInterval;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            waveInterval = Mathf.Max(0f, waveInterval);
            bulletsPerWave = Mathf.Clamp(bulletsPerWave, 0, MaxAnglesPerVolley);
        }
    }
}
