using UnityEngine;

public class BulletProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 100f;
    [SerializeField] private float lifeTime = 3f;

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
        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, stepDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.CompareTag("Player"))
            {
                Debug.Log("Kena: " + hit.collider.name);
                Destroy(gameObject);
                return;
            }
        }

        transform.position += transform.forward * stepDistance;
    }
}