using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Mengatur perpindahan sudut pandang antara Michael (Overwatch Sniper) dan Scout (Infiltrator),
/// lengkap dengan sinkronisasi HUD Persona, animasi widget Party/Switch, dan efek kedip mata (eyelid blink).
/// </summary>
public class CharacterSwitchManager : MonoBehaviour
{
    [Header("Referensi Michael")]
    [SerializeField] private MichaelMovement michaelMovement;
    [SerializeField] private GameObject michaelCameraObj;
    [SerializeField] private SniperScope sniperScope;
    [SerializeField] private SniperShoot sniperShoot;
    [SerializeField] private GameObject michaelCrosshairUI;
    [SerializeField] private PlayerHealth michaelHealth;
    [SerializeField] private SpriteRenderer michaelSpriteRenderer;
    [SerializeField] private Sprite michaelPortraitSprite;

    [Header("Referensi Scout")]
    [SerializeField] private MichaelMovement scoutMovement;
    [SerializeField] private GameObject scoutCameraObj;
    [SerializeField] private PlayerHealth scoutHealth;
    [SerializeField] private SpriteRenderer scoutSpriteRenderer;
    [SerializeField] private Sprite scoutPortraitSprite;
    [SerializeField] private ScoutRecon scoutRecon;
    [SerializeField] private GameObject scoutReconOverlayUI;

    [Header("Sinkronisasi HUD & Party Switch Kanan Bawah")]
    [SerializeField] private PersonaHealthBarUI healthBarUI;
    [SerializeField] private GameObject sniperAmmoPanelUI;
    [SerializeField] private RectTransform switchWidgetRoot;
    [SerializeField] private Image standbyPortraitImage;
    [SerializeField] private TMP_Text standbyNameText;
    [SerializeField] private TMP_Text switchSubLabelText;
    [SerializeField] private TMP_Text activeStatusText;
    [SerializeField] private Image switchHighlightFlash;

    [Header("Slot UI Opsional (Kompatibilitas)")]
    [SerializeField] private RectTransform lingkaranMichaelUI;
    [SerializeField] private RectTransform lingkaranScoutUI;

    [Header("Animasi Switch & Kedip Mata (Unscaled Time)")]
    [SerializeField] private Canvas targetHudCanvas;
    [SerializeField] private RectTransform topEyelidRect;
    [SerializeField] private RectTransform bottomEyelidRect;
    [SerializeField] private float blinkCloseDuration = 0.085f;
    [SerializeField] private float blinkHoldDuration = 0.035f;
    [SerializeField] private float blinkOpenDuration = 0.13f;
    [SerializeField] private float widgetAnimDuration = 0.22f;
    [SerializeField] private float widgetSlideDistance = 28f;

    [Header("Batas Durasi Mode Scout & UI Lingkaran")]
    [SerializeField] private float durasiScoutMaksimal = 30f;
    [SerializeField] private GameObject michaelTimerCanvas;
    [SerializeField] private Image michaelTimerRadialFill;
    [SerializeField] private TMP_Text michaelTimerText;

    [Header("Timer Mini Mode Scout di HUDCanvas")]
    [SerializeField] private GameObject scoutHudTimerPanel;
    [SerializeField] private Image scoutHudTimerFill;
    [SerializeField] private TMP_Text scoutHudTimerText;
    [SerializeField] private TMP_Text scoutHudTimerLabel;
    [SerializeField] private Image scoutHudTimerAccent;
    [SerializeField] private Image scoutHudTimerShadow;
    [SerializeField] private CanvasGroup scoutHudTimerCanvasGroup;

    private static readonly int GrayscalePropId = Shader.PropertyToID("_GrayscaleAmount");
    private MaterialPropertyBlock spritePropBlock;

    private bool sedangJadiMichael = true;
    private bool isSwitching;
    private float sisaWaktuScout;
    private Vector2 widgetBaseAnchoredPos;
    private bool hasWidgetBasePos;
    private Coroutine switchSequenceCoroutine;
    private Coroutine widgetAnimCoroutine;

    public bool IsMichaelActive => sedangJadiMichael;

    private void Awake()
    {
        CacheMissingReferences();

        if (switchWidgetRoot != null)
        {
            widgetBaseAnchoredPos = switchWidgetRoot.anchoredPosition;
            hasWidgetBasePos = true;
        }

        EnsureEyelidOverlays();
        SetEyelidClosure(0f);
    }

    private void Start()
    {
        ApplyCharacterImmediate(true);
    }

    private void Update()
    {
        if (isSwitching)
        {
            return;
        }

        if (!sedangJadiMichael)
        {
            sisaWaktuScout -= Time.deltaTime;
            UpdateScoutTimerUI();

            if (sisaWaktuScout <= 0f)
            {
                if (switchSequenceCoroutine != null)
                {
                    StopCoroutine(switchSequenceCoroutine);
                }
                switchSequenceCoroutine = StartCoroutine(SwitchWithBlinkCoroutine(true));
                return;
            }
        }

        bool switchPressed =
            (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame) ||
            Input.GetKeyDown(KeyCode.Alpha1);

        if (switchPressed)
        {
            // Cegah pindah karakter saat sedang menahan scope zoom penuh agar FOV tidak nyangkut
            if (sedangJadiMichael && sniperScope != null && sniperScope.IsScoped)
            {
                return;
            }

            if (scoutCameraObj == null && scoutMovement == null)
            {
                Debug.LogWarning("CharacterSwitchManager: Referensi Scout belum lengkap di Inspector!", this);
                return;
            }

            if (switchSequenceCoroutine != null)
            {
                StopCoroutine(switchSequenceCoroutine);
            }
            switchSequenceCoroutine = StartCoroutine(SwitchWithBlinkCoroutine(!sedangJadiMichael));
        }
    }

    public void TerapkanKarakter(bool jadiMichael)
    {
        if (!Application.isPlaying)
        {
            ApplyCharacterImmediate(jadiMichael);
            return;
        }

        if (switchSequenceCoroutine != null)
        {
            StopCoroutine(switchSequenceCoroutine);
        }
        switchSequenceCoroutine = StartCoroutine(SwitchWithBlinkCoroutine(jadiMichael));
    }

    private IEnumerator SwitchWithBlinkCoroutine(bool targetJadiMichael)
    {
        isSwitching = true;
        EnsureEyelidOverlays();

        if (topEyelidRect != null) topEyelidRect.gameObject.SetActive(true);
        if (bottomEyelidRect != null) bottomEyelidRect.gameObject.SetActive(true);

        // 1. Tutup kelopak mata dengan cepat (Cubic In)
        float elapsed = 0f;
        while (elapsed < blinkCloseDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, blinkCloseDuration));
            float eased = t * t;
            SetEyelidClosure(eased);
            yield return null;
        }
        SetEyelidClosure(1f);

        // 2. Pindah kamera, kontrol karakter, dan HUD tepat saat mata tertutup
        ApplyCharacterImmediate(targetJadiMichael);
        TriggerWidgetSwitchAnimation();

        if (blinkHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(blinkHoldDuration);
        }

        // 3. Buka kelopak mata dengan mulus (Cubic Out)
        elapsed = 0f;
        while (elapsed < blinkOpenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, blinkOpenDuration));
            float inv = 1f - t;
            float easedClose = inv * inv * inv;
            SetEyelidClosure(easedClose);
            yield return null;
        }

        SetEyelidClosure(0f);
        if (topEyelidRect != null) topEyelidRect.gameObject.SetActive(false);
        if (bottomEyelidRect != null) bottomEyelidRect.gameObject.SetActive(false);

        isSwitching = false;
        switchSequenceCoroutine = null;
    }

    private void ApplyCharacterImmediate(bool jadiMichael)
    {
        sedangJadiMichael = jadiMichael;

        // 1. Kontrol & Kamera Michael
        if (!jadiMichael && sniperScope != null)
        {
            sniperScope.ForceExitScope();
        }
        if (michaelMovement != null) michaelMovement.enabled = jadiMichael;
        if (michaelCameraObj != null) michaelCameraObj.SetActive(jadiMichael);
        if (sniperScope != null) sniperScope.enabled = jadiMichael;
        if (sniperShoot != null) sniperShoot.enabled = jadiMichael;
        if (michaelCrosshairUI != null) michaelCrosshairUI.SetActive(jadiMichael);
        if (michaelSpriteRenderer != null)
        {
            michaelSpriteRenderer.enabled = !jadiMichael;
            SetSpriteGrayscale(michaelSpriteRenderer, !jadiMichael);
        }

        // 2. Kontrol & Kamera Scout
        if (jadiMichael && scoutRecon != null)
        {
            scoutRecon.ForceExitRecon();
        }
        if (scoutMovement != null) scoutMovement.enabled = !jadiMichael;
        if (scoutCameraObj != null) scoutCameraObj.SetActive(!jadiMichael);
        if (scoutRecon != null) scoutRecon.enabled = !jadiMichael;
        if (jadiMichael && scoutReconOverlayUI != null) scoutReconOverlayUI.SetActive(false);
        if (scoutSpriteRenderer != null)
        {
            scoutSpriteRenderer.enabled = jadiMichael;
            SetSpriteGrayscale(scoutSpriteRenderer, jadiMichael);
        }

        // Pastikan kursor tetap terkunci untuk mode FPS
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // 3. Sinkronkan Health Bar Utama & Indikator Ammo Sniper
        if (healthBarUI != null)
        {
            if (jadiMichael)
            {
                healthBarUI.BindCharacter(michaelHealth, "MICHAEL", michaelPortraitSprite);
            }
            else
            {
                healthBarUI.BindCharacter(scoutHealth != null ? scoutHealth : michaelHealth, "SCOUT", scoutPortraitSprite);
            }
        }

        if (sniperAmmoPanelUI != null)
        {
            sniperAmmoPanelUI.SetActive(jadiMichael);
        }

        // 4. Perbarui Widget Party / Standby di Kanan Bawah
        UpdatePartyWidgetVisuals(jadiMichael);

        // 5. Kompatibilitas slot lama jika dipakai
        if (lingkaranMichaelUI != null)
        {
            lingkaranMichaelUI.localScale = jadiMichael ? Vector3.one * 1.12f : Vector3.one * 0.88f;
        }

        if (lingkaranScoutUI != null)
        {
            lingkaranScoutUI.localScale = !jadiMichael ? Vector3.one * 1.12f : Vector3.one * 0.88f;
        }

        // 6. Reset timer & tampilkan lingkaran hitung mundur di atas Michael + mini timer di HUDCanvas saat jadi Scout
        if (!jadiMichael)
        {
            sisaWaktuScout = durasiScoutMaksimal;
        }

        if (michaelTimerCanvas != null)
        {
            michaelTimerCanvas.SetActive(!jadiMichael);
        }

        if (scoutHudTimerPanel != null)
        {
            scoutHudTimerPanel.SetActive(!jadiMichael);
            if (jadiMichael)
            {
                scoutHudTimerPanel.transform.localScale = Vector3.one;
            }
        }

        UpdateScoutTimerUI();
    }

    private void UpdateScoutTimerUI()
    {
        float clampedRemaining = Mathf.Max(0f, sisaWaktuScout);
        float ratio = durasiScoutMaksimal > 0f
            ? Mathf.Clamp01(clampedRemaining / durasiScoutMaksimal)
            : 0f;
        bool isCritical = clampedRemaining <= 5f;

        Color normalYellow = new Color(0.98f, 0.80f, 0.08f, 1f);
        Color criticalCrimson = new Color(0.902f, 0.098f, 0.18f, 1f);
        Color activeAccent = isCritical ? criticalCrimson : normalYellow;
        float blinkPulse = isCritical ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f))) : 1f;

        if (michaelTimerRadialFill != null)
        {
            michaelTimerRadialFill.fillAmount = ratio;
            michaelTimerRadialFill.color = activeAccent;
        }

        if (michaelTimerText != null)
        {
            michaelTimerText.text = Mathf.CeilToInt(clampedRemaining).ToString();
        }

        if (scoutHudTimerFill != null)
        {
            scoutHudTimerFill.fillAmount = ratio;
            scoutHudTimerFill.color = isCritical
                ? Color.Lerp(criticalCrimson, Color.white, (1f - blinkPulse) * 0.45f)
                : normalYellow;
        }

        if (scoutHudTimerText != null)
        {
            scoutHudTimerText.text = $"{clampedRemaining:0.0}s";
            scoutHudTimerText.color = isCritical
                ? Color.Lerp(criticalCrimson, Color.white, 0.35f)
                : Color.white;
        }

        if (scoutHudTimerLabel != null)
        {
            scoutHudTimerLabel.text = isCritical ? "LOW TIME!" : "SCOUT MODE";
            scoutHudTimerLabel.color = activeAccent;
        }

        if (scoutHudTimerAccent != null)
        {
            scoutHudTimerAccent.color = activeAccent;
        }

        if (scoutHudTimerShadow != null)
        {
            scoutHudTimerShadow.color = activeAccent;
        }

        if (scoutHudTimerCanvasGroup != null)
        {
            scoutHudTimerCanvasGroup.alpha = blinkPulse;
        }

        if (scoutHudTimerPanel != null && !sedangJadiMichael)
        {
            float scale = isCritical ? (1f + (blinkPulse - 0.55f) * 0.08f) : 1f;
            scoutHudTimerPanel.transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void UpdatePartyWidgetVisuals(bool jadiMichael)
    {
        // Panel kanan bawah menampilkan rekan STANDBY yang siap di-switch + status karakter aktif
        if (standbyPortraitImage != null)
        {
            Sprite targetStandbySprite = jadiMichael ? scoutPortraitSprite : michaelPortraitSprite;
            if (targetStandbySprite != null)
            {
                standbyPortraitImage.sprite = targetStandbySprite;
            }
        }

        if (standbyNameText != null)
        {
            standbyNameText.text = jadiMichael ? "SCOUT" : "MICHAEL";
        }

        if (switchSubLabelText != null)
        {
            switchSubLabelText.text = jadiMichael ? "SWITCH // RECON" : "SWITCH // SNIPER";
        }

        if (activeStatusText != null)
        {
            activeStatusText.text = jadiMichael
                ? "<color=#E6192E>>></color> ACTIVE: <b>MICHAEL</b>"
                : "<color=#29E68F>>></color> ACTIVE: <b>SCOUT</b>";
        }
    }

    private void TriggerWidgetSwitchAnimation()
    {
        if (switchWidgetRoot == null)
        {
            return;
        }

        if (!hasWidgetBasePos)
        {
            widgetBaseAnchoredPos = switchWidgetRoot.anchoredPosition;
            hasWidgetBasePos = true;
        }

        if (widgetAnimCoroutine != null)
        {
            StopCoroutine(widgetAnimCoroutine);
        }
        widgetAnimCoroutine = StartCoroutine(AnimateWidgetCoroutine());
    }

    private IEnumerator AnimateWidgetCoroutine()
    {
        float elapsed = 0f;
        Vector2 startPos = widgetBaseAnchoredPos + new Vector2(widgetSlideDistance, -10f);

        if (switchHighlightFlash != null)
        {
            switchHighlightFlash.color = new Color(1f, 1f, 1f, 0.85f);
        }

        while (elapsed < widgetAnimDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, widgetAnimDuration));
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv * inv);

            switchWidgetRoot.anchoredPosition = Vector2.LerpUnclamped(startPos, widgetBaseAnchoredPos, easeOut);

            float pop = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
            switchWidgetRoot.localScale = new Vector3(pop, pop, 1f);

            if (switchHighlightFlash != null)
            {
                switchHighlightFlash.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.85f, 0f, easeOut));
            }

            yield return null;
        }

        switchWidgetRoot.anchoredPosition = widgetBaseAnchoredPos;
        switchWidgetRoot.localScale = Vector3.one;

        if (switchHighlightFlash != null)
        {
            switchHighlightFlash.color = new Color(1f, 1f, 1f, 0f);
        }

        widgetAnimCoroutine = null;
    }

    private void CacheMissingReferences()
    {
        if (michaelMovement != null)
        {
            if (michaelHealth == null) michaelHealth = michaelMovement.GetComponent<PlayerHealth>();
            if (michaelSpriteRenderer == null) michaelSpriteRenderer = michaelMovement.GetComponent<SpriteRenderer>();
            if (michaelPortraitSprite == null && michaelSpriteRenderer != null) michaelPortraitSprite = michaelSpriteRenderer.sprite;
        }

        if (scoutMovement != null)
        {
            if (scoutHealth == null) scoutHealth = scoutMovement.GetComponent<PlayerHealth>();
            if (scoutSpriteRenderer == null) scoutSpriteRenderer = scoutMovement.GetComponent<SpriteRenderer>();
            if (scoutPortraitSprite == null && scoutSpriteRenderer != null) scoutPortraitSprite = scoutSpriteRenderer.sprite;
        }

        if (healthBarUI == null)
        {
            healthBarUI = FindAnyObjectByType<PersonaHealthBarUI>();
        }

        if (targetHudCanvas == null)
        {
            if (healthBarUI != null)
            {
                targetHudCanvas = healthBarUI.GetComponentInParent<Canvas>();
            }
            if (targetHudCanvas == null)
            {
                targetHudCanvas = FindAnyObjectByType<Canvas>();
            }
        }
    }

    private void EnsureEyelidOverlays()
    {
        if (topEyelidRect != null && bottomEyelidRect != null)
        {
            return;
        }

        if (targetHudCanvas == null)
        {
            return;
        }

        GameObject container = new GameObject("EyelidBlinkOverlay", typeof(RectTransform));
        container.transform.SetParent(targetHudCanvas.transform, false);
        container.transform.SetAsLastSibling();

        RectTransform containerRt = container.GetComponent<RectTransform>();
        containerRt.anchorMin = Vector2.zero;
        containerRt.anchorMax = Vector2.one;
        containerRt.offsetMin = Vector2.zero;
        containerRt.offsetMax = Vector2.zero;

        topEyelidRect = CreateEyelidHalf("TopEyelid", containerRt, true);
        bottomEyelidRect = CreateEyelidHalf("BottomEyelid", containerRt, false);

        topEyelidRect.gameObject.SetActive(false);
        bottomEyelidRect.gameObject.SetActive(false);
    }

    private static RectTransform CreateEyelidHalf(string objName, RectTransform parent, bool isTop)
    {
        GameObject lidObj = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        lidObj.transform.SetParent(parent, false);

        RectTransform rt = lidObj.GetComponent<RectTransform>();
        rt.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rt.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rt.pivot = isTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 0f);

        Image img = lidObj.GetComponent<Image>();
        img.color = new Color(0.03f, 0.03f, 0.045f, 1f);
        img.raycastTarget = false;

        return rt;
    }

    private void SetEyelidClosure(float normalizedClosure)
    {
        float clamped = Mathf.Clamp01(normalizedClosure);
        float targetMaxAnchor = 0.54f * clamped;

        if (topEyelidRect != null)
        {
            topEyelidRect.anchorMin = new Vector2(0f, 1f - targetMaxAnchor);
            topEyelidRect.anchorMax = new Vector2(1f, 1f);
            topEyelidRect.offsetMin = Vector2.zero;
            topEyelidRect.offsetMax = Vector2.zero;
        }

        if (bottomEyelidRect != null)
        {
            bottomEyelidRect.anchorMin = new Vector2(0f, 0f);
            bottomEyelidRect.anchorMax = new Vector2(1f, targetMaxAnchor);
            bottomEyelidRect.offsetMin = Vector2.zero;
            bottomEyelidRect.offsetMax = Vector2.zero;
        }
    }
    private void SetSpriteGrayscale(SpriteRenderer sr, bool isGrayscale)
    {
        if (sr == null)
        {
            return;
        }

        if (spritePropBlock == null)
        {
            spritePropBlock = new MaterialPropertyBlock();
        }

        sr.GetPropertyBlock(spritePropBlock);
        spritePropBlock.SetFloat(GrayscalePropId, isGrayscale ? 1f : 0f);
        sr.SetPropertyBlock(spritePropBlock);
    }
}