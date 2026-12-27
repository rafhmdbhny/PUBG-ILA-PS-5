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
        if (guardAI == null) return;
        float dmg = isHeadshot ? headshotDamage : bodyDamage;
        guardAI.TakeDamage(dmg, isHeadshot);
    }
}