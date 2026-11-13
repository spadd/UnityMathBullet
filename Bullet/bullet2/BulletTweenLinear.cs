/*
 * BulletTweenLinear.cs —— 匀速直线飞行
 * 等价于原文件里 tween == null 的情况（BulletManager 直接传 Vector3.forward）。
 * 挂上就沿 fireDegree 方向匀速飞，duration 到了自行销毁。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Tween/Linear")]
    public class BulletTweenLinear : BulletTweenBase
    {
        protected override Vector3 EvaluateTween(float t)
        {
            return Vector3.forward;
        }
    }
}
