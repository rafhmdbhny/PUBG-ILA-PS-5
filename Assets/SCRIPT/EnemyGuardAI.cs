using System.Collections;
using UnityEngine;

public class EnemyGuardAI : MonoBehaviour
{
    [Header("HP (3-4 Hit Badan, 1 Hit Headshot)")]
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;
    private bool isDead;

    [Header("Gerak Kanan-Kiri")]
    [SerializeField] private float moveDistance = 3f;
    [SerializeField] private float moveSpeed = 1.5f;
    private Vector3 startPos;
    private Vector3 moveDirection;

    [Header("Tembak Pemain")]
    [SerializeField] private float detectRange = 45f;
    [SerializeField] private float fireInterval = 2f;
    [SerializeField] private float enemyDamage = 10f;
    [SerializeField, Range(0f, 1f)] private float hitChance = 0.65f;
    [SerializeField] private AudioClip shootSound;

    [Header("Visual Kena Hit & Mati (Abu-abu Diam)")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [SerializeField] private float hitFlashDuration = 0.12f;
    [SerializeField] private Color deadTintColor = new Color(0.75f, 0.75f, 0.75f, 1f);

    private static readonly int GrayscalePropId = Shader.PropertyToID("_GrayscaleAmount");
    private SpriteRenderer spriteRenderer;
    private MaterialPropertyBlock propBlock;
    private AudioSource audioSource;
    private float nextFireTime;
    private Color baseColor = Color.white;
    private Coroutine hitFlashCoroutine;

    public bool IsDead => isDead;
    public float CurrentHealth => currentHealth;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            baseColor = spriteRenderer.color;
        }
        propBlock = new MaterialPropertyBlock();
        audioSource = GetComponent<AudioSource>();
    }

    private void Start()
    {
        currentHealth = maxHealth;
        startPos = transform.position;
        moveDirection = transform.right.sqrMagnitude > 0.001f ? transform.right.normalized : Vector3.right;
        ApplyGrayscale(false);
    }

    private void Update()
    {
        if (isDead)
        {
            return;
        }

        // 1. Gerak strafe kanan - kiri (arah dikunci agar tidak kacau oleh SpriteBillboard)
        float offset = Mathf.Sin(Time.time * moveSpeed) * moveDistance;
        transform.position = startPos + moveDirection * offset;

        // 2. Cari pemain aktif & tembak berkala
        if (Time.time >= nextFireTime)
        {
            PlayerHealth target = FindActivePlayer();
            if (target != null && Vector3.Distance(transform.position, target.transform.position) <= detectRange)
            {
                nextFireTime = Time.time + fireInterval;
                ShootAt(target);
            }
        }
    }

    private PlayerHealth FindActivePlayer()
    {
        Camera activeCam = Camera.main;
        return activeCam != null ? activeCam.GetComponentInParent<PlayerHealth>() : null;
    }

    private void ShootAt(PlayerHealth target)
    {
        if (isDead)
        {
            return;
        }

        if (shootSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(shootSound);
        }

        if (Random.value <= hitChance)
        {
            target.TakeDamage(enemyDamage);
            Debug.Log($"{name} menembak {target.name} (-{enemyDamage} HP)");
        }
    }

    public void TakeDamage(float amount, bool isHeadshot)
    {
        if (isDead)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        Debug.Log(isHeadshot
            ? $"HEADSHOT! {name} -{amount} (sisa HP: {currentHealth})"
            : $"Body hit {name} -{amount} (sisa HP: {currentHealth})");

        if (currentHealth <= 0f)
        {
            Die();
            return;
        }

        if (spriteRenderer != null)
        {
            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
            }
            hitFlashCoroutine = StartCoroutine(HitFlashCoroutine());
        }
    }

    private void Die()
    {
        isDead = true;
        currentHealth = 0f;

        if (hitFlashCoroutine != null)
        {
            StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = null;
        }

        // Matikan semua collider hitbox agar tidak menghalangi tembakan berikutnya
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        foreach (Collider col in cols)
        {
            col.enabled = false;
        }

        // Matikan suara & ubah karakter menjadi abu-abu diam di tempat
        if (audioSource != null)
        {
            audioSource.Stop();
        }

        ApplyGrayscale(true);
        if (spriteRenderer != null)
        {
            spriteRenderer.color = deadTintColor;
        }

        Debug.Log($"{name} mati! (status: abu-abu diam)");
    }

    private void ApplyGrayscale(bool enabled)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (propBlock == null)
        {
            propBlock = new MaterialPropertyBlock();
        }

        spriteRenderer.GetPropertyBlock(propBlock);
        propBlock.SetFloat(GrayscalePropId, enabled ? 1f : 0f);
        spriteRenderer.SetPropertyBlock(propBlock);
    }

    private IEnumerator HitFlashCoroutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSecondsRealtime(hitFlashDuration);
        if (!isDead && spriteRenderer != null)
        {
            spriteRenderer.color = baseColor;
        }
        hitFlashCoroutine = null;
    }
}
