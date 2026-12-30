using System;
using UnityEngine;

public class BulletProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 100f;
    [SerializeField] private float lifeTime = 3f;
    [SerializeField] private float bodyDamage = 30f;
    [SerializeField] private float headshotDamage = 100f;

    private float elapsedTime;
    private float maxDistance = float.PositiveInfinity;
    private float traveledDistance;
    private bool initialized;
    private bool visualOnly;
    private Transform shooterRoot;

    public void Initialize(float projectileSpeed, Vector3 direction)
    {
        Initialize(projectileSpeed, direction, null);
    }

    public void Initialize(float projectileSpeed, Vector3 direction, Transform ignoreRoot)
    {
        speed = projectileSpeed;
        shooterRoot = ignoreRoot;
        visualOnly = false;
        maxDistance = float.PositiveInfinity;
        traveledDistance = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(direction.normalized);
        }
        initialized = true;
    }

    /// <summary>
    /// Mode visual saja (damage sudah dihitung tepat di titik tengah scope oleh hitscan SniperShoot).
    /// Peluru tetap terbang cepat ke titik kena lalu menghilang agar tidak menyebabkan hit ganda atau meleset.
    /// </summary>
    public void InitializeVisualOnly(float projectileSpeed, Vector3 direction, float distanceToTarget)
    {
        speed = Mathf.Max(20f, projectileSpeed);
        visualOnly = true;
        maxDistance = Mathf.Max(0.1f, distanceToTarget);
        traveledDistance = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(direction.normalized);
        }
        initialized = true;
    }

    private void Start()
    {
        if (!initialized && speed <= 0f)
        {
            speed = 100f;
        }
    }

    private void Update()
    {
        elapsedTime += Time.deltaTime;
        if (elapsedTime >= lifeTime)
        {
            Destroy(gameObject);
            return;
        }

        float stepDistance = speed * Time.deltaTime;

        if (visualOnly)
        {
            float remaining = maxDistance - traveledDistance;
            if (remaining <= stepDistance)
            {
                Destroy(gameObject);
                return;
            }
            transform.position += transform.forward * stepDistance;
            traveledDistance += stepDistance;
            return;
        }

        Vector3 rayOrigin = transform.position - transform.forward * 0.1f;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, transform.forward, stepDistance + 0.1f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.CompareTag("Player") || col.GetComponent<PlayerOnlyBarrier>() != null)
                {
                    continue;
                }
                if (shooterRoot != null && col.transform.IsChildOf(shooterRoot))
                {
                    continue;
                }

                EnemyHitbox hitbox = col.GetComponentInParent<EnemyHitbox>();
                if (hitbox != null)
                {
                    hitbox.OnHit(bodyDamage, headshotDamage, hits[i].point);
                }
                else
                {
                    Debug.Log("Peluru kena objek lain: " + col.name);
                }

                Destroy(gameObject);
                return;
            }
        }

        transform.position += transform.forward * stepDistance;
    }
}
