using System;
using System.Collections;
using UnityEngine;

public struct EnemyHitData
{
    public EnemyGuardAI Enemy;
    public string DisplayName;
    public float Damage;
    public bool IsHeadshot;
    public bool IsKill;
    public Vector3 HitPoint;
}

public class EnemyGuardAI : MonoBehaviour
{
    public static event Action<EnemyHitData> OnAnyEnemyHit;
    public static event Action<EnemyHitData> OnAnyEnemyKilled;

    public event Action<EnemyHitData> OnEnemyHit;
    public event Action<EnemyHitData> OnEnemyKilled;

    [Header("Identitas & HP (3-4 Hit Badan, 1 Hit Headshot)")]
    [SerializeField] private string enemyDisplayName = "PENJAGA MAFIA";
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;
    private bool isDead;

    [Header("Gerak Kanan-Kiri")]
    [SerializeField] private float moveDistance = 3f;
    [SerializeField] private float moveSpeed = 1.5f;
    private Vector3 startPos;
    private Vector3 moveDirection;
    private Vector3 baseScale;

    [Header("Pelarian Bos Mafia (Opsional - Mission 1)")]
    [SerializeField] private float escapeSpeed = 2.6f;
    private bool isEscaping;
    private bool useExternalMovement;
    private Transform escapeTarget;
    private Transform[] escapeWaypoints;
    private int currentWaypointIndex;

    [Header("Tembak Pemain & Line of Sight (Anti Tembus Tembok)")]
    [SerializeField] private bool combatEnabled = true;
    [SerializeField] private bool enableCombatWhenDoorOpens = true;
    [SerializeField] private float detectRange = 45f;
    [SerializeField] private float fireInterval = 2f;
    [SerializeField] private float enemyDamage = 10f;
    [SerializeField, Range(0f, 1f)] private float hitChance = 0.65f;
    [SerializeField] private float eyeHeight = 0.65f;
    [SerializeField] private LayerMask lineOfSightMask = ~0;
    [SerializeField] private AudioClip shootSound;

    [Header("Visual Kena Hit & Mati (Abu-abu Diam)")]
    [SerializeField] private Color hitFlashWhite = Color.white;
    [SerializeField] private Color hitFlashRed = new Color(1f, 0.16f, 0.22f, 1f);
    [SerializeField] private float hitFlashDuration = 0.16f;
    [SerializeField] private float scalePunchDuration = 0.18f;
    [SerializeField] private Color deadTintColor = new Color(0.75f, 0.75f, 0.75f, 1f);

    private static readonly int GrayscalePropId = Shader.PropertyToID("_GrayscaleAmount");
    private SpriteRenderer spriteRenderer;
    private MaterialPropertyBlock propBlock;
    private AudioSource audioSource;
    private float nextFireTime;
    private bool combatLockedOff;
    private Color baseColor = Color.white;
    private Coroutine hitFlashCoroutine;
    private Coroutine scalePunchCoroutine;

    public bool IsDead => isDead;
    public bool IsCombatEnabled => combatEnabled;
    public bool IsEscaping => isEscaping;
    public float CurrentHealth => currentHealth;

    /// <summary>
    /// Memungkinkan script eksternal (mis. EscortConvoyManager) menggerakkan NPC secara mulus tanpa ditimpa strafe sinusoidal.
    /// </summary>
    public void SetExternalMovement(bool external)
    {
        useExternalMovement = external;
        if (!external)
        {
            startPos = transform.position;
        }
    }

    public void SetEscapeSpeed(float newSpeed)
    {
        escapeSpeed = Mathf.Max(0.5f, newSpeed);
    }
    public string DisplayName => string.IsNullOrWhiteSpace(enemyDisplayName)
        ? gameObject.name.ToUpperInvariant()
        : enemyDisplayName.ToUpperInvariant();

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            baseColor = spriteRenderer.color;
        }
        baseScale = transform.localScale;
        propBlock = new MaterialPropertyBlock();
        audioSource = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        TombolPintu.OnAnyDoorToggled += HandleDoorToggled;
    }

    private void OnDisable()
    {
        TombolPintu.OnAnyDoorToggled -= HandleDoorToggled;
    }

    private void Start()
    {
        currentHealth = maxHealth;
        startPos = transform.position;
        moveDirection = transform.right.sqrMagnitude > 0.001f ? transform.right.normalized : Vector3.right;
        if (shootSound != null && shootSound.loadState == AudioDataLoadState.Unloaded)
        {
            shootSound.LoadAudioData();
        }
        if (audioSource != null)
        {
            audioSource.spatialBlend = 0.25f;
        }
        ApplyGrayscale(false);
    }

    public void SetCombatEnabled(bool enabled)
    {
        if (enabled && combatLockedOff)
        {
            return;
        }

        bool wasDisabled = !combatEnabled;
        combatEnabled = enabled;
        if (enabled && wasDisabled)
        {
            // Beri jeda acak singkat agar penjaga & Bos tidak menembak di frame yang sama persis
            nextFireTime = Mathf.Max(nextFireTime, Time.time + UnityEngine.Random.Range(0.65f, 1.35f));
        }
    }

    /// <summary>
    /// Menonaktifkan kemampuan menembak secara permanen (mis. setelah penyamaran dibongkar Scout),
    /// sementara musuh tetap bisa bergerak keliling.
    /// </summary>
    public void DisableCombatPermanently()
    {
        combatLockedOff = true;
        combatEnabled = false;
        Debug.Log($"{name} terbongkar! Berhenti menembak tapi tetap bergerak keliling.");
    }

    /// <summary>
    /// Memperbarui ukuran dasar agar animasi scale punch tidak mengembalikan scale lama saat ganti sprite penyamaran.
    /// </summary>
    public void SetBaseScale(Vector3 newScale)
    {
        baseScale = newScale;
        if (scalePunchCoroutine == null)
        {
            transform.localScale = newScale;
        }
    }

    private void HandleDoorToggled(bool isOpen)
    {
        if (enableCombatWhenDoorOpens && isOpen)
        {
            SetCombatEnabled(true);
        }
    }

    /// <summary>
    /// Memulai pelarian Bos Mafia menuju zona Tower Merah (melewati waypoints opsional di bidang XZ).
    /// </summary>
    public void StartEscape(Transform target, Transform[] waypoints = null)
    {
        if (isDead || target == null)
        {
            return;
        }

        isEscaping = true;
        useExternalMovement = false;
        escapeTarget = target;
        escapeWaypoints = waypoints;
        currentWaypointIndex = 0;

        // Lewati waypoint yang sudah lebih jauh di belakang posisi musuh agar tidak berbalik ke arah salah
        if (escapeWaypoints != null && escapeWaypoints.Length > 0)
        {
            float distToFinal = HorizontalDistance(transform.position, target.position);
            while (currentWaypointIndex < escapeWaypoints.Length)
            {
                Transform wp = escapeWaypoints[currentWaypointIndex];
                if (wp == null)
                {
                    currentWaypointIndex++;
                    continue;
                }
                float wpDistToFinal = HorizontalDistance(wp.position, target.position);
                if (wpDistToFinal > distToFinal)
                {
                    currentWaypointIndex++;
                    continue;
                }
                break;
            }
        }

        Debug.Log($"{name} mulai melarikan diri menuju {target.name}!");
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private void UpdateEscapeMovement()
    {
        if (escapeTarget == null)
        {
            return;
        }

        Vector3 dest = escapeTarget.position;
        if (escapeWaypoints != null && currentWaypointIndex < escapeWaypoints.Length)
        {
            Transform wp = escapeWaypoints[currentWaypointIndex];
            if (wp != null)
            {
                if (HorizontalDistance(transform.position, wp.position) <= 1.25f)
                {
                    currentWaypointIndex++;
                }
                else
                {
                    dest = wp.position;
                }
            }
            else
            {
                currentWaypointIndex++;
            }
        }

        Vector3 currentPos = transform.position;
        Vector3 flatTarget = new Vector3(dest.x, currentPos.y, dest.z);
        Vector3 toDest = flatTarget - currentPos;
        float dist = toDest.magnitude;
        if (dist > 0.1f)
        {
            float step = Mathf.Min(dist, Mathf.Max(0.2f, escapeSpeed) * Time.deltaTime);
            transform.position = currentPos + (toDest / dist) * step;
        }
    }

    private void Update()
    {
        if (isDead)
        {
            return;
        }

        // 1. Jika sedang mode kabur (Mission 1 Tower Merah), lari ke waypoint/target pelarian
        if (isEscaping)
        {
            UpdateEscapeMovement();
        }
        else if (!useExternalMovement)
        {
            // Gerak strafe kanan - kiri (arah dikunci agar tidak kacau oleh SpriteBillboard)
            float offset = Mathf.Sin(Time.time * moveSpeed) * moveDistance;
            transform.position = startPos + moveDirection * offset;
        }

        // 2. Cari pemain aktif & pastikan TIDAK terhalang tembok/pintu sebelum menembak
        if (combatEnabled && Time.time >= nextFireTime)
        {
            PlayerHealth target = FindActivePlayer();
            if (target != null &&
                Vector3.Distance(transform.position, target.transform.position) <= detectRange &&
                HasLineOfSight(target))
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

    /// <summary>
    /// Mengecek apakah ada garis pandang bersih dari penjaga ke pemain aktif tanpa terhalang tembok/bangunan.
    /// </summary>
    private bool HasLineOfSight(PlayerHealth target)
    {
        if (target == null)
        {
            return false;
        }

        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Camera activeCam = Camera.main;
        Vector3 targetPoint = (activeCam != null && activeCam.transform.IsChildOf(target.transform))
            ? activeCam.transform.position
            : target.transform.position + Vector3.up * 1.2f;

        Vector3 toTarget = targetPoint - origin;
        float distance = toTarget.magnitude;
        if (distance <= 0.1f)
        {
            return true;
        }

        Vector3 direction = toTarget / distance;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, lineOfSightMask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            return true;
        }

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.transform.IsChildOf(transform) || col.GetComponent<PlayerOnlyBarrier>() != null)
            {
                continue;
            }

            if (col.transform.IsChildOf(target.transform) || col.CompareTag("Player"))
            {
                return true;
            }

            // Terkena tembok / pintu / objek bangunan terlebih dahulu -> tembakan terhalang!
            return false;
        }

        return true;
    }

    private void ShootAt(PlayerHealth target)
    {
        if (isDead)
        {
            return;
        }

        if (shootSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(shootSound, 0.9f);
        }

        if (UnityEngine.Random.value <= hitChance)
        {
            target.TakeDamage(enemyDamage);
            Debug.Log($"{name} menembak {target.name} (-{enemyDamage} HP)");
        }
    }

    public void TakeDamage(float amount, bool isHeadshot)
    {
        Vector3 fallbackPoint = transform.position + Vector3.up * (isHeadshot ? 0.9f : 0.2f);
        TakeDamage(amount, isHeadshot, fallbackPoint);
    }

    public void TakeDamage(float amount, bool isHeadshot, Vector3 hitPoint)
    {
        if (isDead)
        {
            return;
        }

        if (!combatEnabled)
        {
            SetCombatEnabled(true);
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        bool killed = currentHealth <= 0f;

        EnemyHitData hitData = new EnemyHitData
        {
            Enemy = this,
            DisplayName = DisplayName,
            Damage = amount,
            IsHeadshot = isHeadshot,
            IsKill = killed,
            HitPoint = hitPoint
        };

        Debug.Log(isHeadshot
            ? $"HEADSHOT! {name} -{amount} (sisa HP: {currentHealth})"
            : $"Body hit {name} -{amount} (sisa HP: {currentHealth})");

        TriggerScalePunch(isHeadshot);
        TriggerHitFlash(killed);

        OnEnemyHit?.Invoke(hitData);
        OnAnyEnemyHit?.Invoke(hitData);

        if (killed)
        {
            Die(hitData);
        }
    }

    private void Die(EnemyHitData killData)
    {
        isDead = true;
        isEscaping = false;
        currentHealth = 0f;

        // Matikan semua collider hitbox agar tidak menghalangi tembakan berikutnya
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        foreach (Collider col in cols)
        {
            col.enabled = false;
        }

        if (audioSource != null)
        {
            audioSource.Stop();
        }

        ApplyGrayscale(true);

        OnEnemyKilled?.Invoke(killData);
        OnAnyEnemyKilled?.Invoke(killData);

        Debug.Log($"{name} mati! (status: abu-abu diam)");
    }

    private void TriggerScalePunch(bool isHeadshot)
    {
        if (scalePunchCoroutine != null)
        {
            StopCoroutine(scalePunchCoroutine);
        }
        scalePunchCoroutine = StartCoroutine(ScalePunchCoroutine(isHeadshot));
    }

    private IEnumerator ScalePunchCoroutine(bool isHeadshot)
    {
        float stretchX = isHeadshot ? 1.26f : 1.15f;
        float squashY = isHeadshot ? 0.78f : 0.87f;
        Vector3 punchedScale = new Vector3(baseScale.x * stretchX, baseScale.y * squashY, baseScale.z);

        transform.localScale = punchedScale;

        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, scalePunchDuration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            // EaseOutBack overshoot kembali ke baseScale
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float eased = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
            transform.localScale = Vector3.LerpUnclamped(punchedScale, baseScale, eased);
            yield return null;
        }

        transform.localScale = baseScale;
        scalePunchCoroutine = null;
    }

    private void TriggerHitFlash(bool dying)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (hitFlashCoroutine != null)
        {
            StopCoroutine(hitFlashCoroutine);
        }
        hitFlashCoroutine = StartCoroutine(HitFlashCoroutine(dying));
    }

    private IEnumerator HitFlashCoroutine(bool dying)
    {
        float whitePhase = hitFlashDuration * 0.32f;
        float redPhase = hitFlashDuration * 0.68f;

        // Fase 1: kilatan putih tajam
        spriteRenderer.color = hitFlashWhite;
        yield return new WaitForSecondsRealtime(whitePhase);

        // Fase 2: flash merah tegas lalu memudar ke warna akhir (normal atau abu-abu mati)
        Color endColor = dying ? deadTintColor : baseColor;
        float elapsed = 0f;
        while (elapsed < redPhase)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, redPhase));
            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.Lerp(hitFlashRed, endColor, t);
            }
            yield return null;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = endColor;
        }

        hitFlashCoroutine = null;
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
}
