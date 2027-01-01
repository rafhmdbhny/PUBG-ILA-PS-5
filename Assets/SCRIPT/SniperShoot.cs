using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(AudioSource))]
public class SniperShoot : MonoBehaviour
{
    [Header("Referensi Peluru & Senjata")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform muzzlePoint;
    [SerializeField] private Transform weaponTransform;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private SniperScope sniperScope;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip shootSound;
    [SerializeField, Range(0f, 1f)] private float shootVolume = 1f;
    [SerializeField] private AudioClip reloadSound;
    [SerializeField, Range(0f, 1f)] private float reloadVolume = 0.85f;

    [Header("Pengaturan Tembak")]
    [Tooltip("0 = Klik Kiri, 1 = Klik Kanan")]
    [SerializeField] private int shootMouseButton = 0;
    [SerializeField] private float fireCooldown = 0.8f;
    [SerializeField] private float bulletSpeed = 50f;
    [SerializeField] private float maxAimDistance = 300f;
    [SerializeField] private bool useInstantHitscan = true;
    [SerializeField] private float bodyDamage = 30f;
    [SerializeField] private float headshotDamage = 100f;
    [SerializeField] private float visualBulletSpeed = 160f;

    [Header("Amunisi, Reload & HUD Persona")]
    [SerializeField] private int magazineSize = 5;
    [SerializeField] private int reserveAmmo = 25;
    [SerializeField] private float reloadDuration = 1.45f;
    [SerializeField] private TMP_Text ammoCountText;
    [SerializeField] private TMP_Text ammoStatusText;
    [SerializeField] private Image chamberCooldownFill;
    [SerializeField] private RectTransform ammoWidgetTransform;

    [Header("Efek Recoil Senjata")]
    [SerializeField] private float recoilKickBack = 0.2f;
    [SerializeField] private float recoilRecoverySpeed = 8f;

    private float nextFireTime;
    private float cooldownStartTime;
    private int currentMagAmmo;
    private bool isReloading;
    private float reloadStartTime;
    private Vector3 defaultWeaponLocalPos;
    private bool hasWeaponPos;
    private Vector2 ammoWidgetBasePos;
    private bool hasAmmoWidgetPos;
    private Coroutine reloadCoroutine;
    private Coroutine hudKickCoroutine;

    public bool IsReloading => isReloading;
    public int CurrentMagAmmo => currentMagAmmo;
    public int MagazineSize => magazineSize;
    public int ReserveAmmo => reserveAmmo;
    public bool IsChambering => !isReloading && Time.time < nextFireTime;
    public float ChamberProgress
    {
        get
        {
            if (isReloading)
            {
                return Mathf.Clamp01((Time.unscaledTime - reloadStartTime) / Mathf.Max(0.05f, reloadDuration));
            }
            if (Time.time < nextFireTime && fireCooldown > 0.001f)
            {
                return Mathf.Clamp01((Time.time - cooldownStartTime) / fireCooldown);
            }
            return 1f;
        }
    }

    private void Awake()
    {
        currentMagAmmo = Mathf.Max(1, magazineSize);

        if (ammoWidgetTransform != null)
        {
            ammoWidgetBasePos = ammoWidgetTransform.anchoredPosition;
            hasAmmoWidgetPos = true;
        }
    }

    private void Start()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (sniperScope == null)
        {
            sniperScope = GetComponent<SniperScope>();
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if (audioSource != null)
        {
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
        }

        if (shootSound != null && shootSound.loadState == AudioDataLoadState.Unloaded)
        {
            shootSound.LoadAudioData();
        }
        if (reloadSound != null && reloadSound.loadState == AudioDataLoadState.Unloaded)
        {
            reloadSound.LoadAudioData();
        }

        if (weaponTransform != null)
        {
            defaultWeaponLocalPos = weaponTransform.localPosition;
            hasWeaponPos = true;
        }

        RefreshAmmoHUD(1f);
    }

    private void OnDisable()
    {
        if (reloadCoroutine != null)
        {
            StopCoroutine(reloadCoroutine);
            reloadCoroutine = null;
        }

        if (isReloading)
        {
            isReloading = false;
            RefreshAmmoHUD(1f);
        }
    }

    private void Update()
    {
        if (weaponTransform != null && hasWeaponPos)
        {
            if (sniperScope == null || !sniperScope.IsScoped)
            {
                weaponTransform.localPosition = Vector3.Lerp(
                    weaponTransform.localPosition,
                    defaultWeaponLocalPos,
                    Time.deltaTime * recoilRecoverySpeed
                );
            }
        }

        UpdateCooldownProgressHUD();

        bool reloadPressed =
            (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ||
            Input.GetKeyDown(KeyCode.R);

        if (reloadPressed && !isReloading && currentMagAmmo < magazineSize && reserveAmmo > 0)
        {
            StartReload();
            return;
        }

        if (!isReloading && Input.GetMouseButtonDown(shootMouseButton) && Time.time >= nextFireTime)
        {
            if (currentMagAmmo <= 0)
            {
                if (reserveAmmo > 0)
                {
                    StartReload();
                }
                return;
            }

            currentMagAmmo--;
            cooldownStartTime = Time.time;
            nextFireTime = Time.time + fireCooldown;
            Fire();
            TriggerAmmoHudKick();

            if (currentMagAmmo <= 0 && reserveAmmo > 0)
            {
                RefreshAmmoHUD(0f);
            }
        }
    }

    private void StartReload()
    {
        if (isReloading || reserveAmmo <= 0 || currentMagAmmo >= magazineSize)
        {
            return;
        }

        reloadCoroutine = StartCoroutine(ReloadCoroutine());
    }

    private IEnumerator ReloadCoroutine()
    {
        isReloading = true;
        reloadStartTime = Time.unscaledTime;
        if (reloadSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(reloadSound, reloadVolume);
        }
        RefreshAmmoHUD(0f);

        while (Time.unscaledTime - reloadStartTime < reloadDuration)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - reloadStartTime) / Mathf.Max(0.05f, reloadDuration));
            RefreshAmmoHUD(progress);
            yield return null;
        }

        int needed = magazineSize - currentMagAmmo;
        int loaded = Mathf.Min(needed, reserveAmmo);
        currentMagAmmo += loaded;
        reserveAmmo -= loaded;

        isReloading = false;
        reloadCoroutine = null;
        RefreshAmmoHUD(1f);
        TriggerAmmoHudKick();
    }

    private void UpdateCooldownProgressHUD()
    {
        if (isReloading)
        {
            return;
        }

        if (Time.time < nextFireTime && fireCooldown > 0.001f)
        {
            float progress = Mathf.Clamp01((Time.time - cooldownStartTime) / fireCooldown);
            RefreshAmmoHUD(progress);
        }
        else if (chamberCooldownFill != null && chamberCooldownFill.fillAmount < 1f)
        {
            RefreshAmmoHUD(1f);
        }
    }

    private void RefreshAmmoHUD(float barProgress)
    {
        if (ammoCountText != null)
        {
            string magColor = currentMagAmmo <= 1 ? "#E6192E" : "#FFFFFF";
            ammoCountText.text = $"<color={magColor}><size=132%><b>{currentMagAmmo:00}</b></size></color> <size=72%><color=#B8BCC8>/ {reserveAmmo:00}</color></size>";
        }

        if (ammoStatusText != null)
        {
            if (isReloading)
            {
                ammoStatusText.text = "<color=#FACC15>RELOADING...</color>";
            }
            else if (currentMagAmmo <= 0)
            {
                ammoStatusText.text = reserveAmmo > 0
                    ? "<color=#E6192E>PRESS [R]</color>"
                    : "<color=#E6192E>EMPTY</color>";
            }
            else if (barProgress < 0.99f)
            {
                ammoStatusText.text = "<color=#B8BCC8>CHAMBERING</color>";
            }
            else
            {
                ammoStatusText.text = "7.62 // READY";
            }
        }

        if (chamberCooldownFill != null)
        {
            chamberCooldownFill.fillAmount = Mathf.Clamp01(barProgress);
            chamberCooldownFill.color = isReloading
                ? new Color(0.98f, 0.80f, 0.14f, 1f)
                : (currentMagAmmo <= 1 ? new Color(0.90f, 0.10f, 0.18f, 1f) : new Color(1f, 1f, 1f, 1f));
        }
    }

    private void TriggerAmmoHudKick()
    {
        if (ammoWidgetTransform == null)
        {
            return;
        }

        if (!hasAmmoWidgetPos)
        {
            ammoWidgetBasePos = ammoWidgetTransform.anchoredPosition;
            hasAmmoWidgetPos = true;
        }

        if (hudKickCoroutine != null)
        {
            StopCoroutine(hudKickCoroutine);
        }
        hudKickCoroutine = StartCoroutine(AmmoHudKickCoroutine());
    }

    private IEnumerator AmmoHudKickCoroutine()
    {
        float duration = 0.14f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float punch = Mathf.Sin(t * Mathf.PI);
            ammoWidgetTransform.anchoredPosition = ammoWidgetBasePos + new Vector2(punch * 6f, punch * 3f);
            yield return null;
        }

        ammoWidgetTransform.anchoredPosition = ammoWidgetBasePos;
        hudKickCoroutine = null;
    }

    private void Fire()
    {
        if (shootSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(shootSound, shootVolume);
        }

        if (weaponTransform != null && (sniperScope == null || !sniperScope.IsScoped))
        {
            weaponTransform.localPosition -= new Vector3(0f, 0f, recoilKickBack);
        }

        if (playerCamera == null)
        {
            return;
        }

        // Raycast tepat dari titik tengah layar (0.5, 0.5) & abaikan HANYA collider karakter Michael sendiri
        // (bukan transform.root agar musuh yang satu parent "Pemain" dengan Michael tidak ikut terabaikan!)
        Ray aimRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 targetPoint = aimRay.origin + aimRay.direction * maxAimDistance;
        bool hasValidHit = false;
        RaycastHit exactHit = default;
        Transform shooterRoot = GetShooterCharacterRoot();

        RaycastHit[] hits = Physics.RaycastAll(aimRay, maxAimDistance, ~0, QueryTriggerInteraction.Ignore);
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

                exactHit = hits[i];
                targetPoint = exactHit.point;
                hasValidHit = true;
                break;
            }
        }

        // Hitscan presisi: damage langsung kena tepat di titik tengah scope/crosshair tanpa meleset karena jarak atau musuh bergerak
        if (useInstantHitscan && hasValidHit)
        {
            EnemyHitbox hitbox = exactHit.collider.GetComponentInParent<EnemyHitbox>();
            if (hitbox != null)
            {
                hitbox.OnHit(bodyDamage, headshotDamage, exactHit.point);
            }
            else
            {
                Debug.Log("Tembakan kena objek lain: " + exactHit.collider.name);
            }
        }

        bool isWeaponHiddenByScope = IsWeaponHidden() || (sniperScope != null && sniperScope.IsScoped);
        Vector3 spawnPos = (!isWeaponHiddenByScope && muzzlePoint != null)
            ? muzzlePoint.position
            : playerCamera.transform.position + playerCamera.transform.forward * 0.6f;

        Vector3 toTarget = targetPoint - spawnPos;
        float travelDistance = toTarget.magnitude;
        Vector3 shootDir = travelDistance > 0.001f ? (toTarget / travelDistance) : playerCamera.transform.forward;

        if (bulletPrefab == null)
        {
            return;
        }

        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.LookRotation(shootDir));

        Collider bulletCol = bulletObj.GetComponent<Collider>();
        if (bulletCol != null)
        {
            bulletCol.isTrigger = true;
        }

        BulletProjectile projectile = bulletObj.GetComponent<BulletProjectile>();
        if (projectile == null)
        {
            projectile = bulletObj.AddComponent<BulletProjectile>();
        }

        if (useInstantHitscan)
        {
            projectile.InitializeVisualOnly(visualBulletSpeed, shootDir, travelDistance);
        }
        else
        {
            projectile.Initialize(bulletSpeed, shootDir, shooterRoot);
        }
    }

    private Transform GetShooterCharacterRoot()
    {
        PlayerHealth ownerHealth = GetComponentInParent<PlayerHealth>();
        if (ownerHealth != null)
        {
            return ownerHealth.transform;
        }

        MichaelMovement ownerMove = GetComponentInParent<MichaelMovement>();
        if (ownerMove != null)
        {
            return ownerMove.transform;
        }

        return transform;
    }

    private bool IsWeaponHidden()
    {
        if (weaponTransform == null)
        {
            return false;
        }

        Renderer r = weaponTransform.GetComponentInChildren<Renderer>();
        return r != null && !r.enabled;
    }
}
