using UnityEngine;

public class EnemyHitbox : MonoBehaviour
{
    public bool isHeadshot = false;
    private EnemyGuardAI guardAI;

    private void Awake()
    {
        guardAI = GetComponentInParent<EnemyGuardAI>();
    }

    public void OnHit(float bodyDamage, float headshotDamage)
    {
        OnHit(bodyDamage, headshotDamage, transform.position);
    }

    public void OnHit(float bodyDamage, float headshotDamage, Vector3 hitPoint)
    {
        if (guardAI == null)
        {
            guardAI = GetComponentInParent<EnemyGuardAI>();
            if (guardAI == null) return;
        }

        float dmg = isHeadshot ? headshotDamage : bodyDamage;
        guardAI.TakeDamage(dmg, isHeadshot, hitPoint);
    }
}
