using UnityEngine;

/// <summary>
/// Memberikan damage ke PlayerHealth saat pemain menyentuh atau masuk ke kotak ini (misal Blood Effect).
/// Mendukung baik BoxCollider biasa (non-trigger) maupun Is Trigger.
/// </summary>
public class DamageBox : MonoBehaviour
{
    [Header("Pengaturan Damage")]
    [SerializeField] private float damageAmount = 20f;
    [SerializeField] private float damageCooldown = 1.0f;

    private float nextDamageTime;

    private void Awake()
    {
        // Pastikan BoxCollider tetap aktif; jika tidak pakai Trigger, gunakan deteksi jarak/tabrakan
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryDamage(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryDamage(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        TryDamage(collision.collider);
    }

    private void TryDamage(Collider other)
    {
        if (Time.time < nextDamageTime)
        {
            return;
        }

        if (!other.CompareTag("Player"))
        {
            return;
        }

        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health == null)
        {
            health = other.GetComponentInParent<PlayerHealth>();
        }

        if (health != null && !health.IsDead)
        {
            nextDamageTime = Time.time + damageCooldown;
            health.TakeDamage(damageAmount);
        }
    }
}
