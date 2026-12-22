using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur tampilan Health Bar bergaya Persona dengan animasi berbasis Coroutine:
/// - Bar 2 lapis (bar utama + delayed damage trail)
/// - Tipografi hierarkis untuk angka HP dan sinkronisasi nama/potret karakter aktif
/// - UI Shake (horizontal & vertical 0.25s, unscaled time)
/// - Portrait Flash Hit (kilatan merah/putih di atas potret)
/// - Expression Swap (Normal / Hurt 0.8s / LowHP < 25%)
/// - Low HP Pulse (panel berdenyut merah terus-menerus saat HP < 25%)
/// </summary>
public class PersonaHealthBarUI : MonoBehaviour
{
    [Header("Referensi Utama")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private RectTransform panelTransform;
    [SerializeField] private Image panelBackgroundImage;
    [SerializeField] private Image fillImage;
    [SerializeField] private Image damageTrailImage;
    [SerializeField] private TMP_Text hpValueText;
    [SerializeField] private TMP_Text characterNameText;

    [Header("Potret & Ekspresi Karakter")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private Image portraitFlashOverlay;
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite hurtSprite;
    [SerializeField] private Sprite lowHpSprite;
    [SerializeField] private float hurtExpressionDuration = 0.8f;

    [Header("Warna Bar & Low HP Pulse")]
    [SerializeField] private Color healthyColor = new Color(0.16f, 0.90f, 0.56f, 1f);
    [SerializeField] private Color warningColor = new Color(0.98f, 0.80f, 0.14f, 1f);
    [SerializeField] private Color criticalColor = new Color(0.90f, 0.10f, 0.18f, 1f);
    [SerializeField] private Color lowHpPulseColor = new Color(0.58f, 0.05f, 0.10f, 0.98f);
    [SerializeField] private float lowHpPulseSpeed = 6f;

    [Header("Efek Shake & Flash Hit")]
    [SerializeField] private float hitShakeDuration = 0.25f;
    [SerializeField] private float hitShakeAmount = 9f;
    [SerializeField] private Color portraitFlashColor = new Color(1f, 0.22f, 0.25f, 0.75f);
    [SerializeField] private float portraitFlashDuration = 0.16f;

    [Header("Damage Trail & Layar Hit")]
    [SerializeField] private Image screenHitFlashImage;
    [SerializeField] private float trailDelay = 0.25f;
    [SerializeField] private float trailSpeed = 2.5f;
    [SerializeField] private Color screenFlashColor = new Color(0.90f, 0.10f, 0.18f, 0.35f);
    [SerializeField] private float screenFlashFadeSpeed = 2.5f;

    private float targetFill = 1f;
    private float currentRatio = 1f;
    private float trailTimer;
    private float screenFlashAlpha;
    private Vector2 baseAnchoredPos;
    private Color basePanelColor;
    private bool isLowHp;
    private bool isSubscribed;

    private Coroutine shakeCoroutine;
    private Coroutine portraitFlashCoroutine;
    private Coroutine expressionCoroutine;
    private Coroutine lowHpPulseCoroutine;

    private void Awake()
    {
        if (panelTransform == null)
        {
            panelTransform = GetComponent<RectTransform>();
        }

        if (panelTransform != null)
        {
            baseAnchoredPos = panelTransform.anchoredPosition;
        }

        if (panelBackgroundImage == null)
        {
            panelBackgroundImage = GetComponent<Image>();
        }

        if (panelBackgroundImage != null)
        {
            basePanelColor = panelBackgroundImage.color;
        }

        if (characterNameText == null)
        {
            Transform nameTf = transform.Find("NameText");
            if (nameTf != null)
            {
                characterNameText = nameTf.GetComponent<TMP_Text>();
            }
        }

        if (portraitImage == null)
        {
            Transform portraitTf = transform.Find("PortraitBox/PortraitMask/PortraitImage");
            if (portraitTf == null)
            {
                portraitTf = transform.Find("PortraitBox/PortraitImage");
            }
            if (portraitTf != null)
            {
                portraitImage = portraitTf.GetComponent<Image>();
            }
        }

        if (normalSprite == null && portraitImage != null)
        {
            normalSprite = portraitImage.sprite;
        }

        EnsurePortraitFlashOverlay();
        EnsureScreenHitFlashOverlay();
    }

    private void OnEnable()
    {
        SubscribeToHealth(playerHealth);
    }

    private void Start()
    {
        if (playerHealth == null)
        {
            PlayerHealth found = FindAnyObjectByType<PlayerHealth>();
            SubscribeToHealth(found);
        }

        if (playerHealth != null)
        {
            SyncInitialHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromHealth();
        StopAllEffectCoroutines();
    }

    /// <summary>
    /// Mengganti target karakter yang ditampilkan di Health Bar utama saat pindah sudut pandang.
    /// </summary>
    public void BindCharacter(
        PlayerHealth newHealth,
        string displayName,
        Sprite newNormalSprite,
        Sprite newHurtSprite = null,
        Sprite newLowHpSprite = null)
    {
        StopAllEffectCoroutines();
        UnsubscribeFromHealth();

        if (!string.IsNullOrEmpty(displayName) && characterNameText != null)
        {
            characterNameText.text = displayName;
        }

        if (newNormalSprite != null)
        {
            normalSprite = newNormalSprite;
        }

        hurtSprite = newHurtSprite;
        lowHpSprite = newLowHpSprite;

        SubscribeToHealth(newHealth);

        if (playerHealth != null)
        {
            SyncInitialHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
        else
        {
            ApplyRestingExpression();
        }
    }

    private void SubscribeToHealth(PlayerHealth target)
    {
        if (target == null)
        {
            playerHealth = null;
            isSubscribed = false;
            return;
        }

        if (playerHealth == target && isSubscribed)
        {
            return;
        }

        UnsubscribeFromHealth();
        playerHealth = target;
        playerHealth.OnHealthChanged += HandleHealthChanged;
        isSubscribed = true;
    }

    private void UnsubscribeFromHealth()
    {
        if (playerHealth != null && isSubscribed)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
        }
        isSubscribed = false;
    }

    private void Update()
    {
        if (damageTrailImage != null)
        {
            if (damageTrailImage.fillAmount > targetFill)
            {
                if (trailTimer > 0f)
                {
                    trailTimer -= Time.unscaledDeltaTime;
                }
                else
                {
                    damageTrailImage.fillAmount = Mathf.MoveTowards(
                        damageTrailImage.fillAmount,
                        targetFill,
                        Time.unscaledDeltaTime * trailSpeed
                    );
                }
            }
            else
            {
                damageTrailImage.fillAmount = targetFill;
            }
        }

        if (screenHitFlashImage != null && screenFlashAlpha > 0f)
        {
            screenFlashAlpha = Mathf.MoveTowards(screenFlashAlpha, 0f, Time.unscaledDeltaTime * screenFlashFadeSpeed);
            screenHitFlashImage.color = new Color(screenFlashColor.r, screenFlashColor.g, screenFlashColor.b, screenFlashAlpha);
        }
    }

    private void SyncInitialHealth(float current, float max)
    {
        currentRatio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        targetFill = currentRatio;
        UpdateBarVisuals(current, max);

        if (damageTrailImage != null)
        {
            damageTrailImage.fillAmount = targetFill;
        }

        isLowHp = current > 0f && currentRatio < 0.25f;
        ApplyRestingExpression();
        UpdateLowHpPulseState();
    }

    private void HandleHealthChanged(float current, float max)
    {
        float newRatio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        bool tookDamage = newRatio < targetFill;
        currentRatio = newRatio;
        targetFill = newRatio;
        isLowHp = current > 0f && currentRatio < 0.25f;

        UpdateBarVisuals(current, max);

        if (tookDamage)
        {
            trailTimer = trailDelay;
            TriggerDamageReactions();
        }
        else if (expressionCoroutine == null)
        {
            ApplyRestingExpression();
        }

        UpdateLowHpPulseState();
    }

    private void UpdateBarVisuals(float current, float max)
    {
        if (fillImage != null)
        {
            fillImage.fillAmount = targetFill;

            if (targetFill < 0.25f)
            {
                fillImage.color = criticalColor;
            }
            else if (targetFill <= 0.55f)
            {
                fillImage.color = warningColor;
            }
            else
            {
                fillImage.color = healthyColor;
            }
        }

        if (hpValueText != null)
        {
            int curInt = Mathf.CeilToInt(current);
            int maxInt = Mathf.CeilToInt(max);
            hpValueText.text = $"<size=126%><b>{curInt}</b></size> <size=74%><color=#B8BCC8>/ {maxInt}</color></size>";
        }
    }

    private void TriggerDamageReactions()
    {
        if (panelTransform != null)
        {
            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
            }
            shakeCoroutine = StartCoroutine(ShakePanelCoroutine());
        }

        if (portraitFlashOverlay != null)
        {
            if (portraitFlashCoroutine != null)
            {
                StopCoroutine(portraitFlashCoroutine);
            }
            portraitFlashCoroutine = StartCoroutine(FlashPortraitCoroutine());
        }

        if (portraitImage != null)
        {
            if (expressionCoroutine != null)
            {
                StopCoroutine(expressionCoroutine);
            }
            expressionCoroutine = StartCoroutine(ExpressionSwapCoroutine());
        }

        if (screenHitFlashImage != null)
        {
            screenFlashAlpha = screenFlashColor.a;
            screenHitFlashImage.color = screenFlashColor;
        }
    }

    private IEnumerator ShakePanelCoroutine()
    {
        float elapsed = 0f;
        while (elapsed < hitShakeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = 1f - Mathf.Clamp01(elapsed / hitShakeDuration);
            float offsetX = Random.Range(-1f, 1f) * hitShakeAmount * progress;
            float offsetY = Random.Range(-1f, 1f) * hitShakeAmount * progress;
            panelTransform.anchoredPosition = baseAnchoredPos + new Vector2(offsetX, offsetY);
            yield return null;
        }

        panelTransform.anchoredPosition = baseAnchoredPos;
        shakeCoroutine = null;
    }

    private IEnumerator FlashPortraitCoroutine()
    {
        float halfDuration = portraitFlashDuration * 0.5f;
        float elapsed = 0f;

        portraitFlashOverlay.color = new Color(1f, 1f, 1f, portraitFlashColor.a);
        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);
            portraitFlashOverlay.color = Color.Lerp(
                new Color(1f, 1f, 1f, portraitFlashColor.a),
                portraitFlashColor,
                t
            );
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);
            portraitFlashOverlay.color = new Color(
                portraitFlashColor.r,
                portraitFlashColor.g,
                portraitFlashColor.b,
                Mathf.Lerp(portraitFlashColor.a, 0f, t)
            );
            yield return null;
        }

        portraitFlashOverlay.color = new Color(portraitFlashColor.r, portraitFlashColor.g, portraitFlashColor.b, 0f);
        portraitFlashCoroutine = null;
    }

    private IEnumerator ExpressionSwapCoroutine()
    {
        if (hurtSprite != null)
        {
            portraitImage.sprite = hurtSprite;
        }

        yield return new WaitForSecondsRealtime(hurtExpressionDuration);

        ApplyRestingExpression();
        expressionCoroutine = null;
    }

    private void ApplyRestingExpression()
    {
        if (portraitImage == null)
        {
            return;
        }

        if (isLowHp && lowHpSprite != null)
        {
            portraitImage.sprite = lowHpSprite;
        }
        else if (normalSprite != null)
        {
            portraitImage.sprite = normalSprite;
        }
    }

    private void UpdateLowHpPulseState()
    {
        if (panelBackgroundImage == null)
        {
            return;
        }

        if (isLowHp)
        {
            if (lowHpPulseCoroutine == null)
            {
                lowHpPulseCoroutine = StartCoroutine(LowHpPulseCoroutine());
            }
        }
        else
        {
            if (lowHpPulseCoroutine != null)
            {
                StopCoroutine(lowHpPulseCoroutine);
                lowHpPulseCoroutine = null;
            }
            panelBackgroundImage.color = basePanelColor;
        }
    }

    private IEnumerator LowHpPulseCoroutine()
    {
        while (isLowHp)
        {
            float pulse = (Mathf.Sin(Time.unscaledTime * lowHpPulseSpeed) + 1f) * 0.5f;
            panelBackgroundImage.color = Color.Lerp(basePanelColor, lowHpPulseColor, pulse);
            yield return null;
        }

        panelBackgroundImage.color = basePanelColor;
        lowHpPulseCoroutine = null;
    }

    private void EnsurePortraitFlashOverlay()
    {
        if (portraitFlashOverlay != null || portraitImage == null)
        {
            return;
        }

        Transform overlayParent = portraitImage.transform.parent != null
            ? portraitImage.transform.parent
            : portraitImage.transform;

        GameObject overlayObj = new GameObject("PortraitFlashOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        overlayObj.transform.SetParent(overlayParent, false);
        overlayObj.transform.SetAsLastSibling();

        RectTransform rt = overlayObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        portraitFlashOverlay = overlayObj.GetComponent<Image>();
        portraitFlashOverlay.raycastTarget = false;
        portraitFlashOverlay.color = new Color(portraitFlashColor.r, portraitFlashColor.g, portraitFlashColor.b, 0f);
    }

    private void EnsureScreenHitFlashOverlay()
    {
        if (screenHitFlashImage != null)
        {
            return;
        }

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null)
        {
            return;
        }

        GameObject flashObj = new GameObject("PersonaHitFlash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        flashObj.transform.SetParent(parentCanvas.transform, false);
        flashObj.transform.SetAsFirstSibling();

        RectTransform rt = flashObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        screenHitFlashImage = flashObj.GetComponent<Image>();
        screenHitFlashImage.raycastTarget = false;
        screenHitFlashImage.color = new Color(screenFlashColor.r, screenFlashColor.g, screenFlashColor.b, 0f);
    }

    private void StopAllEffectCoroutines()
    {
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
        }

        if (portraitFlashCoroutine != null)
        {
            StopCoroutine(portraitFlashCoroutine);
            portraitFlashCoroutine = null;
        }

        if (expressionCoroutine != null)
        {
            StopCoroutine(expressionCoroutine);
            expressionCoroutine = null;
        }

        if (lowHpPulseCoroutine != null)
        {
            StopCoroutine(lowHpPulseCoroutine);
            lowHpPulseCoroutine = null;
        }

        if (panelTransform != null)
        {
            panelTransform.anchoredPosition = baseAnchoredPos;
        }

        if (panelBackgroundImage != null)
        {
            panelBackgroundImage.color = basePanelColor;
        }
    }
}
