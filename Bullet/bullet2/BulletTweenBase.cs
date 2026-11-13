/*
 * ============================================================================
 *  BulletTweenBase.cs
 *  ---------------------------------------------------------------------------
 *  子弹轨迹基类：只负责「把偏移向量变成位移」和生命周期，不含任何命中/碰撞。
 *  一个轨迹一个脚本，挂哪个就是哪种飞行方式：
 *
 *      BulletTweenLinear         匀速直线      （原 tween == null）
 *      BulletTweenFollowingTarget 瞬时追踪      （原 FollowingTarget）
 *      BulletTweenBoomerang      抛出后飞回     （原 CloakBoomerangTween）
 *      BulletTweenSlowlyFaster   逐渐加速       （原 SlowlyFaster）
 *      BulletTweenBombRolling    手雷抛滚+弹跳  （原 BoomBallRolling + SetBombBouncing）
 *      BulletTweenParabola       单段抛物线+落地
 *      BulletTweenMagicMissile   盘旋/俯冲/归位（有状态，自带目标）
 *      BulletTweenWobbleHoming   斜抛乱晃 → 转向 → 锁定加速（有状态，3D 飞行）
 *
 *  子类只需要实现 EvaluateTween(t)：返回「相对当前飞行方向的偏移」，
 *  不是世界方向。Vector3.forward 表示沿原方向、100% 速度。
 *
 *  位移原理（原 BulletState.SetMoveForce）：
 *      moveDeg = baseDeg + atan2(offset.x, offset.z)
 *      其中 baseDeg = fireDegree（useFireDegreeForever 时）或当前 transform 朝向。
 *  所以返回 (sin a, 0, cos a) 就等于把方向偏转 a 弧度，长度是速度倍率。
 * ============================================================================
 */

using System;
using UnityEngine;

namespace AI2.BulletSystem
{
    [DisallowMultipleComponent]
    public abstract class BulletTweenBase : MonoBehaviour
    {
        [Header("飞行")]
        [Tooltip("初速度 米/秒；Tween 返回值是它的倍率")]
        public float speed = 10f;

        [Tooltip("生命周期 秒，到时触发 Expired")]
        public float duration = 3f;

        [Tooltip("发射角度（度）")]
        public float fireDegree = 0f;

        [Tooltip("是否永远以发射角为基准（不跟随自身当前朝向）")]
        public bool useFireDegreeForever = false;

        [Header("结束")]
        [Tooltip("到时自动销毁")]
        public bool autoDestroyOnExpire = true;

        [Tooltip("到时后延迟多少秒再销毁，留给粒子收尾")]
        public float destroyDelay = 0f;

        [Header("运行状态（只读）")]
        [SerializeField] protected float timeElapsed;
        [SerializeField] protected bool isLaunched;

        private Vector3 moveOffset;
        private bool expired;

        /// <summary>已飞行时间（秒）</summary>
        public float TimeElapsed { get { return timeElapsed; } }

        /// <summary>剩余寿命（秒）</summary>
        public float RemainingTime { get { return Mathf.Max(0f, duration - timeElapsed); } }

        public bool IsLaunched { get { return isLaunched; } }
        public bool IsExpired { get { return expired; } }

        /// <summary>上一帧 Tween 返回的偏移向量（调试用）</summary>
        public Vector3 TweenOffset { get { return moveOffset; } }

        /// <summary>发射后触发，可以在这里播枪口特效</summary>
        public event Action<BulletTweenBase> Started;

        /// <summary>寿命结束时触发（不管是否会销毁）</summary>
        public event Action<BulletTweenBase> Expired;

        #region Unity 消息

        protected virtual void Awake()
        {
            // 同一个物体上挂多个轨迹组件会各算各的位移，互相打架，这里提前提醒
            BulletTweenBase[] all = GetComponents<BulletTweenBase>();
            if (all.Length > 1)
            {
                Debug.LogWarning("[BulletTween] 同一物体上挂了 " + all.Length + " 个轨迹组件，位移会叠加，请只保留一个。", this);
            }
        }

        protected virtual void Start()
        {
            if (!isLaunched) Launch();
        }

        protected virtual void OnValidate()
        {
            speed = Mathf.Max(0f, speed);
            duration = Mathf.Max(0f, duration);
            destroyDelay = Mathf.Max(0f, destroyDelay);
        }

        private void FixedUpdate()
        {
            if (expired) return;
            if (!isLaunched) Launch();
            Tick(Time.fixedDeltaTime);
        }

        #endregion

        #region 生命周期

        /// <summary>
        /// 发射：重置计时、对准发射角。运行时可以重复调用（会重新发射）。
        /// 对应原 BulletState.InitByBulletLauncher 的位移相关部分。
        /// </summary>
        public virtual void Launch()
        {
            // 允许延迟销毁期内被重新发射，这里取消未执行的销毁
            CancelInvoke(nameof(DestroySelf));

            isLaunched = true;
            expired = false;
            timeElapsed = 0f;

            transform.rotation = Quaternion.Euler(0f, fireDegree, 0f);

            OnLaunch();

            if (Started != null) Started(this);
        }

        /// <summary>子类在这里做发射时的初始化（捕捉目标、构建弹跳序列等）</summary>
        protected virtual void OnLaunch() { }

        /// <summary>到时结束。不销毁时对象会静止待命，可再次 Launch()。</summary>
        public virtual void Expire()
        {
            if (expired) return;
            expired = true;
            isLaunched = false;

            if (Expired != null) Expired(this);

            if (!autoDestroyOnExpire) return;
            if (destroyDelay > 0f) Invoke(nameof(DestroySelf), destroyDelay);
            else Destroy(gameObject);
        }

        private void DestroySelf()
        {
            Destroy(gameObject);
        }

        /// <summary>直接把寿命走完，下帧走 Expire（对应原 RemoveBullet 的 duration = 0）</summary>
        public void Stop()
        {
            duration = timeElapsed;
        }

        /// <summary>立即结束并销毁</summary>
        public void Kill()
        {
            Expire();
            Destroy(gameObject);
        }

        #endregion

        #region 位移

        /// <summary>每个逻辑帧的推进，子类覆盖时记得调用 base.Tick(dt)</summary>
        protected virtual void Tick(float dt)
        {
            if (!isLaunched || dt <= 0f) return;

            // 与原版顺序一致：先用「当前时间点」求偏移，再移动，最后才推进时间
            moveOffset = EvaluateTween(timeElapsed);
            MoveBy(moveOffset, dt);

            timeElapsed += dt;

            if (timeElapsed >= duration) Expire();
        }

        /// <summary>
        /// 求当前时间点的偏移向量。返回世界方向没有意义，返回的是「相对当前朝向」的偏移：
        /// (0,0,1) = 沿原方向 100% 速度；(1,0,0) = 向右偏 90°。
        /// </summary>
        protected abstract Vector3 EvaluateTween(float t);

        /// <summary>复刻原 BulletState.SetMoveForce 的角度叠加</summary>
        protected virtual void MoveBy(Vector3 offset, float dt)
        {
            float baseDeg = (useFireDegreeForever || timeElapsed <= 0f) ? fireDegree : transform.eulerAngles.y;

            offset.y = 0f;
            float offsetDeg = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            float moveDeg = baseDeg + offsetDeg;

            float speedScale = Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z);
            float rad = moveDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));

            transform.position = transform.position + dir * (speed * speedScale * dt);
            transform.rotation = Quaternion.Euler(0f, moveDeg, 0f);
        }

        #endregion
    }
}
