/*
 * ============================================================================
 *  BulletEmitterBase.cs
 *  ---------------------------------------------------------------------------
 *  发射器基类：只负责「什么时候、按什么角度把弹丸扔出去」，
 *  不关心弹丸怎么飞 —— 弹丸 Prefab 上挂哪个 BulletTweenBase 子类就是哪种飞行。
 *
 *  子类只需要实现 FillVolleyAngles()：给出一轮要发射的角度（相对基准角的偏移）。
 *  一种弹幕形态一个脚本：
 *
 *      BulletPatternSpread   散射     一轮同时打出多个固定角度
 *      BulletPatternRing     环形     一轮铺满一圈（可每轮整体旋转）
 *      BulletPatternFan      扇形     一轮张开一个扇形，中心逐轮扫动
 *      BulletPatternSpiral   螺旋     每轮按固定角步递增，形成螺旋线
 *      BulletPatternWave     波次     多波发射，每波数量可递增
 *
 *  节奏由基类统一调度，子类不必写计时：
 *      startDelay → [第 0 轮] --interval--> [第 1 轮] --> ... --> volleyCount 轮后 Finished
 *  一轮内部可以用 bulletInterval 把弹丸拆成一发一发地打（0 = 同一帧全发）。
 *
 *  volleyCount = 0 表示无限发射，直到手动 StopEmit()。
 * ============================================================================
 */

using System;
using UnityEngine;

namespace AI2.BulletSystem
{
    [DisallowMultipleComponent]
    public abstract class BulletEmitterBase : MonoBehaviour
    {
        /// <summary>一轮最多能装多少发，超出部分被丢弃</summary>
        public const int MaxAnglesPerVolley = 128;

        /// <summary>单步最小间隔，避免 interval = 0 时死循环</summary>
        protected const float MinStep = 0.0001f;

        [Header("弹丸")]
        [Tooltip("弹丸 Prefab，需挂一个 BulletTweenBase 子类（Linear / Parabola / BombRolling ...）")]
        public BulletTweenBase bulletPrefab;

        [Tooltip("发射点，留空用自身位置")]
        public Transform muzzle;

        [Tooltip("施法者，会写进追踪类弹丸的 caster")]
        public GameObject caster;

        [Tooltip("弹丸的父节点，留空则挂在场景根节点")]
        public Transform bulletParent;

        [Tooltip("覆盖弹丸速度，<= 0 表示沿用 Prefab 上的值")]
        public float bulletSpeed = 0f;

        [Tooltip("覆盖弹丸寿命，<= 0 表示沿用 Prefab 上的值")]
        public float bulletDuration = 0f;

        [Header("发射基准")]
        [Tooltip("基准角（度），0 = 朝 +Z；各形态的角度都相对它偏移")]
        public float fireDegree = 0f;

        [Tooltip("勾选则用自身当前朝向作为基准角（转向前方喷射）")]
        public bool useSelfRotation = false;

        [Header("节奏")]
        [Tooltip("启动后延迟多少秒开始")]
        public float startDelay = 0f;

        [Tooltip("总轮数；0 = 无限发射，直到手动 StopEmit")]
        public int volleyCount = 1;

        [Tooltip("轮间隔 秒")]
        public float interval = 0.25f;

        [Tooltip("同一轮内弹丸之间的间隔，0 = 同一帧全部打出")]
        public float bulletInterval = 0f;

        [Tooltip("Start 时自动开始")]
        public bool autoStart = true;

        [Header("运行状态（只读）")]
        [SerializeField] protected bool emitting;
        [SerializeField] protected int volleyIndex;
        [SerializeField] protected int spawnedTotal;

        /// <summary>每发出一个弹丸时触发（参数：发射器, 弹丸）</summary>
        public event Action<BulletEmitterBase, BulletTweenBase> BulletSpawned;

        /// <summary>每轮打完时触发（参数：发射器, 轮序号）</summary>
        public event Action<BulletEmitterBase, int> VolleyFired;

        /// <summary>全部轮次打完时触发（无限模式不会触发）</summary>
        public event Action<BulletEmitterBase> Finished;

        private readonly float[] angleBuffer = new float[MaxAnglesPerVolley];
        private float timer;
        private int cursor;
        private int count;
        private bool volleyPending;

        public bool IsEmitting { get { return emitting; } }

        /// <summary>已经开始的轮数（含正在进行的这一轮）</summary>
        public int VolleyIndex { get { return volleyIndex; } }

        /// <summary>累计发出的弹丸数</summary>
        public int SpawnedTotal { get { return spawnedTotal; } }

        /// <summary>当前基准角：勾了 useSelfRotation 就取自身朝向</summary>
        public float BaseDegree
        {
            get { return useSelfRotation ? transform.eulerAngles.y : fireDegree; }
        }

        /// <summary>总轮数，子类可覆盖（例如波次模式想另起字段）</summary>
        protected virtual int TotalVolleys { get { return volleyCount; } }

        #region Unity 消息

        protected virtual void Start()
        {
            if (autoStart) StartEmit();
        }

        protected virtual void Update()
        {
            if (!emitting) return;

            timer -= Time.deltaTime;

            // guard 防止 interval 极小或一轮 0 发时在同一帧死循环
            int guard = 0;
            while (emitting && timer <= 0f && guard++ < 512)
            {
                if (!volleyPending)
                {
                    count = Mathf.Clamp(FillVolleyAngles(angleBuffer, volleyIndex), 0, angleBuffer.Length);
                    cursor = 0;
                    volleyPending = true;
                }

                if (cursor < count)
                {
                    if (bulletInterval > 0f)
                    {
                        SpawnBullet(angleBuffer[cursor]);
                        cursor++;
                        if (cursor < count)
                        {
                            timer += Mathf.Max(MinStep, bulletInterval);
                            continue; // 本轮还没打完，先等下一发
                        }
                    }
                    else
                    {
                        // 同一帧全部打出
                        while (cursor < count)
                        {
                            SpawnBullet(angleBuffer[cursor]);
                            cursor++;
                        }
                    }
                }

                volleyPending = false;
                int fired = volleyIndex;
                volleyIndex++;

                if (VolleyFired != null) VolleyFired(this, fired);

                if (TotalVolleys > 0 && volleyIndex >= TotalVolleys)
                {
                    Finish();
                    break;
                }

                timer += Mathf.Max(MinStep, GetInterval(volleyIndex));
            }
        }

        protected virtual void OnValidate()
        {
            interval = Mathf.Max(0f, interval);
            bulletInterval = Mathf.Max(0f, bulletInterval);
            startDelay = Mathf.Max(0f, startDelay);
            volleyCount = Mathf.Max(0, volleyCount);
        }

        #endregion

        #region 子类接口

        /// <summary>
        /// 填充这一轮要发射的角度（相对基准角的偏移，度），返回写入数量。
        /// 数组长度固定为 MaxAnglesPerVolley，返回值会被夹紧，不必自己处理越界。
        /// </summary>
        protected abstract int FillVolleyAngles(float[] buffer, int index);

        /// <summary>下一轮开始前要等多久，默认用 interval；波次模式会覆盖</summary>
        protected virtual float GetInterval(int nextVolleyIndex)
        {
            return interval;
        }

        #endregion

        #region 控制

        /// <summary>开始（或重头开始）发射</summary>
        public virtual void StartEmit()
        {
            if (bulletPrefab == null)
            {
                Debug.LogError("[BulletEmitter] 没有指定 bulletPrefab，无法发射。", this);
                return;
            }

            emitting = true;
            volleyPending = false;
            cursor = 0;
            count = 0;
            volleyIndex = 0;
            spawnedTotal = 0;
            timer = Mathf.Max(0f, startDelay);
        }

        /// <summary>停止发射（当前轮打完后不再开始新轮）</summary>
        public virtual void StopEmit()
        {
            emitting = false;
            volleyPending = false;
        }

        /// <summary>立刻补打一轮，不影响正在跑的节奏</summary>
        public virtual void FireOnce()
        {
            if (bulletPrefab == null)
            {
                Debug.LogError("[BulletEmitter] 没有指定 bulletPrefab，无法发射。", this);
                return;
            }

            int n = Mathf.Clamp(FillVolleyAngles(angleBuffer, volleyIndex), 0, angleBuffer.Length);
            for (int i = 0; i < n; i++) SpawnBullet(angleBuffer[i]);

            int fired = volleyIndex;
            volleyIndex++;
            if (VolleyFired != null) VolleyFired(this, fired);
        }

        /// <summary>运行时改施法者</summary>
        public void SetCaster(GameObject go)
        {
            caster = go;
        }

        protected virtual void Finish()
        {
            emitting = false;
            volleyPending = false;
            if (Finished != null) Finished(this);
        }

        #endregion

        #region 发射单个弹丸

        /// <summary>按「基准角 + angleOffset」发射一枚弹丸</summary>
        public BulletTweenBase SpawnBullet(float angleOffset)
        {
            if (bulletPrefab == null) return null;

            float deg = BaseDegree + angleOffset;
            Vector3 pos = muzzle != null ? muzzle.position : transform.position;
            Quaternion rot = Quaternion.Euler(0f, deg, 0f);

            BulletTweenBase bullet = Instantiate(bulletPrefab, pos, rot, bulletParent);

            bullet.fireDegree = deg;
            if (bulletSpeed > 0f) bullet.speed = bulletSpeed;
            if (bulletDuration > 0f) bullet.duration = bulletDuration;

            // 追踪 / 回力标需要知道施法者是谁
            BulletTweenTargetBase targetTween = bullet as BulletTweenTargetBase;
            if (targetTween != null) targetTween.caster = caster;

            bullet.Launch();

            spawnedTotal++;
            if (BulletSpawned != null) BulletSpawned(this, bullet);
            return bullet;
        }

        #endregion
    }
}
