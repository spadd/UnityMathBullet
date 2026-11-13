using UnityEngine;
using UnityEngine.AI;

namespace AIProjectiles
{
    /// <summary>
    /// 弹体基类：负责命中判定、溅射、命中特效、存活时间与暂停恢复。
    /// 子类只需要实现 Launch() 与 Tick()，决定「怎么飞」。
    ///
    /// 挂载要求（Inspector 会自动补上）：Rigidbody + 带 isTrigger 的 Collider。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public abstract class ProjectileBase : MonoBehaviour
    {
        [Header("伤害")]
        [Tooltip("直接命中伤害")]
        public float damage = 10f;

        [Tooltip("溅射伤害，0 表示不溅射")]
        public float splashDamage = 0f;

        [Tooltip("溅射半径，0 表示不溅射")]
        public float splashRadius = 0f;

        [Tooltip("可以造成直接命中的层")]
        public LayerMask hitLayers = ~0;

        [Tooltip("参与溅射检测的层")]
        public LayerMask splashLayers = ~0;

        [Header("存活")]
        [Tooltip("最长存活时间（秒），超时自动销毁")]
        public float selfDestroyTime = 10f;

        [Tooltip("掉到该高度以下自动销毁")]
        public float killHeight = -50f;

        [Tooltip("命中后是否销毁自身")]
        public bool destroyOnHit = true;

        [Header("表现")]
        [Tooltip("命中特效预制体，可留空")]
        public GameObject hitEffectPrefab;

        [Tooltip("命中特效自动销毁时间（秒），0 表示不自动销毁")]
        public float hitEffectLifeTime = 1f;

        [Header("发射")]
        [Tooltip("勾选后在 Start 里自动发射一次，方便直接拖到场景里试效果")]
        public bool autoLaunchOnStart = true;

        [Tooltip("手动指定目标，留空则按层自动搜索最近的 IDamageable")]
        public Transform target;

        [Tooltip("自动搜索目标使用的层")]
        public LayerMask targetSearchLayers = ~0;

        [Tooltip("自动搜索目标的半径")]
        public float targetSearchRadius = 100f;

        protected Rigidbody rb;

        /// <summary>已经发射过（由 ApplyVelocity 置位）。</summary>
        protected bool launched;

        /// <summary>已经命中或已销毁，用于防止同一帧重复结算。</summary>
        protected bool consumed;

        /// <summary>被外部暂停。</summary>
        protected bool paused;

        Vector3 storedVelocity;
        float lifeTimer;

        static readonly Collider[] s_OverlapBuffer = new Collider[64];

        protected virtual void Awake()
        {
            rb = GetComponent<Rigidbody>();
            EnsureCollider();
        }

        protected virtual void Start()
        {
            if (autoLaunchOnStart)
            {
                Launch();
            }
        }

        protected virtual void Update()
        {
            if (paused || consumed)
            {
                return;
            }

            lifeTimer += Time.deltaTime;
            if (lifeTimer >= selfDestroyTime || transform.position.y < killHeight)
            {
                Despawn();
                return;
            }

            Tick(Time.deltaTime);
        }

        /// <summary>
        /// 基类声明的虚方法，子类才能用 override 接管（Unity 的 OnDisable 本身不是虚方法）。
        /// </summary>
        protected virtual void OnDisable()
        {
        }

        /// <summary>每帧驱动逻辑，子类在这里写飞行状态机。</summary>
        protected abstract void Tick(float deltaTime);

        /// <summary>发射入口，子类实现具体的瞄准与初速计算。</summary>
        public abstract void Launch();

        // ------------------------------------------------------------------
        // 发射 / 暂停
        // ------------------------------------------------------------------

        /// <summary>设置刚体速度并开始飞行，同时让弹体朝向速度方向。</summary>
        protected void ApplyVelocity(Vector3 velocity)
        {
            rb.isKinematic = false;
            SetVelocity(rb, velocity);

            if (velocity.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.LookRotation(velocity);
            }

            launched = true;
        }

        public virtual void Pause()
        {
            if (paused)
            {
                return;
            }

            paused = true;
            storedVelocity = GetVelocity(rb);
            SetVelocity(rb, Vector3.zero);
            rb.isKinematic = true;
        }

        public virtual void Resume()
        {
            if (!paused)
            {
                return;
            }

            paused = false;
            // 必须先解除 kinematic，否则速度赋值会被物理引擎丢弃
            rb.isKinematic = false;
            SetVelocity(rb, storedVelocity);
        }

        // ------------------------------------------------------------------
        // 命中
        // ------------------------------------------------------------------

        protected virtual void OnTriggerEnter(Collider other)
        {
            if (consumed || !launched || other == null)
            {
                return;
            }

            // 自己的碰撞体不算命中
            if (other.transform.IsChildOf(transform))
            {
                return;
            }

            if (!IsInLayerMask(other.gameObject.layer, hitLayers))
            {
                return;
            }

            IDamageable direct = FindDamageable(other);
            if (direct == null || direct.IsDead)
            {
                return;
            }

            Vector3 hitPoint = other.ClosestPoint(transform.position);
            Vector3 hitNormal = transform.position - hitPoint;
            hitNormal = hitNormal.sqrMagnitude > 1e-6f ? hitNormal.normalized : -transform.forward;

            consumed = true;

            direct.TakeDamage(damage, hitPoint, hitNormal, gameObject);
            ApplySplash(other, hitPoint);
            SpawnHitEffect(hitPoint, hitNormal);

            if (destroyOnHit)
            {
                Despawn();
            }
        }

        /// <summary>球形溅射：跳过被直接命中的那个碰撞体，并逐个判断存活。</summary>
        protected int ApplySplash(Collider directCollider, Vector3 center)
        {
            if (splashRadius <= 0f || splashDamage <= 0f)
            {
                return 0;
            }

            int count = Physics.OverlapSphereNonAlloc(center, splashRadius, s_OverlapBuffer,
                                                     splashLayers, QueryTriggerInteraction.Ignore);

            int hits = 0;
            for (int i = 0; i < count; i++)
            {
                Collider collider = s_OverlapBuffer[i];
                if (collider == null || collider == directCollider)
                {
                    continue;
                }

                IDamageable splashTarget = FindDamageable(collider);
                if (splashTarget == null || splashTarget.IsDead)
                {
                    continue;
                }

                splashTarget.TakeDamage(splashDamage, collider.ClosestPoint(center), Vector3.up, gameObject);
                hits++;
            }

            return hits;
        }

        protected void SpawnHitEffect(Vector3 position, Vector3 normal)
        {
            if (hitEffectPrefab == null)
            {
                return;
            }

            Quaternion rotation = normal.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(normal)
                : Quaternion.identity;

            GameObject effect = Instantiate(hitEffectPrefab, position, rotation);
            if (hitEffectLifeTime > 0f)
            {
                Destroy(effect, hitEffectLifeTime);
            }
        }

        protected virtual void Despawn()
        {
            consumed = true;
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------
        // 工具
        // ------------------------------------------------------------------

        /// <summary>从碰撞体往上找 IDamageable，支持碰撞体在子节点、脚本在父节点。</summary>
        protected static IDamageable FindDamageable(Collider collider)
        {
            if (collider == null)
            {
                return null;
            }

            return collider.GetComponentInParent<IDamageable>();
        }

        /// <summary>按层搜索最近的活着的目标。</summary>
        protected virtual Transform ResolveTarget()
        {
            if (target != null)
            {
                return target;
            }

            int count = Physics.OverlapSphereNonAlloc(transform.position, targetSearchRadius, s_OverlapBuffer,
                                                     targetSearchLayers, QueryTriggerInteraction.Ignore);

            Transform nearest = null;
            float nearestSqrDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider collider = s_OverlapBuffer[i];
                if (collider == null || collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                IDamageable candidate = FindDamageable(collider);
                if (candidate == null || candidate.IsDead)
                {
                    continue;
                }

                float sqrDistance = (collider.transform.position - transform.position).sqrMagnitude;
                if (sqrDistance < nearestSqrDistance)
                {
                    nearestSqrDistance = sqrDistance;
                    nearest = collider.transform;
                }
            }

            return nearest;
        }

        /// <summary>读取目标速度：优先刚体，其次 NavMeshAgent，都没有就当静止。</summary>
        protected static Vector3 GetTargetVelocity(Transform targetTransform)
        {
            if (targetTransform == null)
            {
                return Vector3.zero;
            }

            Rigidbody body = targetTransform.GetComponentInParent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                return GetVelocity(body);
            }

            NavMeshAgent agent = targetTransform.GetComponentInParent<NavMeshAgent>();
            if (agent != null && agent.enabled)
            {
                return agent.velocity;
            }

            return Vector3.zero;
        }

        protected static bool IsInLayerMask(int layer, LayerMask mask)
        {
            return (mask.value & (1 << layer)) != 0;
        }

        /// <summary>Rigidbody.velocity 在 Unity 6 改名为 linearVelocity，这里做版本兼容。</summary>
        protected static Vector3 GetVelocity(Rigidbody body)
        {
#if UNITY_6000_0_OR_NEWER
            return body.linearVelocity;
#else
            return body.velocity;
#endif
        }

        protected static void SetVelocity(Rigidbody body, Vector3 velocity)
        {
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = velocity;
#else
            body.velocity = velocity;
#endif
        }

        /// <summary>空气阻力会让抛物线解算失效，统一清零。</summary>
        protected static void ClearDamping(Rigidbody body)
        {
#if UNITY_6000_0_OR_NEWER
            body.linearDamping = 0f;
            body.angularDamping = 0f;
#else
            body.drag = 0f;
            body.angularDrag = 0f;
#endif
        }

        /// <summary>没有碰撞体就补一个球形触发器；有碰撞体但不是触发器则给出提示。</summary>
        void EnsureCollider()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            if (colliders == null || colliders.Length == 0)
            {
                SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
                sphere.radius = 0.2f;
                sphere.isTrigger = true;
                return;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null && colliders[i].isTrigger)
                {
                    return;
                }
            }

            Debug.LogWarning("[ProjectileBase] " + name + " 上的 Collider 不是 Trigger，OnTriggerEnter 不会触发。已自动改为 Trigger。");
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].isTrigger = true;
                }
            }
        }
    }
}
