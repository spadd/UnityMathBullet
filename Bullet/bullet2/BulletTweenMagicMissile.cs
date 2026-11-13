/*
 * ============================================================================
 *  BulletTweenMagicMissile.cs —— 魔法飞弹（盘旋 / 俯冲 / 归位）
 *  ---------------------------------------------------------------------------
 *  三段状态机：
 *
 *      Orbit  在施法者头顶绕圈盘旋（常态，可以一直转下去）
 *        │  AssignTarget(目标)
 *        ▼
 *      Dive   朝目标俯冲，越飞越快，到点触发 Impact
 *        │  打中（destroyOnImpact）或目标阵亡 / 被召回
 *        ▼
 *      Return 飞回盘旋环，落位后无缝接回 Orbit（角度按当前位置反推，不会跳变）
 *
 *  和别的 tween 的差别：位置不是「沿发射角按倍率前进」，而是被目标点拽着走，
 *  所以这里完全接管 Tick，不走基类的 EvaluateTween / MoveBy / duration 到期。
 *  基类的 Launch / Expire / Kill / Started / Expired 仍然可用。
 *
 *  duration 对本组件无效（会被 OnValidate 归零），寿命看 lifetime：
 *      lifetime = 0  一直盘旋，直到打中目标或被召回
 *      lifetime > 0  到点自动消散（适合有持续时间的召唤物）
 *  同理基类的 speed / fireDegree 也不参与运算 —— 速度看 orbitAngularSpeed 和 diveSpeed。
 *
 *  单独使用时勾 autoAcquire（或把基类 targetKind 设为 NearestEnemy），
 *  飞弹会自己找最近的敌人俯冲；挂在 MagicMissileSwarm 下由控制器统一派发，
 *  控制器会把两者都关掉，否则一群飞弹会同时起飞，就没有「依次」可言了。
 * ============================================================================
 */

using System;
using UnityEngine;

namespace AI2.BulletSystem
{
    public enum MagicMissileState
    {
        /// <summary>绕施法者头顶盘旋</summary>
        Orbit = 0,

        /// <summary>朝目标俯冲</summary>
        Dive = 1,

        /// <summary>飞回盘旋环</summary>
        Return = 2
    }

    [AddComponentMenu("Bullet/Tween/Magic Missile")]
    public class BulletTweenMagicMissile : BulletTweenTargetBase
    {
        [Header("盘旋")]
        [Tooltip("头顶锚点（骨骼）。留空则用 caster 位置 + orbitCenterOffset")]
        public Transform headAnchor;

        [Tooltip("盘旋中心相对施法者（或自身生成点）的偏移，默认头顶 2.2 米")]
        public Vector3 orbitCenterOffset = new Vector3(0f, 2.2f, 0f);

        [Tooltip("盘旋半径 米")]
        public float orbitRadius = 1.1f;

        [Tooltip("盘旋角速度 度/秒")]
        public float orbitAngularSpeed = 160f;

        [Tooltip("初始相位 度，多发飞弹靠它错开成均匀一圈")]
        public float orbitStartAngle = 0f;

        [Tooltip("顺时针盘旋")]
        public bool clockwise = true;

        [Tooltip("跟随盘旋点的速度，越大越贴环；太小会切内圈")]
        public float orbitFollowSpeed = 20f;

        [Tooltip("上下浮动幅度 米，0 = 完全水平")]
        public float bobAmount = 0.12f;

        [Tooltip("上下浮动频率 次/秒")]
        public float bobFrequency = 1.2f;

        [Header("俯冲")]
        [Tooltip("俯冲基础速度 米/秒")]
        public float diveSpeed = 14f;

        [Tooltip("俯冲加速度 米/秒²，0 = 匀速俯冲")]
        public float diveAcceleration = 30f;

        [Tooltip("俯冲速度上限，0 = 不限制")]
        public float maxDiveSpeed = 0f;

        [Tooltip("瞄准点相对目标原点的偏移，默认抬高 0.6 米打躯干")]
        public Vector3 aimOffset = new Vector3(0f, 0.6f, 0f);

        [Tooltip("判定命中的距离 米")]
        public float arriveDistance = 0.25f;

        [Tooltip("命中后销毁；关闭则命中后飞回盘旋环")]
        public bool destroyOnImpact = true;

        [Header("归位")]
        [Tooltip("飞回盘旋环的速度 米/秒")]
        public float returnSpeed = 12f;

        [Header("朝向")]
        [Tooltip("让弹体朝向飞行方向（盘旋时朝切向）")]
        public bool alignToVelocity = true;

        [Tooltip("只转 Y 轴，保持竖直；关闭则俯冲时会低头")]
        public bool keepUpright = true;

        [Header("寿命")]
        [Tooltip("盘旋总时长，0 = 一直盘旋直到命中或被召回")]
        public float lifetime = 0f;

        [Header("独立索敌（不挂 Swarm 时用）")]
        [Tooltip("没有控制器时，自己找最近的敌人俯冲")]
        public bool autoAcquire = false;

        [Tooltip("自动索敌的间隔 秒")]
        public float acquireInterval = 0.3f;

        /// <summary>命中时触发（参数：飞弹, 目标）。伤害/特效在这里接。</summary>
        public event Action<BulletTweenMagicMissile, GameObject> Impact;

        private MagicMissileState state = MagicMissileState.Orbit;
        private float orbitAngle;
        private float bobPhase;
        private float currentDiveSpeed;
        private float nextAcquireTime;
        private Vector3 anchorPosition;

        public MagicMissileState State { get { return state; } }
        public bool IsOrbiting { get { return state == MagicMissileState.Orbit; } }
        public bool IsDiving { get { return state == MagicMissileState.Dive; } }

        /// <summary>当前盘旋角（度），调试用</summary>
        public float OrbitAngle { get { return orbitAngle; } }

        /// <summary>当前的盘旋中心（世界坐标）</summary>
        public Vector3 OrbitCenter { get { return GetOrbitCenter(); } }

        #region 生命周期

        protected override void OnLaunch()
        {
            // 不走基类：飞弹不在发射瞬间锁目标，先盘旋等人派活
            casterTeam = BulletTargeting.ResolveTeam(caster != null ? caster : gameObject);

            target = null;
            state = MagicMissileState.Orbit;
            orbitAngle = orbitStartAngle;
            bobPhase = orbitStartAngle * Mathf.Deg2Rad;
            currentDiveSpeed = 0f;
            nextAcquireTime = 0f;
            anchorPosition = transform.position; // 没有 caster 时的备用中心

            transform.position = MagicMissileMotion.OrbitPoint(
                GetOrbitCenter(), orbitRadius, orbitAngle);
        }

        protected override void OnValidate()
        {
            base.OnValidate();

            // 基类 duration 是「沿发射角飞多久」，对盘旋飞弹没有意义，归零避免误解
            duration = 0f;

            orbitRadius = Mathf.Max(0f, orbitRadius);
            orbitFollowSpeed = Mathf.Max(0.01f, orbitFollowSpeed);
            bobAmount = Mathf.Max(0f, bobAmount);
            bobFrequency = Mathf.Max(0f, bobFrequency);
            diveSpeed = Mathf.Max(0.01f, diveSpeed);
            diveAcceleration = Mathf.Max(0f, diveAcceleration);
            maxDiveSpeed = Mathf.Max(0f, maxDiveSpeed);
            arriveDistance = Mathf.Max(0.01f, arriveDistance);
            returnSpeed = Mathf.Max(0.01f, returnSpeed);
            lifetime = Mathf.Max(0f, lifetime);
            acquireInterval = Mathf.Max(0.05f, acquireInterval);
        }

        /// <summary>基类的位移模型在这里不适用（位置由状态机直接设定）</summary>
        protected override Vector3 EvaluateTween(float t)
        {
            return Vector3.forward;
        }

        protected override void Tick(float dt)
        {
            if (!isLaunched || dt <= 0f) return;

            timeElapsed += dt;

            if (lifetime > 0f && timeElapsed >= lifetime)
            {
                Expire();
                return;
            }

            switch (state)
            {
                case MagicMissileState.Orbit: UpdateOrbit(dt); break;
                case MagicMissileState.Dive: UpdateDive(dt); break;
                case MagicMissileState.Return: UpdateReturn(dt); break;
            }
        }

        #endregion

        #region 对外控制

        /// <summary>指派目标，立即进入俯冲。传 null 等于召回。</summary>
        public void AssignTarget(GameObject go)
        {
            if (IsExpired) return;

            if (go == null)
            {
                ReturnToOrbit();
                return;
            }

            target = go;
            currentDiveSpeed = 0f;
            state = MagicMissileState.Dive;
        }

        /// <summary>放弃当前目标，飞回盘旋环（目标阵亡时由控制器调用）</summary>
        public void ReturnToOrbit()
        {
            if (IsExpired) return;

            target = null;
            currentDiveSpeed = 0f;
            state = MagicMissileState.Return;
        }

        #endregion

        #region 三种状态

        private void UpdateOrbit(float dt)
        {
            orbitAngle = MagicMissileMotion.AdvanceAngle(
                orbitAngle, orbitAngularSpeed, clockwise, dt);

            Vector3 center = GetOrbitCenter();
            float bob = MagicMissileMotion.BobOffset(
                timeElapsed, bobAmount, bobFrequency, bobPhase);

            Vector3 desired = MagicMissileMotion.OrbitPoint(center, orbitRadius, orbitAngle)
                              + Vector3.up * bob;

            transform.position = Vector3.MoveTowards(
                transform.position, desired, orbitFollowSpeed * dt);

            FaceTangent();

            if (SeekEnabled) TryAutoAcquire();
        }

        /// <summary>
        /// 是否自己找目标盘旋着打。
        /// 勾 autoAcquire，或者把基类的 targetKind 设为 NearestEnemy，两者等效 ——
        /// 后者沿用其它轨迹脚本的习惯写法。挂在控制器下时控制器会把它置为 None。
        /// </summary>
        private bool SeekEnabled
        {
            get { return autoAcquire || targetKind == BulletTargetKind.NearestEnemy; }
        }

        private void UpdateDive(float dt)
        {
            // 目标中途阵亡 / 被销毁 → 直接回盘旋，不做「打空气」的俯冲
            if (!BulletTargeting.IsAlive(target))
            {
                ReturnToOrbit();
                return;
            }

            Vector3 aim = target.transform.position + aimOffset;
            Vector3 from = transform.position;

            MissileDiveStep step = MagicMissileMotion.Dive(
                from, aim, currentDiveSpeed,
                diveSpeed, diveAcceleration, maxDiveSpeed,
                dt, arriveDistance);

            currentDiveSpeed = step.Speed;
            transform.position = step.Position;
            FaceDirection(aim - from);

            if (step.Arrived) OnImpact();
        }

        private void UpdateReturn(float dt)
        {
            Vector3 center = GetOrbitCenter();
            Vector3 desired = MagicMissileMotion.OrbitPoint(center, orbitRadius, orbitAngle);
            Vector3 delta = desired - transform.position;
            float dist = delta.magnitude;
            float step = returnSpeed * dt;

            // 只在本步就能走到时才吸附，避免提前 0.2 米「跳」到环上
            if (dist <= step)
            {
                transform.position = desired;

                // 用落位后的真实方位反推角度，接着盘旋时不会突然扭一下
                orbitAngle = MagicMissileMotion.AngleOf(transform.position - center);
                state = MagicMissileState.Orbit;
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, desired, step);
            FaceDirection(delta);
        }

        private void OnImpact()
        {
            GameObject hitTarget = target;

            if (Impact != null) Impact(this, hitTarget);

            if (destroyOnImpact) Kill();
            else ReturnToOrbit();
        }

        #endregion

        #region 几何 / 朝向

        private Vector3 GetOrbitCenter()
        {
            if (headAnchor != null) return headAnchor.position;
            if (caster != null) return caster.transform.position + orbitCenterOffset;
            return anchorPosition + orbitCenterOffset;
        }

        private void FaceTangent()
        {
            if (!alignToVelocity) return;

            float rad = orbitAngle * Mathf.Deg2Rad;
            float sign = clockwise ? 1f : -1f;
            Vector3 tangent = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad)) * sign;

            if (tangent.sqrMagnitude < 0.000001f) return;
            transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up);
        }

        private void FaceDirection(Vector3 dir)
        {
            if (!alignToVelocity) return;

            if (keepUpright) dir.y = 0f;
            if (dir.sqrMagnitude < 0.000001f) return;

            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        #endregion

        #region 独立索敌

        private void TryAutoAcquire()
        {
            if (Time.time < nextAcquireTime) return;

            nextAcquireTime = Time.time + acquireInterval;

            GameObject found = BulletTargeting.FindNearestEnemy(
                transform.position, casterTeam, searchRadius, targetMask, gameObject);

            if (found != null) AssignTarget(found);
        }

        #endregion
    }
}
