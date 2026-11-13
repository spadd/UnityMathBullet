/*
 * BulletTweenFollowingTarget.cs —— 瞬时锁定追踪（原 FollowingTarget）
 *
 * 原理：算出「目标方位 - 当前朝向」，作为偏移交给基类叠加。
 * 因为基类每帧都会把 transform 转向实际飞行方向，所以下一帧会再次对准，
 * 效果就是无转向延迟的追踪（不是平滑转向）。
 * 目标为空时自动退化为直线飞行。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Tween/Following Target")]
    public class BulletTweenFollowingTarget : BulletTweenTargetBase
    {
        protected override Vector3 EvaluateTween(float t)
        {
            if (target == null) return Vector3.forward;

            Vector3 tarDir = target.transform.position - transform.position;
            float flyingRad = (Mathf.Atan2(tarDir.x, tarDir.z) * Mathf.Rad2Deg - transform.eulerAngles.y) * Mathf.Deg2Rad;

            Vector3 res = Vector3.forward;
            res.x = Mathf.Sin(flyingRad);
            res.z = Mathf.Cos(flyingRad);
            return res;
        }
    }
}
