using UnityEngine;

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

    [Header("Pengaturan Tembak")]
    [Tooltip("0 = Klik Kiri, 1 = Klik Kanan")]
    [SerializeField] private int shootMouseButton = 0;
    [SerializeField] private float fireCooldown = 0.8f;
    [SerializeField] private float bulletSpeed = 50f;
    [SerializeField] private float maxAimDistance = 300f;

    [Header("Efek Recoil Senjata")]
    [SerializeField] private float recoilKickBack = 0.2f;
    [SerializeField] private float recoilRecoverySpeed = 8f;

    private float nextFireTime;
    private Vector3 defaultWeaponLocalPos;
    private bool hasWeaponPos;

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
            audioSource.spatialBlend = 0f;
        }

        if (weaponTransform != null)
        {
            defaultWeaponLocalPos = weaponTransform.localPosition;
            hasWeaponPos = true;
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

        if (Input.GetMouseButtonDown(shootMouseButton) && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + fireCooldown;
            Fire();
        }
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

        if (bulletPrefab == null)
        {
            Debug.LogWarning("SniperShoot: Bullet Prefab belum diisi di Inspector!");
            return;
        }

        if (playerCamera == null)
        {
            return;
        }

        Ray aimRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 targetPoint = aimRay.origin + aimRay.direction * maxAimDistance;

        if (Physics.Raycast(aimRay, out RaycastHit hit, maxAimDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.CompareTag("Player"))
            {
                targetPoint = hit.point;
            }
        }

        bool isWeaponHiddenByScope = IsWeaponHidden();
        Vector3 spawnPos = (!isWeaponHiddenByScope && muzzlePoint != null)
            ? muzzlePoint.position
            : playerCamera.transform.position + playerCamera.transform.forward * 1.2f - playerCamera.transform.up * 0.08f;

        Vector3 shootDir = (targetPoint - spawnPos).normalized;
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
        projectile.Initialize(bulletSpeed, shootDir);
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