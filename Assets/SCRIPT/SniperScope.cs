using UnityEngine;

/// <summary>
/// Mengatur mekanik bidikan (ADS) & zoom scope sniper saat klik kanan ditekan.
/// </summary>
public class SniperScope : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private MichaelMovement movementScript;
    [SerializeField] private Transform weaponTransform;
    [SerializeField] private GameObject scopeOverlayUI;
    [SerializeField] private GameObject hipfireCrosshairUI;

    [Header("Pengaturan Zoom & Transisi")]
    [Tooltip("0 = Klik Kiri, 1 = Klik Kanan")]
    [SerializeField] private int scopeMouseButton = 1;
    [SerializeField] private float scopedFov = 18f;
    [SerializeField] private float minScopedFov = 8f;
    [SerializeField] private float maxScopedFov = 35f;
    [SerializeField] private float zoomSpeed = 12f;
    [SerializeField] private float scopedSensitivityMultiplier = 0.35f;
    [SerializeField] private bool toggleMode = false;

    [Header("Posisi Senjata")]
    [SerializeField] private Vector3 adsLocalPosition = new Vector3(0f, -1.25f, 1.35f);

    private float normalFov = 60f;
    private float baseSensitivity = 2f;
    private Vector3 hipLocalPosition;
    private Renderer[] weaponRenderers;
    private bool isScoped;
    private bool scopeActiveVisuals;

    public bool IsScoped => isScoped;

    private void Start()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (movementScript == null)
        {
            movementScript = GetComponentInParent<MichaelMovement>();
        }

        if (playerCamera != null)
        {
            normalFov = playerCamera.fieldOfView;
        }

        if (movementScript != null)
        {
            baseSensitivity = movementScript.mouseSensitivity;
        }

        if (weaponTransform != null)
        {
            hipLocalPosition = weaponTransform.localPosition;
            weaponRenderers = weaponTransform.GetComponentsInChildren<Renderer>(true);
        }

        ApplyScopeVisuals(false);
    }

    private void Update()
    {
        if (toggleMode)
        {
            if (Input.GetMouseButtonDown(scopeMouseButton))
            {
                isScoped = !isScoped;
            }
        }
        else
        {
            isScoped = Input.GetMouseButton(scopeMouseButton);
        }

        if (isScoped)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                scopedFov = Mathf.Clamp(scopedFov - scroll * 20f, minScopedFov, maxScopedFov);
            }
        }

        if (playerCamera != null)
        {
            float targetFov = isScoped ? scopedFov : normalFov;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.deltaTime * zoomSpeed);

            if (isScoped)
            {
                float activationThreshold = Mathf.Lerp(normalFov, scopedFov, 0.7f);
                if (!scopeActiveVisuals && playerCamera.fieldOfView <= activationThreshold)
                {
                    ApplyScopeVisuals(true);
                }
            }
            else if (scopeActiveVisuals)
            {
                ApplyScopeVisuals(false);
            }
        }

        if (weaponTransform != null)
        {
            Vector3 targetPos = isScoped ? adsLocalPosition : hipLocalPosition;
            weaponTransform.localPosition = Vector3.Lerp(weaponTransform.localPosition, targetPos, Time.deltaTime * zoomSpeed);
        }

        if (movementScript != null)
        {
            movementScript.mouseSensitivity = isScoped
                ? baseSensitivity * scopedSensitivityMultiplier
                : baseSensitivity;
        }
    }

    private void ApplyScopeVisuals(bool showScope)
    {
        scopeActiveVisuals = showScope;

        if (scopeOverlayUI != null)
        {
            scopeOverlayUI.SetActive(showScope);
        }

        if (hipfireCrosshairUI != null)
        {
            hipfireCrosshairUI.SetActive(!showScope);
        }

        if (weaponRenderers != null)
        {
            foreach (Renderer r in weaponRenderers)
            {
                if (r != null)
                {
                    r.enabled = !showScope;
                }
            }
        }
    }

    private void OnDisable()
    {
        if (movementScript != null)
        {
            movementScript.mouseSensitivity = baseSensitivity;
        }

        if (playerCamera != null)
        {
            playerCamera.fieldOfView = normalFov;
        }
    }
}
