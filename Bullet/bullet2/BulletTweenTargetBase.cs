/*
 * BulletTweenTargetBase.cs
 * ---------------------------------------------------------------------------
 * 需要「参考目标」的轨迹的中间基类（追踪弹、回力标、魔法飞弹）。
 * 负责：发射瞬间按 targetKind 捕捉一个 GameObject，供子类的 EvaluateTween 使用。
 *
 * 原实现对应 Bullet.targettingFunc 字典：
 *     GetNearestEnemy  -> BulletTargetKind.NearestEnemy
 *     BulletCasterSelf -> BulletTargetKind.CasterSelf
 * 原版是从外部传入的 targets 数组里挑，这里改成物理球查询，
 * 因为组件化之后没有「子弹系统」统一喂数据了。
 *
 * 目标搜索的真实实现抽在 BulletTargeting 里（纯静态），
 * 这样飞弹、弹幕控制器可以共用同一份挑选逻辑，不必各写一遍。
 * ============================================================================
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    /// <summary>发射瞬间的目标捕捉方式</summary>
    public enum BulletTargetKind
    {
        None = 0,
        NearestEnemy = 1,
        CasterSelf = 2
    }

    /// <summary>目标搜索的公共实现（纯静态，不依赖 MonoBehaviour）</summary>
    public static class BulletTargeting
    {
        /// <summary>取阵营 id；取不到返回 -1（视为「未知阵营」）</summary>
        public static int ResolveTeam(GameObject go)
        {
            if (go == null) return -1;
            IBulletTeam team = go.GetComponentInParent<IBulletTeam>();
            return team != null ? team.TeamId : -1;
        }

        /// <summary>
        /// 找最近的敌对目标：物理球查询 → 层级过滤 → 阵营过滤 → 死亡过滤。
        /// 没有 IBulletTeam 的物体被跳过（子弹自身、无标记的场景道具都不会被选中）。
        /// 比较的是 XZ 平面距离平方 —— 与「离得最近」的直觉一致，也不会因为高度差误判。
        /// </summary>
        public static GameObject FindNearestEnemy(Vector3 origin, int casterTeam, float radius,
                                                  LayerMask mask, GameObject ignore = null)
        {
            Collider[] cols = Physics.OverlapSphere(
                origin,
                Mathf.Max(0.01f, radius),
                mask,
                QueryTriggerInteraction.Collide);

            GameObject best = null;
            float bestDis = float.MaxValue;

            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                if (ignore != null && cols[i].gameObject == ignore) continue;

                IBulletTeam team = cols[i].GetComponentInParent<IBulletTeam>();
                if (team == null || team.IsDead) continue;
                if (team.TeamId == casterTeam) continue;

                Vector3 d = cols[i].transform.position - origin;
                float dis2 = d.x * d.x + d.z * d.z;
                if (best == null || dis2 < bestDis)
                {
                    best = cols[i].gameObject;
                    bestDis = dis2;
                }
            }
            return best;
        }

        /// <summary>目标是否还活着（含「对象已被销毁」判定）</summary>
        public static bool IsAlive(GameObject go)
        {
            if (go == null) return false; // Unity 的伪 null 会命中这里
            IBulletTeam team = go.GetComponentInParent<IBulletTeam>();
            return team == null || !team.IsDead;
        }
    }

    [DisallowMultipleComponent]
    public abstract class BulletTweenTargetBase : BulletTweenBase
    {
        [Header("目标")]
        [Tooltip("施法者，用于判断敌我与回力标回程")]
        public GameObject caster;

        [Tooltip("发射瞬间如何选目标")]
        public BulletTargetKind targetKind = BulletTargetKind.NearestEnemy;

        [Tooltip("NearestEnemy 的搜索半径")]
        public float searchRadius = 20f;

        [Tooltip("参与目标搜索的层")]
        public LayerMask targetMask = ~0;

        /// <summary>发射时捕捉到的目标，可能为空</summary>
        public GameObject Target { get { return target; } }

        protected GameObject target;
        protected int casterTeam = -1;

        protected override void OnLaunch()
        {
            casterTeam = BulletTargeting.ResolveTeam(caster);
            target = CaptureTarget();
        }

        /// <summary>目标是否与施法者敌对（取不到阵营时视为敌对）</summary>
        protected bool IsEnemyTeam(int team)
        {
            return team != casterTeam;
        }

        protected GameObject CaptureTarget()
        {
            switch (targetKind)
            {
                case BulletTargetKind.CasterSelf:
                    return caster;
                case BulletTargetKind.NearestEnemy:
                    return FindNearestEnemy();
                default:
                    return null;
            }
        }

        /// <summary>以自身位置为中心找最近的敌人（子类可在运行期反复调用做重新索敌）</summary>
        protected GameObject FindNearestEnemy()
        {
            return BulletTargeting.FindNearestEnemy(
                transform.position, casterTeam, searchRadius, targetMask, gameObject);
        }
    }
}
