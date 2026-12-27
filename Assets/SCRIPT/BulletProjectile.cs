using UnityEngine;

public class BulletProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 100f;
    [SerializeField] private float lifeTime = 3f;
    [SerializeField] private float bodyDamage = 30f;
    [SerializeField] private float headshotDamage = 100f;

    private float elapsedTime;
    private bool initialized;

    public void Initialize(float projectileSpeed, Vector3 direction)
    {
        speed = projectileSpeed;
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
        Vector3 rayOrigin = transform.position - transform.forward * 0.1f;
        if (Physics.Raycast(rayOrigin, transform.forward, out RaycastHit hit, stepDistance + 0.1f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.CompareTag("Player"))
            {
                EnemyHitbox hitbox = hit.collider.GetComponentInParent<EnemyHitbox>();
                if (hitbox != null)
                {
                    hitbox.OnHit(bodyDamage, headshotDamage, hit.point);
                }
                else
                {
                    Debug.Log("Peluru kena objek lain: " + hit.collider.name);
                }

                Destroy(gameObject);
                return;
            }
        }

        transform.position += transform.forward * stepDistance;
    }
}