using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur mode Recon / Teropong Investigasi bergaya Persona khusus Scout:
/// - Zoom kamera ringan saat klik kanan ditahan
/// - Transisi snap-in / fade menggunakan Coroutine unscaledDeltaTime
/// - Pemindaian NPC (SCANNING... / GUARD // CLEAR / TARGET // MAFIA)
/// - Bar STEALTH / SUSPICION yang bereaksi terhadap jarak dan pemindaian target
/// </summary>
public class ScoutRecon : MonoBehaviour
{
    public static event Action<ReconTarget> OnAnyTargetScanned;
    [Header("Referensi Utama")]
    [SerializeField] private Camera scoutCamera;
    [SerializeField] private MichaelMovement scoutMovement;
    [SerializeField] private GameObject reconOverlayUI;
    [SerializeField] private CanvasGroup reconCanvasGroup;
    [SerializeField] private RectTransform reconVisualRoot;

    [Header("Elemen HUD Recon Dinamis")]
    [SerializeField] private TMP_Text reconZoomText;
    [SerializeField] private GameObject targetInfoCard;
    [SerializeField] private CanvasGroup targetInfoCanvasGroup;
    [SerializeField] private TMP_Text targetStatusText;
    [SerializeField] private TMP_Text targetNameText;
    [SerializeField] private TMP_Text targetMetaText;
    [SerializeField] private Image targetAccentBar;
    [SerializeField] private Image targetScanFill;
    [SerializeField] private Image stealthBarFill;
    [SerializeField] private TMP_Text stealthPercentText;
    [SerializeField] private TMP_Text stealthStateText;

    [Header("Pengaturan Zoom & Transisi")]
    [Tooltip("0 = Klik Kiri, 1 = Klik Kanan")]
    [SerializeField] private int reconMouseButton = 1;
    [SerializeField] private bool toggleMode = false;
    [SerializeField] private float reconFov = 34f;
    [SerializeField] private float minReconFov = 22f;
    [SerializeField] private float maxReconFov = 48f;
    [SerializeField] private float zoomSpeed = 10f;
    [SerializeField] private float reconSensitivityMultiplier = 0.55f;
    [SerializeField] private float transitionInDuration = 0.16f;
    [SerializeField] private float transitionOutDuration = 0.12f;
    [SerializeField] private float snapStartScale = 1.09f;

    [Header("Pengaturan Scan & Stealth")]
    [SerializeField] private float maxScanDistance = 65f;
    [SerializeField, Range(0.04f, 0.25f)] private float aimViewportRadius = 0.12f;
    [SerializeField] private float suspicionDetectDistance = 18f;
    [SerializeField] private float suspicionRiseRate = 28f;
    [SerializeField] private float suspicionDecayRate = 18f;

    [Header("Warna Persona Analisis")]
    [SerializeField] private Color cyanColor = new Color(0f, 0.90f, 1f, 1f);
    [SerializeField] private Color yellowColor = new Color(0.98f, 0.80f, 0.08f, 1f);
    [SerializeField] private Color mafiaRedColor = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private Color clearGreenColor = new Color(0.16f, 0.90f, 0.56f, 1f);

    private float normalFov = 60f;
    private float baseSensitivity = 2f;
    private bool isReconActive;
    private bool overlayVisible;
    private float suspicionValue;

    private ReconTarget currentTarget;
    private float currentScanProgress;
    private CharacterSwitchManager switchManager;
    private readonly HashSet<ReconTarget> scannedTargets = new HashSet<ReconTarget>();
    private readonly List<ReconTarget> cachedTargets = new List<ReconTarget>();
    private Coroutine transitionCoroutine;

    public bool IsReconActive => isReconActive;
    public float SuspicionLevel => suspicionValue;

    private void Awake()
    {
        if (scoutMovement == null)
        {
            scoutMovement = GetComponent<MichaelMovement>();
        }

        if (scoutCamera == null && scoutMovement != null && scoutMovement.playerCamera != null)
        {
            scoutCamera = scoutMovement.playerCamera.GetComponent<Camera>();
        }

        if (reconOverlayUI != null)
        {
            if (reconCanvasGroup == null)
            {
                reconCanvasGroup = reconOverlayUI.GetComponent<CanvasGroup>();
            }
            if (reconVisualRoot == null)
            {
                reconVisualRoot = reconOverlayUI.GetComponent<RectTransform>();
            }
        }
    }

    private void Start()
    {
        if (scoutCamera != null)
        {
            normalFov = scoutCamera.fieldOfView;
        }

        if (scoutMovement != null)
        {
            baseSensitivity = scoutMovement.mouseSensitivity;
        }

        switchManager = FindAnyObjectByType<CharacterSwitchManager>();
        RefreshTargetCache();
        ApplyOverlayInstant(false);
    }

    private void Update()
    {
        if (toggleMode)
        {
            if (Input.GetMouseButtonDown(reconMouseButton))
            {
                isReconActive = !isReconActive;
            }
        }
        else
        {
            isReconActive = Input.GetMouseButton(reconMouseButton);
        }

        if (isReconActive)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                reconFov = Mathf.Clamp(reconFov - scroll * 18f, minReconFov, maxReconFov);
            }
        }

        if (scoutCamera != null)
        {
            float targetFov = isReconActive ? reconFov : normalFov;
            scoutCamera.fieldOfView = Mathf.Lerp(scoutCamera.fieldOfView, targetFov, Time.deltaTime * zoomSpeed);
        }

        if (scoutMovement != null)
        {
            scoutMovement.mouseSensitivity = isReconActive
                ? baseSensitivity * reconSensitivityMultiplier
                : baseSensitivity;
        }

        if (isReconActive != overlayVisible)
        {
            StartOverlayTransition(isReconActive);
        }

        if (isReconActive)
        {
            UpdateZoomReadout();
            UpdateTargetScan();
            UpdateSuspicionMeter();
        }
        else
        {
            DecaySuspicionOnly();
        }
    }

    private void OnDisable()
    {
        ForceExitRecon();
    }

    /// <summary>
    /// Memaksa keluar dari mode Recon (misalnya saat berpindah kembali ke Michael).
    /// </summary>
    public void ForceExitRecon()
    {
        isReconActive = false;
        overlayVisible = false;
        currentTarget = null;
        currentScanProgress = 0f;

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        if (scoutMovement != null)
        {
            scoutMovement.mouseSensitivity = baseSensitivity;
        }

        if (scoutCamera != null)
        {
            scoutCamera.fieldOfView = normalFov;
        }

        ApplyOverlayInstant(false);
    }

    public void RefreshTargetCache()
    {
        cachedTargets.Clear();
        ReconTarget[] found = FindObjectsByType<ReconTarget>(FindObjectsSortMode.None);
        cachedTargets.AddRange(found);
    }

    private void StartOverlayTransition(bool show)
    {
        overlayVisible = show;

        if (reconOverlayUI == null)
        {
            return;
        }

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
        }
        transitionCoroutine = StartCoroutine(OverlayTransitionCoroutine(show));
    }

    private IEnumerator OverlayTransitionCoroutine(bool show)
    {
        if (show)
        {
            reconOverlayUI.SetActive(true);
            float startAlpha = reconCanvasGroup != null ? reconCanvasGroup.alpha : 0f;
            float elapsed = 0f;

            while (elapsed < transitionInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, transitionInDuration));
                float inv = 1f - t;
                float eased = 1f - (inv * inv * inv);

                if (reconCanvasGroup != null)
                {
                    reconCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, eased);
                }

                if (reconVisualRoot != null)
                {
                    float s = Mathf.Lerp(snapStartScale, 1f, eased);
                    reconVisualRoot.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            if (reconCanvasGroup != null) reconCanvasGroup.alpha = 1f;
            if (reconVisualRoot != null) reconVisualRoot.localScale = Vector3.one;
        }
        else
        {
            float startAlpha = reconCanvasGroup != null ? reconCanvasGroup.alpha : 1f;
            float elapsed = 0f;

            while (elapsed < transitionOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, transitionOutDuration));

                if (reconCanvasGroup != null)
                {
                    reconCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                }

                if (reconVisualRoot != null)
                {
                    float s = Mathf.Lerp(1f, 1.05f, t);
                    reconVisualRoot.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            ApplyOverlayInstant(false);
        }

        transitionCoroutine = null;
    }

    private void ApplyOverlayInstant(bool show)
    {
        if (reconCanvasGroup != null)
        {
            reconCanvasGroup.alpha = show ? 1f : 0f;
        }

        if (reconVisualRoot != null)
        {
            reconVisualRoot.localScale = Vector3.one;
        }

        if (reconOverlayUI != null)
        {
            reconOverlayUI.SetActive(show);
        }

        if (!show && targetInfoCard != null)
        {
            targetInfoCard.SetActive(false);
        }
    }

    private void UpdateZoomReadout()
    {
        if (reconZoomText == null || scoutCamera == null)
        {
            return;
        }

        float zoomFactor = normalFov / Mathf.Max(1f, scoutCamera.fieldOfView);
        reconZoomText.text = $"<size=122%><b>{zoomFactor:0.0}x</b></size> <color=#00E5FF>// RECON</color>";
    }

    private void UpdateTargetScan()
    {
        ReconTarget detected = FindTargetInView(out float distanceMeters);

        if (detected != currentTarget)
        {
            currentTarget = detected;
            currentScanProgress = (currentTarget != null && scannedTargets.Contains(currentTarget)) ? 1f : 0f;
        }

        if (currentTarget == null)
        {
            if (targetInfoCard != null && targetInfoCard.activeSelf)
            {
                targetInfoCard.SetActive(false);
            }
            return;
        }

        if (targetInfoCard != null && !targetInfoCard.activeSelf)
        {
            targetInfoCard.SetActive(true);
        }

        if (currentScanProgress < 1f)
        {
            currentScanProgress = Mathf.Clamp01(currentScanProgress + Time.unscaledDeltaTime / currentTarget.ScanDuration);
            if (currentScanProgress >= 1f)
            {
                scannedTargets.Add(currentTarget);
                currentTarget.Reveal();
                if (currentTarget.IsMafia)
                {
                    suspicionValue = Mathf.Clamp(suspicionValue + 22f, 0f, 100f);
                }
                OnAnyTargetScanned?.Invoke(currentTarget);
            }
        }

        bool isScanComplete = currentScanProgress >= 1f;
        Color accentColor;
        string statusLine;
        string nameLine;
        string metaLine;

        if (!isScanComplete)
        {
            accentColor = yellowColor;
            int pct = Mathf.RoundToInt(currentScanProgress * 100f);
            statusLine = $"SCANNING... {pct}%";
            nameLine = "ANALYZING";
            metaLine = $"DIST: {distanceMeters:0.0}m // ID: PENDING";
        }
        else if (currentTarget.IsMafia)
        {
            accentColor = mafiaRedColor;
            statusLine = currentTarget.IsRevealed ? "TARGET // MAFIA EXPOSED" : "TARGET // MAFIA";
            nameLine = currentTarget.DisplayName.ToUpperInvariant();
            metaLine = currentTarget.IsRevealed
                ? "DISARMED! TEKAN [1] & EKSEKUSI"
                : $"DIST: {distanceMeters:0.0}m // {currentTarget.RoleLabel.ToUpperInvariant()}";
        }
        else
        {
            accentColor = clearGreenColor;
            statusLine = "GUARD // CLEAR";
            nameLine = currentTarget.DisplayName.ToUpperInvariant();
            metaLine = $"DIST: {distanceMeters:0.0}m // {currentTarget.RoleLabel.ToUpperInvariant()}";
        }

        if (targetStatusText != null)
        {
            targetStatusText.text = statusLine;
            targetStatusText.color = accentColor;
        }

        if (targetNameText != null)
        {
            targetNameText.text = nameLine;
        }

        if (targetMetaText != null)
        {
            targetMetaText.text = metaLine;
        }

        if (targetAccentBar != null)
        {
            targetAccentBar.color = accentColor;
        }

        if (targetScanFill != null)
        {
            targetScanFill.fillAmount = currentScanProgress;
            targetScanFill.color = accentColor;
        }

        if (targetInfoCanvasGroup != null)
        {
            float pulse = !isScanComplete ? (0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 14f)) : 1f;
            targetInfoCanvasGroup.alpha = pulse;
        }
    }

    private ReconTarget FindTargetInView(out float bestDistance)
    {
        bestDistance = 0f;
        if (scoutCamera == null)
        {
            return null;
        }

        // 1. Cek Physics Raycast terlebih dahulu (berhenti di tembok/peti agar tidak scan tembus)
        Ray ray = scoutCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] rayHits = Physics.RaycastAll(ray, maxScanDistance, ~0, QueryTriggerInteraction.Ignore);
        if (rayHits != null && rayHits.Length > 0)
        {
            Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));
            Transform selfRoot = GetScoutCharacterRoot();
            for (int i = 0; i < rayHits.Length; i++)
            {
                Collider col = rayHits[i].collider;
                if (col == null || col.CompareTag("Player") || col.transform.IsChildOf(selfRoot) || col.GetComponent<PlayerOnlyBarrier>() != null)
                {
                    continue;
                }

                ReconTarget hitTarget = col.GetComponentInParent<ReconTarget>();
                if (hitTarget != null && !IsTargetDead(hitTarget))
                {
                    bestDistance = rayHits[i].distance;
                    return hitTarget;
                }
                break; // Terhalang tembok atau cover
            }
        }

        // 2. Fallback sudut pandang viewport (tetap wajib lolos Line of Sight & target masih hidup)
        if (cachedTargets.Count == 0)
        {
            RefreshTargetCache();
        }

        ReconTarget best = null;
        float bestViewportOffset = aimViewportRadius;
        Vector2 screenCenter = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < cachedTargets.Count; i++)
        {
            ReconTarget candidate = cachedTargets[i];
            if (candidate == null || !candidate.gameObject.activeInHierarchy || IsTargetDead(candidate))
            {
                continue;
            }

            Vector3 worldPoint = candidate.transform.position + Vector3.up * candidate.FocusHeightOffset;
            Vector3 vp = scoutCamera.WorldToViewportPoint(worldPoint);
            if (vp.z <= 0f || vp.z > maxScanDistance)
            {
                continue;
            }

            float offset = Vector2.Distance(new Vector2(vp.x, vp.y), screenCenter);
            if (offset < bestViewportOffset && HasLineOfSightToTarget(candidate, worldPoint))
            {
                bestViewportOffset = offset;
                best = candidate;
                bestDistance = vp.z;
            }
        }

        return best;
    }

    private static bool IsTargetDead(ReconTarget target)
    {
        EnemyGuardAI guard = target != null ? target.GetComponent<EnemyGuardAI>() : null;
        return guard != null && guard.IsDead;
    }

    private bool HasLineOfSightToTarget(ReconTarget target, Vector3 targetPoint)
    {
        Vector3 origin = scoutCamera.transform.position;
        Vector3 toTarget = targetPoint - origin;
        float dist = toTarget.magnitude;
        if (dist <= 0.1f)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(origin, toTarget / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            return true;
        }

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        Transform selfRoot = GetScoutCharacterRoot();
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.CompareTag("Player") || col.transform.IsChildOf(selfRoot) || col.GetComponent<PlayerOnlyBarrier>() != null)
            {
                continue;
            }

            if (col.transform.IsChildOf(target.transform))
            {
                return true;
            }

            // Terhalang tembok/peti/pintu terlebih dahulu
            return false;
        }

        return true;
    }

    private Transform GetScoutCharacterRoot()
    {
        PlayerHealth ownerHealth = GetComponentInParent<PlayerHealth>();
        return ownerHealth != null ? ownerHealth.transform : transform;
    }

    private void UpdateSuspicionMeter()
    {
        float risePressure = 0f;
        Vector3 scoutPos = transform.position;

        for (int i = 0; i < cachedTargets.Count; i++)
        {
            ReconTarget t = cachedTargets[i];
            if (t == null || !t.gameObject.activeInHierarchy || IsTargetDead(t))
            {
                continue;
            }

            float dist = Vector3.Distance(scoutPos, t.transform.position);
            if (dist < suspicionDetectDistance)
            {
                float closeness = 1f - Mathf.Clamp01(dist / Mathf.Max(0.1f, suspicionDetectDistance));
                float mafiaBoost = t.IsMafia ? 1.45f : 0.85f;
                risePressure += closeness * t.SuspicionMultiplier * mafiaBoost;
            }
        }

        if (currentTarget != null && currentTarget.IsMafia && currentScanProgress >= 0.4f)
        {
            risePressure += 0.45f;
        }

        if (risePressure > 0.05f)
        {
            float crouchStealthFactor = (scoutMovement != null && scoutMovement.IsCrouching) ? 0.55f : 1f;
            suspicionValue = Mathf.Clamp(suspicionValue + risePressure * crouchStealthFactor * suspicionRiseRate * Time.deltaTime, 0f, 100f);
        }
        else
        {
            suspicionValue = Mathf.Clamp(suspicionValue - suspicionDecayRate * Time.deltaTime, 0f, 100f);
        }

        RefreshStealthUI();

        // Konsekuensi loop lembut: jika kecurigaan penuh (100%), reset meter & tarik Scout kembali ke Michael
        if (suspicionValue >= 100f && switchManager != null && !switchManager.IsMichaelActive)
        {
            suspicionValue = 0f;
            RefreshStealthUI();
            Debug.Log("[STEALTH] Scout ketahuan 100%! Otomatis kembali ke Michael.");
            switchManager.TerapkanKarakter(true);
        }
    }

    private void DecaySuspicionOnly()
    {
        if (suspicionValue > 0f)
        {
            suspicionValue = Mathf.Clamp(suspicionValue - suspicionDecayRate * Time.deltaTime, 0f, 100f);
        }
    }

    private void RefreshStealthUI()
    {
        float ratio = Mathf.Clamp01(suspicionValue / 100f);
        Color barColor;
        string stateLabel;

        if (suspicionValue >= 70f)
        {
            barColor = mafiaRedColor;
            stateLabel = "ALERT // EXPOSED";
        }
        else if (suspicionValue >= 35f)
        {
            barColor = yellowColor;
            stateLabel = "CAUTION // WATCHED";
        }
        else
        {
            barColor = cyanColor;
            stateLabel = "STEALTH // HIDDEN";
        }

        if (stealthBarFill != null)
        {
            stealthBarFill.fillAmount = ratio;
            stealthBarFill.color = barColor;
        }

        if (stealthPercentText != null)
        {
            stealthPercentText.text = $"{Mathf.RoundToInt(suspicionValue)}%";
            stealthPercentText.color = barColor;
        }

        if (stealthStateText != null)
        {
            stealthStateText.text = stateLabel;
            stealthStateText.color = barColor;
        }
    }
}
