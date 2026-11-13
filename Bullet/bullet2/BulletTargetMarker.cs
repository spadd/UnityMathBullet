/*
 * ============================================================================
 *  BulletTargetMarker.cs
 *  ---------------------------------------------------------------------------
 *  轨迹组件的配套标记：只提供「阵营」和「是否死亡」两个信息，
 *  供 BulletTweenFollowingTarget / BulletTweenBoomerang 在发射瞬间挑目标。
 *
 *  不含任何血量、伤害、受击逻辑 —— 命中判定已整体移除。
 *  替代原项目的 ChaState.side / ChaState.dead。
 *
 *  注意：目标搜索走物理查询，所以目标身上必须有 Collider；
 *  没挂的话本组件会自动补一个胶囊体（可在 Inspector 关掉）。
 * ============================================================================
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    /// <summary>轨迹组件用来识别阵营的最小接口</summary>
    public interface IBulletTeam
    {
        int TeamId { get; }
        bool IsDead { get; }
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Bullet/Bullet Team Tag")]
    public class BulletTargetMarker : MonoBehaviour, IBulletTeam
    {
        [Header("阵营")]
        [Tooltip("阵营 id，与轨迹组件的 caster 阵营比较后决定敌我")]
        public int teamId = 0;

        [Header("状态")]
        [Tooltip("死亡的目标不会被 NearestEnemy 选中")]
        public bool isDead = false;

        [Tooltip("没有 Collider 时自动补一个胶囊体，保证能被物理查询找到")]
        public bool autoCreateColliderIfMissing = true;

        public int TeamId { get { return teamId; } }
        public bool IsDead { get { return isDead; } }

        private void Awake()
        {
            EnsureCollider();
        }

        [ContextMenu("切换死亡状态")]
        public void ToggleDead()
        {
            isDead = !isDead;
        }

        private void EnsureCollider()
        {
            if (!autoCreateColliderIfMissing) return;
            if (GetComponent<Collider>() != null) return;
            if (GetComponentInChildren<Collider>() != null) return;

            CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f;
            capsule.height = 2f;
            capsule.center = new Vector3(0f, 1f, 0f);

            Debug.LogWarning("[BulletTargetMarker] 未找到 Collider，已自动添加 CapsuleCollider：" + name, this);
        }
    }
}
