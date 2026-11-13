/*
 * BulletTweenSlowlyFaster.cs —— 逐渐加速（原 SlowlyFaster）
 *
 * 公式：speedScale = 2t / (t + turningPoint)
 *   t = 0            -> 0     （首帧静止）
 *   t = turningPoint -> 1.0   （100% 速度）
 *   t -> ∞           -> 2.0   （最终趋近 200%）
 * 与原实现一致，注意它不是「到 turningPoint 就封顶 100%」。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Tween/Slowly Faster")]
    public class BulletTweenSlowlyFaster : BulletTweenBase
    {
        [Header("加速")]
        [Tooltip("第几秒达到 100% 速度（最小 1 秒）")]
        public float turningPoint = 5f;

        protected override void OnValidate()
        {
            base.OnValidate();
            turningPoint = Mathf.Max(1f, turningPoint);
        }

        protected override Vector3 EvaluateTween(float t)
        {
            float tp = Mathf.Max(1f, turningPoint);
            return Vector3.forward * (2f * t / (t + tp));
        }
    }
}
