using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur mekanik bidikan (ADS) & zoom scope sniper bergaya Persona saat klik kanan ditekan,
/// lengkap dengan transisi snap-in/fade (Coroutine unscaledDeltaTime), indikator zoom real-time,
/// serta sinkronisasi status READY / CHAMBERING / RELOADING dari SniperShoot.
/// </summary>
public class SniperScope : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private MichaelMovement movementScript;
    [SerializeField] private Transform weaponTransform;
    [SerializeField] private GameObject scopeOverlayUI;
    [SerializeField] private GameObject hipfireCrosshairUI;

    [Header("HUD Scope Persona Dinamis")]
    [SerializeField] private SniperShoot sniperShoot;
    [SerializeField] private CanvasGroup scopeCanvasGroup;
    [SerializeField] private RectTransform scopeVisualRoot;
    [SerializeField] private TMP_Text scopeZoomText;
    [SerializeField] private TMP_Text scopeStatusText;
    [SerializeField] private Image scopeStatusAccentBar;
    [SerializeField] private Image scopeChamberFill;

    [Header("Pengaturan Zoom & Transisi")]
    [Tooltip("0 = Klik Kiri, 1 = Klik Kanan")]
    [SerializeField] private int scopeMouseButton = 1;
    [SerializeField] private float scopedFov = 18f;
    [SerializeField] private float minScopedFov = 8f;
    [SerializeField] private float maxScopedFov = 35f;
    [SerializeField] private float zoomSpeed = 12f;
    [SerializeField] private float scopedSensitivityMultiplier = 0.35f;
    [SerializeField] private bool toggleMode = false;
    [SerializeField] private float transitionInDuration = 0.16f;
    [SerializeField] private float transitionOutDuration = 0.12f;
    [SerializeField] private float snapStartScale = 1.12f;

    [Header("Posisi Senjata")]
    [SerializeField] private Vector3 adsLocalPosition = new Vector3(0f, -1.25f, 1.35f);

    private float normalFov = 60f;
    private float baseSensitivity = 2f;
    private Vector3 hipLocalPosition;
    private Renderer[] weaponRenderers;
    private bool isScoped;
    private bool scopeActiveVisuals;
    private Coroutine transitionCoroutine;

    public bool IsScoped => isScoped;

    private void Awake()
    {
        if (sniperShoot == null)
        {
            sniperShoot = GetComponent<SniperShoot>();
        }

        if (scopeOverlayUI != null)
        {
            if (scopeCanvasGroup == null)
            {
                scopeCanvasGroup = scopeOverlayUI.GetComponent<CanvasGroup>();
            }
            if (scopeVisualRoot == null)
            {
                scopeVisualRoot = scopeOverlayUI.GetComponent<RectTransform>();
            }
        }
    }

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

        ApplyScopeVisualsInstant(false);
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
                float activationThreshold = Mathf.Lerp(normalFov, scopedFov, 0.55f);
                if (!scopeActiveVisuals && playerCamera.fieldOfView <= activationThreshold)
                {
                    StartScopeTransition(true);
                }
            }
            else if (scopeActiveVisuals)
            {
                StartScopeTransition(false);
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

        if (scopeActiveVisuals)
        {
            UpdateScopeHUD();
        }
    }

    /// <summary>
    /// Memaksa keluar dari scope (dipanggil saat berpindah karakter).
    /// </summary>
    public void ForceExitScope()
    {
        isScoped = false;
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        if (movementScript != null)
        {
            movementScript.mouseSensitivity = baseSensitivity;
        }

        if (playerCamera != null)
        {
            playerCamera.fieldOfView = normalFov;
        }

        if (weaponTransform != null)
        {
            weaponTransform.localPosition = hipLocalPosition;
        }

        ApplyScopeVisualsInstant(false);
    }

    private void StartScopeTransition(bool showScope)
    {
        scopeActiveVisuals = showScope;

        if (hipfireCrosshairUI != null)
        {
            hipfireCrosshairUI.SetActive(!showScope);
        }

        SetWeaponRenderersEnabled(!showScope);

        if (scopeOverlayUI == null)
        {
            return;
        }

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
        }
        transitionCoroutine = StartCoroutine(ScopeTransitionCoroutine(showScope));
    }

    private IEnumerator ScopeTransitionCoroutine(bool showScope)
    {
        if (showScope)
        {
            scopeOverlayUI.SetActive(true);
            UpdateScopeHUD();

            float startAlpha = scopeCanvasGroup != null ? scopeCanvasGroup.alpha : 0f;
            float elapsed = 0f;

            while (elapsed < transitionInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, transitionInDuration));
                float inv = 1f - t;
                float eased = 1f - (inv * inv * inv);

                if (scopeCanvasGroup != null)
                {
                    scopeCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, eased);
                }

                if (scopeVisualRoot != null)
                {
                    float s = Mathf.Lerp(snapStartScale, 1f, eased);
                    scopeVisualRoot.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            if (scopeCanvasGroup != null) scopeCanvasGroup.alpha = 1f;
            if (scopeVisualRoot != null) scopeVisualRoot.localScale = Vector3.one;
        }
        else
        {
            float startAlpha = scopeCanvasGroup != null ? scopeCanvasGroup.alpha : 1f;
            float elapsed = 0f;

            while (elapsed < transitionOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, transitionOutDuration));

                if (scopeCanvasGroup != null)
                {
                    scopeCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                }

                if (scopeVisualRoot != null)
                {
                    float s = Mathf.Lerp(1f, 1.07f, t);
                    scopeVisualRoot.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            if (scopeCanvasGroup != null) scopeCanvasGroup.alpha = 0f;
            if (scopeVisualRoot != null) scopeVisualRoot.localScale = Vector3.one;
            scopeOverlayUI.SetActive(false);
        }

        transitionCoroutine = null;
    }

    private void ApplyScopeVisualsInstant(bool showScope)
    {
        scopeActiveVisuals = showScope;

        if (scopeCanvasGroup != null)
        {
            scopeCanvasGroup.alpha = showScope ? 1f : 0f;
        }

        if (scopeVisualRoot != null)
        {
            scopeVisualRoot.localScale = Vector3.one;
        }

        if (scopeOverlayUI != null)
        {
            scopeOverlayUI.SetActive(showScope);
        }

        if (hipfireCrosshairUI != null)
        {
            hipfireCrosshairUI.SetActive(!showScope);
        }

        SetWeaponRenderersEnabled(!showScope);
    }

    private void SetWeaponRenderersEnabled(bool visible)
    {
        if (weaponRenderers == null)
        {
            return;
        }

        foreach (Renderer r in weaponRenderers)
        {
            if (r != null)
            {
                r.enabled = visible;
            }
        }
    }

    private void UpdateScopeHUD()
    {
        if (scopeZoomText != null && playerCamera != null)
        {
            float zoomFactor = normalFov / Mathf.Max(1f, playerCamera.fieldOfView);
            scopeZoomText.text = $"<size=128%><b>{zoomFactor:0.0}x</b></size> <color=#E6192E>// OVERWATCH</color>";
        }

        if (sniperShoot != null)
        {
            bool reloading = sniperShoot.IsReloading;
            bool chambering = sniperShoot.IsChambering;
            float progress = sniperShoot.ChamberProgress;

            if (scopeStatusText != null)
            {
                if (reloading)
                {
                    scopeStatusText.text = "RELOADING";
                    scopeStatusText.color = new Color(0.98f, 0.80f, 0.14f, 1f);
                }
                else if (chambering)
                {
                    scopeStatusText.text = "CHAMBERING";
                    scopeStatusText.color = new Color(0.82f, 0.84f, 0.89f, 1f);
                }
                else if (sniperShoot.CurrentMagAmmo <= 0)
                {
                    scopeStatusText.text = "EMPTY [R]";
                    scopeStatusText.color = new Color(0.902f, 0.098f, 0.18f, 1f);
                }
                else
                {
                    scopeStatusText.text = $"READY  {sniperShoot.CurrentMagAmmo:00}/{sniperShoot.ReserveAmmo:00}";
                    scopeStatusText.color = Color.white;
                }
            }

            if (scopeStatusAccentBar != null)
            {
                scopeStatusAccentBar.color = reloading
                    ? new Color(0.98f, 0.80f, 0.14f, 1f)
                    : (chambering ? new Color(0.65f, 0.68f, 0.75f, 1f) : new Color(0.902f, 0.098f, 0.18f, 1f));
            }

            if (scopeChamberFill != null)
            {
                scopeChamberFill.fillAmount = progress;
                scopeChamberFill.color = reloading
                    ? new Color(0.98f, 0.80f, 0.14f, 1f)
                    : (progress < 0.99f ? new Color(0.82f, 0.84f, 0.89f, 1f) : new Color(0.902f, 0.098f, 0.18f, 1f));
            }
        }
    }

    private void OnDisable()
    {
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        isScoped = false;
        scopeActiveVisuals = false;

        if (scopeCanvasGroup != null)
        {
            scopeCanvasGroup.alpha = 0f;
        }

        if (scopeVisualRoot != null)
        {
            scopeVisualRoot.localScale = Vector3.one;
        }

        if (scopeOverlayUI != null)
        {
            scopeOverlayUI.SetActive(false);
        }

        SetWeaponRenderersEnabled(true);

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
