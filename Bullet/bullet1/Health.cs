using System;
using UnityEngine;

namespace AIProjectiles
{
    /// <summary>
    /// 可受伤对象的统一契约。弹体只认这个接口，不关心对面是敌人、建筑还是木箱。
    /// </summary>
    public interface IDamageable
    {
        bool IsDead { get; }

        void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, GameObject source);
    }

    /// <summary>
    /// 最小可用的血量组件。挂到敌人身上即可被弹体命中扣血。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("AI/Damage/Health")]
    public class Health : MonoBehaviour, IDamageable
    {
        [Header("血量")]
        [Tooltip("最大血量")]
        public float maxHealth = 100f;

        [Tooltip("当前血量，运行时只读；放在这里是方便在 Inspector 里观察")]
        public float currentHealth = 100f;

        [Header("死亡")]
        [Tooltip("死亡后是否销毁 GameObject")]
        public bool destroyOnDeath = true;

        [Tooltip("死亡后延迟多久销毁（秒）")]
        public float destroyDelay = 0f;

        /// <summary>死亡回调，参数为自身。弹体用它来解除追踪。</summary>
        public event Action<Health> OnDeath;

        /// <summary>受伤回调，参数为自身与实际伤害值。</summary>
        public event Action<Health, float> OnDamaged;

        public bool IsDead
        {
            get { return currentHealth <= 0f; }
        }

        public float HealthPercent
        {
            get { return maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f; }
        }

        void Awake()
        {
            // 首次运行时把血量补满，避免 Inspector 里留 0 导致一碰就死
            if (currentHealth <= 0f || currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, GameObject source)
        {
            if (IsDead || amount <= 0f)
            {
                return;
            }

            currentHealth -= amount;
            if (OnDamaged != null)
            {
                OnDamaged(this, amount);
            }

            if (currentHealth <= 0f)
            {
                currentHealth = 0f;

                if (OnDeath != null)
                {
                    OnDeath(this);
                }

                if (destroyOnDeath)
                {
                    Destroy(gameObject, destroyDelay);
                }
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f)
            {
                return;
            }

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        }

        public void Revive()
        {
            currentHealth = maxHealth;
        }

        public void Kill()
        {
            TakeDamage(currentHealth, transform.position, Vector3.up, null);
        }
    }
}
