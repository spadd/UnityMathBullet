/*
 * ============================================================================
 *  MagicMissileSwarm.cs —— 魔法飞弹群控制器（挂在施法者身上）
 *  ---------------------------------------------------------------------------
 *  做三件事：
 *    1. 一次召唤 missileCount 发 BulletTweenMagicMissile，按 360/count 均分相位，
 *       让它们一上来就在头顶围成一圈；
 *    2. 按 diveInterval 一发一发地派活（maxConcurrentDives = 1 即严格依次俯冲），
 *       飞弹收到目标后自己俯冲、命中、销毁；
 *    3. 盯着目标血量：目标一死就清空目标、把正在俯冲的飞弹全部召回盘旋，
 *       再自动找下一个敌人继续派活 —— 也就是「剩下的子弹回到头顶继续盘旋」。
 *
 *  还有一条距离规则：目标跑出 searchRadius 就放弃它（stopAttackOutOfRange），
 *  盘旋中的飞弹立刻停止派发，不再朝范围外的目标飞。已经俯冲出去的不召回，
 *  它们追的是「已经承诺」的目标，半路掉头反而更奇怪。
 *  这条判定放在控制器而不是飞弹里，因为飞弹在 Orbit 状态并不持有目标
 *  （目标只在 AssignTarget 那一刻才写进飞弹），所以「不该攻击」只可能发生在派发口。
 *
 *  飞弹本体只管自己的状态机，队列和索敌全部在这里，
 *  所以「依次发射」和「目标阵亡」这两个跨实例的规则只有一个地方实现。
 * ============================================================================
 */

using System;
using System.Collections.Generic;
using UnityEngine;

namespace AI2.BulletSystem
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Bullet/Magic Missile Swarm")]
    public class MagicMissileSwarm : MonoBehaviour
    {
        [Header("飞弹")]
        [Tooltip("飞弹 Prefab，需要挂 BulletTweenMagicMissile")]
        public BulletTweenMagicMissile missilePrefab;

        [Tooltip("一次召唤多少发")]
        public int missileCount = 6;

        [Tooltip("Start 时自动召唤")]
        public bool castOnStart = true;

        [Tooltip("飞弹的父节点，留空则挂在场景根节点")]
        public Transform missileParent;

        [Tooltip("施法者，留空用自身")]
        public GameObject casterOverride;

        [Header("盘旋样式（召唤时写进每发飞弹）")]
        [Tooltip("头顶锚点（骨骼），留空则用施法者位置 + 偏移")]
        public Transform headAnchor;

        [Tooltip("盘旋中心相对施法者的偏移，默认头顶 2.2 米")]
        public Vector3 orbitCenterOffset = new Vector3(0f, 2.2f, 0f);

        [Tooltip("盘旋半径 米")]
        public float orbitRadius = 1.1f;

        [Tooltip("盘旋角速度 度/秒")]
        public float orbitAngularSpeed = 160f;

        [Tooltip("顺时针盘旋")]
        public bool clockwise = true;

        [Tooltip("上下浮动幅度 米")]
        public float bobAmount = 0.12f;

        [Header("俯冲样式（召唤时写进每发飞弹）")]
        [Tooltip("俯冲基础速度 米/秒")]
        public float diveSpeed = 14f;

        [Tooltip("俯冲加速度 米/秒²")]
        public float diveAcceleration = 30f;

        [Tooltip("召回盘旋的飞行速度 米/秒")]
        public float returnSpeed = 12f;

        [Tooltip("命中即销毁；关闭则命中后飞回盘旋环")]
        public bool destroyOnImpact = true;

        [Header("依次俯冲")]
        [Tooltip("两发俯冲之间的最小间隔 秒")]
        public float diveInterval = 0.12f;

        [Tooltip("同时俯冲的最大数量，1 = 严格依次")]
        public int maxConcurrentDives = 1;

        [Header("索敌")]
        [Tooltip("自动索敌并派发")]
        public bool autoEngage = true;

        [Tooltip("索敌半径 米，以施法者为球心")]
        public float searchRadius = 20f;

        [Tooltip("参与索敌的层")]
        public LayerMask targetMask = ~0;

        [Tooltip("找不到目标时的重试间隔 秒")]
        public float retargetInterval = 0.3f;

        [Tooltip("目标跑出索敌距离就放弃：盘旋中的飞弹不再派发（已俯冲的继续飞完）")]
        public bool stopAttackOutOfRange = true;

        [Tooltip("放弃距离 = searchRadius × 该倍率。1 = 严格按索敌半径；调大一点可做迟滞，避免目标在边缘反复进出")]
        public float releaseRadiusScale = 1f;

        [Header("运行状态（只读）")]
        [SerializeField] private bool casted;
        [SerializeField] private GameObject currentTarget;
        [SerializeField] private int aliveCount;

        [Tooltip("当前目标到施法者的地面距离，-1 = 没有目标")]
        [SerializeField] private float currentTargetDistance = -1f;

        /// <summary>每发飞弹命中时触发（参数：控制器, 飞弹, 目标）</summary>
        public event Action<MagicMissileSwarm, BulletTweenMagicMissile, GameObject> MissileHit;

        /// <summary>每召唤出一发时触发</summary>
        public event Action<MagicMissileSwarm, BulletTweenMagicMissile> MissileSpawned;

        /// <summary>目标变化时触发（参数：控制器, 新目标），传 null 表示失去目标</summary>
        public event Action<MagicMissileSwarm, GameObject> TargetChanged;

        /// <summary>全部飞弹都消耗掉时触发</summary>
        public event Action<MagicMissileSwarm> Emptied;

        private readonly List<BulletTweenMagicMissile> missiles = new List<BulletTweenMagicMissile>();

        private bool hasTarget;
        private float lastDispatchTime = -999f;
        private float nextRetargetTime;
        private int cursor;

        /// <summary>当前存活飞弹数量</summary>
        public int AliveCount { get { return missiles.Count; } }

        /// <summary>当前目标</summary>
        public GameObject CurrentTarget { get { return hasTarget ? currentTarget : null; } }

        public bool IsEngaged { get { return hasTarget; } }

        /// <summary>只读的飞弹列表，调试/UI 用</summary>
        public IReadOnlyList<BulletTweenMagicMissile> Missiles { get { return missiles; } }

        /// <summary>当前目标的地面距离，-1 表示没有目标</summary>
        public float TargetDistance { get { return currentTargetDistance; } }

        /// <summary>放弃攻击的距离阈值（searchRadius × releaseRadiusScale）</summary>
        public float ReleaseRadius
        {
            get { return Mathf.Max(0f, searchRadius) * Mathf.Max(0f, releaseRadiusScale); }
        }

        /// <summary>当前目标是否还在索敌范围内；没有目标时为 false</summary>
        public bool IsTargetInRange()
        {
            return IsPointInRange(currentTarget);
        }

        /// <summary>指定对象是否在索敌范围内（从施法者算起，XZ 平面距离）</summary>
        public bool IsPointInRange(GameObject go)
        {
            if (go == null) return false;

            return MissileDispatch.InRangeXZ(
                CasterGo.transform.position, go.transform.position, ReleaseRadius);
        }

        private GameObject CasterGo
        {
            get { return casterOverride != null ? casterOverride : gameObject; }
        }

        #region Unity 消息

        private void Start()
        {
            if (castOnStart) Cast();
        }

        private void Update()
        {
            PruneDestroyed();
            if (!casted) return;

            aliveCount = missiles.Count;
            currentTargetDistance = hasTarget && currentTarget != null
                ? MissileDispatch.PlanarDistance(
                    CasterGo.transform.position, currentTarget.transform.position)
                : -1f;

            // 自动索敌开着，或者手动指定了目标，才需要跑派发逻辑
            if (autoEngage || hasTarget) TickEngage();
        }

        #endregion

        #region 对外控制

        /// <summary>召唤：清掉旧的，重新生成一整圈飞弹并开始盘旋</summary>
        public void Cast()
        {
            if (missilePrefab == null)
            {
                Debug.LogError("[MagicMissileSwarm] 没有指定 missilePrefab，无法召唤。", this);
                return;
            }

            Dismiss();

            GameObject caster = CasterGo;
            int total = Mathf.Max(0, missileCount);
            for (int i = 0; i < total; i++) SpawnOne(caster, i);

            casted = missiles.Count > 0;
            lastDispatchTime = -999f;
            nextRetargetTime = 0f;

            SetTarget(null);
        }

        /// <summary>召回：放弃目标，所有飞弹回到盘旋环</summary>
        public void Recall()
        {
            SetTarget(null);

            for (int i = 0; i < missiles.Count; i++)
            {
                if (missiles[i] == null) continue;
                missiles[i].ReturnToOrbit();
            }
        }

        /// <summary>解散：销毁全部飞弹</summary>
        public void Dismiss()
        {
            for (int i = 0; i < missiles.Count; i++)
            {
                BulletTweenMagicMissile m = missiles[i];
                if (m == null) continue;

                m.Impact -= HandleMissileImpact;
                Destroy(m.gameObject);
            }

            missiles.Clear();
            cursor = 0;
            casted = false;
            aliveCount = 0;
            SetTarget(null);
        }

        /// <summary>
        /// 手动指定目标（自动索敌会以它为准；传 null 等于放弃）。
        /// 圈外的目标直接拒绝并返回 false —— 和自动索敌同一条规则，
        /// 否则这里刚设上、下一帧就被 TickEngage 清掉，用起来像"点了没反应"。
        /// </summary>
        public bool SelectTarget(GameObject go)
        {
            if (go != null && stopAttackOutOfRange && !IsPointInRange(go))
            {
                float dis = MissileDispatch.PlanarDistance(
                    CasterGo.transform.position, go.transform.position);

                Debug.LogWarning(
                    "[MagicMissileSwarm] 目标距施法者 " + dis.ToString("0.#") +
                    " 米，超出放弃距离 " + ReleaseRadius.ToString("0.#") + " 米，忽略本次指定。", this);
                return false;
            }

            SetTarget(go);
            if (go == null) Recall();
            return true;
        }

        #endregion

        #region 派发逻辑

        private void TickEngage()
        {
            if (hasTarget && !BulletTargeting.IsAlive(currentTarget))
            {
                // 目标阵亡：清空目标，正在俯冲的召回盘旋，剩下的继续转
                SetTarget(null);
                RecallDiving();
            }

            // 目标跑出索敌范围：盘旋中的飞弹立刻停止攻击（不再派发）。
            // 已经俯冲出去的不召回 —— 它们追的是「已承诺」的目标，半路掉头更难看。
            // 清空目标后下面的重试分支会再用 searchRadius 找一次，
            // 圈外的目标不会被 FindNearestEnemy 返回，所以不会原地复活。
            if (hasTarget && stopAttackOutOfRange && !IsTargetInRange())
            {
                SetTarget(null);
            }

            if (!hasTarget)
            {
                // 手动模式（autoEngage = false）不主动找目标，等 SelectTarget
                if (!autoEngage) return;
                if (Time.time < nextRetargetTime) return;

                nextRetargetTime = Time.time + Mathf.Max(0.05f, retargetInterval);

                GameObject found = FindTarget();
                if (found != null) SetTarget(found);
                return;
            }

            // 依次：间隔 + 并发上限，两条闸门都在 MissileDispatch 里
            int idle = CountIdle();
            if (!MissileDispatch.CanDispatch(
                    Time.time, lastDispatchTime, diveInterval,
                    CountDiving(), maxConcurrentDives, idle))
            {
                return;
            }

            BulletTweenMagicMissile next = TakeIdleMissile();
            if (next == null) return;

            next.AssignTarget(currentTarget);
            lastDispatchTime = Time.time;
        }

        private void SpawnOne(GameObject caster, int index)
        {
            BulletTweenMagicMissile m = Instantiate(
                missilePrefab, transform.position, Quaternion.identity, missileParent);

            m.caster = caster;
            m.searchRadius = searchRadius;
            m.targetMask = targetMask;

            // 盘旋样式
            m.headAnchor = headAnchor;
            m.orbitCenterOffset = orbitCenterOffset;
            m.orbitRadius = orbitRadius;
            m.orbitAngularSpeed = orbitAngularSpeed;
            m.clockwise = clockwise;
            m.bobAmount = bobAmount;

            // 均分相位，一上来就是均匀一圈
            m.orbitStartAngle = 360f * index / Mathf.Max(1, missileCount);

            // 俯冲样式
            m.diveSpeed = diveSpeed;
            m.diveAcceleration = diveAcceleration;
            m.returnSpeed = returnSpeed;
            m.destroyOnImpact = destroyOnImpact;

            // 派活由控制器负责，单发不要自己抢目标，否则会一起起飞
            m.autoAcquire = false;
            m.targetKind = BulletTargetKind.None;

            m.Impact += HandleMissileImpact;
            m.Launch();

            missiles.Add(m);

            if (MissileSpawned != null) MissileSpawned(this, m);
        }

        private void HandleMissileImpact(BulletTweenMagicMissile missile, GameObject target)
        {
            if (MissileHit != null) MissileHit(this, missile, target);
        }

        private void RecallDiving()
        {
            for (int i = 0; i < missiles.Count; i++)
            {
                BulletTweenMagicMissile m = missiles[i];
                if (m == null) continue;
                if (m.State == MagicMissileState.Orbit) continue;

                m.ReturnToOrbit();
            }
        }

        private int CountDiving()
        {
            int n = 0;
            for (int i = 0; i < missiles.Count; i++)
            {
                BulletTweenMagicMissile m = missiles[i];
                if (m != null && m.State == MagicMissileState.Dive) n++;
            }
            return n;
        }

        private int CountIdle()
        {
            int n = 0;
            for (int i = 0; i < missiles.Count; i++)
            {
                BulletTweenMagicMissile m = missiles[i];
                if (m != null && m.State == MagicMissileState.Orbit) n++;
            }
            return n;
        }

        /// <summary>按召唤顺序轮流取一发待命（Orbit）的飞弹</summary>
        private BulletTweenMagicMissile TakeIdleMissile()
        {
            if (missiles.Count == 0) return null;

            for (int i = 0; i < missiles.Count; i++)
            {
                int idx = (cursor + i) % missiles.Count;
                BulletTweenMagicMissile m = missiles[idx];
                if (m == null) continue;
                if (m.State != MagicMissileState.Orbit) continue;

                cursor = (idx + 1) % missiles.Count;
                return m;
            }
            return null;
        }

        private GameObject FindTarget()
        {
            GameObject caster = CasterGo;

            return BulletTargeting.FindNearestEnemy(
                caster.transform.position,
                BulletTargeting.ResolveTeam(caster),
                searchRadius,
                targetMask,
                caster);
        }

        private void SetTarget(GameObject go)
        {
            bool next = go != null;
            if (hasTarget == next && currentTarget == go) return;

            hasTarget = next;
            currentTarget = go;
            if (!next) currentTargetDistance = -1f;

            if (TargetChanged != null) TargetChanged(this, next ? go : null);
        }

        private void PruneDestroyed()
        {
            for (int i = missiles.Count - 1; i >= 0; i--)
            {
                if (missiles[i] == null) missiles.RemoveAt(i);
            }

            aliveCount = missiles.Count;

            if (!casted || missiles.Count > 0) return;

            casted = false;
            SetTarget(null);
            if (Emptied != null) Emptied(this);
        }

        #endregion
    }
}
