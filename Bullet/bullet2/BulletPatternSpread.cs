/*
 * BulletPatternSpread.cs —— 散射弹：一次发射多个固定角度
 *
 *      bulletCount = 5, spreadAngle = 30
 *      角度 = -15, -7.5, 0, +7.5, +15（相对基准角）
 *
 * 想要「一轮打完再打下一轮」就把 volleyCount 设成 1（默认）；
 * 想要连喷就把 volleyCount 设 0 并调小 interval。
 * 想要一轮之内的弹丸错开时间，设 bulletInterval > 0。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Emitter/Spread")]
    public class BulletPatternSpread : BulletEmitterBase
    {
        [Header("散射")]
        [Tooltip("每轮发射数量")]
        public int bulletCount = 5;

        [Tooltip("总张角（度），bulletCount 在这个角度内均分")]
        public float spreadAngle = 30f;

        [Tooltip("每一发的随机角度抖动 ±度，0 = 完全规整")]
        public float angleJitter = 0f;

        [Tooltip("整轮中心的随机偏移 ±度，让连射不至于完全重合")]
        public float centerJitter = 0f;

        protected override int FillVolleyAngles(float[] buffer, int index)
        {
            float center = centerJitter > 0f
                ? UnityEngine.Random.Range(-centerJitter, centerJitter)
                : 0f;

            int n = BulletPatternMath.Spread(buffer, bulletCount, spreadAngle, center);

            if (angleJitter > 0f)
            {
                for (int i = 0; i < n; i++)
                {
                    buffer[i] += UnityEngine.Random.Range(-angleJitter, angleJitter);
                }
            }
            return n;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            bulletCount = Mathf.Clamp(bulletCount, 0, MaxAnglesPerVolley);
            angleJitter = Mathf.Max(0f, angleJitter);
            centerJitter = Mathf.Max(0f, centerJitter);
        }
    }
}
