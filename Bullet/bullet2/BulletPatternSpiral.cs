/*
 * BulletPatternSpiral.cs —— 螺旋弹幕
 *
 * 每轮发射 arms 发（臂），每轮整体再加 angleStep 度，连起来就是一条条螺旋线。
 *
 *      arms = 2, angleStep = 12, evenArms = true
 *      → 第 0 轮 0°/180°，第 1 轮 12°/192°，第 2 轮 24°/204° ...
 *
 * 配合 interval 和 bulletSpeed 调密度：步长越大越稀疏，臂数越多越密。
 * angleStep 取负值反向旋转；想做成「旋转花环」可用 BulletPatternRing + spinPerVolley。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Emitter/Spiral")]
    public class BulletPatternSpiral : BulletEmitterBase
    {
        [Header("螺旋")]
        [Tooltip("每轮的臂数（同时发射几条）")]
        public int arms = 2;

        [Tooltip("每轮整体递增的角度（度），负值反向")]
        public float angleStep = 15f;

        [Tooltip("臂是否均分整圈（间距 = 360 / arms）")]
        public bool evenArms = true;

        [Tooltip("evenArms 关闭时使用的臂间距（度）")]
        public float armSpacing = 180f;

        [Tooltip("起始角（度），相对基准角")]
        public float startAngle = 0f;

        protected override int FillVolleyAngles(float[] buffer, int index)
        {
            return BulletPatternMath.Spiral(
                buffer, arms, angleStep, armSpacing, evenArms, startAngle, index);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            arms = Mathf.Clamp(arms, 0, MaxAnglesPerVolley);
        }
    }
}
