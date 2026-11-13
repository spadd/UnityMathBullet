/*
 * BulletTweenBoomerang.cs —— 抛出后飞回施法者（原 CloakBoomerangTween）
 *
 * 时间轴：
 *   t <  backTime：沿发射角飞出，速度倍率 = sin(π·t/backTime) + 0.1
 *                  （0 秒时 0.1 倍、中点 1.1 倍、回头瞬间又回落到 0.1 倍）
 *   t >= backTime：朝目标（通常是 caster）飞回，速度倍率 = sin(π·u) + 0.1，
 *                  u = min((t-backTime)/backTime, 0.5)
 *
 * 回程方向是用 fireDegree 反算的（toRad - fireDegree），靠基类的
 * useFireDegreeForever 把基准角固定成 fireDegree 才能得到正确世界方向，
 * 所以 OnLaunch 里强制打开它。
 *
 * 注意：回程要调用方自己决定何时消失 —— 这里只用 Expired 事件 / duration。
 * 原版是「回到施法者身上时 RemoveBullet」，现在可以用 Caster 距离判断：
 *   var boom = go.GetComponent<BulletTweenBoomerang>();
 *   boom.Expired += b => { ... };
 * 或直接看 IsNearCaster(0.5f)。
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Tween/Boomerang")]
    public class BulletTweenBoomerang : BulletTweenTargetBase
    {
        [Header("回力标")]
        [Tooltip("多少秒后回头")]
        public float backTime = 1f;

        [Tooltip("贴脸判定半径，用于 IsNearCaster()")]
        public float catchRadius = 0.5f;

        protected override void OnLaunch()
        {
            // 回程方向依赖 fireDegree 基准，必须固定
            useFireDegreeForever = true;

            // 回力标默认回自己手上
            if (targetKind == BulletTargetKind.None) targetKind = BulletTargetKind.CasterSelf;

            base.OnLaunch();

            if (target == null && caster != null) target = caster;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            backTime = Mathf.Max(0.01f, backTime);
            catchRadius = Mathf.Max(0f, catchRadius);
        }

        /// <summary>是否已经飞回施法者身边（调用方可据此 Stop / Kill）</summary>
        public bool IsNearCaster()
        {
            if (caster == null) return false;
            if (timeElapsed <= backTime) return false;

            Vector3 d = caster.transform.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= catchRadius * catchRadius;
        }

        protected override Vector3 EvaluateTween(float t)
        {
            float bt = Mathf.Max(0.01f, backTime);

            if (t < bt)
            {
                float rad = t / bt * Mathf.PI;
                return Vector3.forward * (Mathf.Sin(rad) + 0.1f);
            }

            if (target == null) return Vector3.back;

            // 原版这里写的是 Mathf.Min(..., 0.5f)（弧度），回程速度会被钉死在 0.579 倍，
            // 与注释「速度呈 sin 函数」矛盾，按笔误处理改为 π/2。
            float u = Mathf.Min((t - bt) / bt * Mathf.PI, Mathf.PI * 0.5f);
            float scale = Mathf.Sin(u) + 0.1f;

            Vector3 tarDir = target.transform.position - transform.position;
            float toRad = Mathf.Atan2(tarDir.x, tarDir.z) - fireDegree * Mathf.Deg2Rad;

            return new Vector3(Mathf.Sin(toRad) * scale, 0f, Mathf.Cos(toRad) * scale);
        }
    }
}
