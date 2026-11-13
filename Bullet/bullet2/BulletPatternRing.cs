/*
 * BulletPatternRing.cs —— 环形弹幕
 *
 *      bulletCount = 12, ringArc = 360  → 每 30° 一发，铺满整圈
 *      bulletCount = 8,  ringArc = 90   → 只铺正面 90°，间距 90/8（closeLoop = true）
 *      closeLoop = false                → 间距 90/7，首尾正好落在弧的两端
 *
 * spinPerVolley ≠ 0 时每轮整体多转一点：设 360/bulletCount 就是「旋转花环」，
 * 设一个小角度（如 7°）就是「错位叠加」的重弹幕。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Emitter/Ring")]
    public class BulletPatternRing : BulletEmitterBase
    {
        [Header("环形")]
        [Tooltip("每轮发射数量")]
        public int bulletCount = 12;

        [Tooltip("覆盖角度（度），360 = 整圈")]
        public float ringArc = 360f;

        [Tooltip("整圈的起始角（度），相对基准角")]
        public float startAngle = 0f;

        [Tooltip("首尾是否算作同一条缝：勾选则间距 = 弧 / 数量（整圈不重叠）")]
        public bool closeLoop = true;

        [Tooltip("每轮整体旋转的角度（度），360/数量 可做旋转花环")]
        public float spinPerVolley = 0f;

        protected override int FillVolleyAngles(float[] buffer, int index)
        {
            return BulletPatternMath.Ring(
                buffer, bulletCount, ringArc, startAngle, closeLoop, spinPerVolley, index);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            bulletCount = Mathf.Clamp(bulletCount, 0, MaxAnglesPerVolley);
        }
    }
}
