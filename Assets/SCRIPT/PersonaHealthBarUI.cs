using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur tampilan Health Bar bergaya Persona (bar utama + delayed damage trail + getar saat kena hit).
/// </summary>
public class PersonaHealthBarUI : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private RectTransform panelTransform;
    [SerializeField] private Image fillImage;
    [SerializeField] private Image damageTrailImage;
    [SerializeField] private TMP_Text hpValueText;
    [SerializeField] private Image hitFlashImage;

    [Header("Warna Bar")]
    [SerializeField] private Color healthyColor = new Color(0.18f, 0.85f, 0.55f, 1f);
    [SerializeField] private Color warningColor = new Color(0.96f, 0.78f, 0.12f, 1f);
    [SerializeField] private Color criticalColor = new Color(0.92f, 0.16f, 0.22f, 1f);

    [Header("Animasi Persona & Efek Hit Merah")]
    [SerializeField] private float trailDelay = 0.25f;
    [SerializeField] private float trailSpeed = 2.5f;
    [SerializeField] private float hitShakeAmount = 8f;
    [SerializeField] private float hitShakeDuration = 0.18f;
    [SerializeField] private Color hitFlashColor = new Color(0.92f, 0.10f, 0.15f, 0.38f);
    [SerializeField] private float hitFlashFadeSpeed = 2.5f;

    private float targetFill = 1f;
    private float trailTimer;
    private float shakeTimer;
    private float hitFlashAlpha;
    private Vector2 baseAnchoredPos;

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

        EnsureHitFlashOverlay();
    }

    private void EnsureHitFlashOverlay()
    {
        if (hitFlashImage != null)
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

        hitFlashImage = flashObj.GetComponent<Image>();
        hitFlashImage.raycastTarget = false;
        hitFlashImage.color = new Color(hitFlashColor.r, hitFlashColor.g, hitFlashColor.b, 0f);
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandleHealthChanged;
        }
    }

    private void Start()
    {
        if (playerHealth == null)
        {
            playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged += HandleHealthChanged;
            }
        }

        if (playerHealth != null)
        {
            HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            if (damageTrailImage != null)
            {
                damageTrailImage.fillAmount = targetFill;
            }
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
        }
    }

    private void Update()
    {
        if (damageTrailImage != null)
        {
            if (damageTrailImage.fillAmount > targetFill)
            {
                if (trailTimer > 0f)
                {
                    trailTimer -= Time.deltaTime;
                }
                else
                {
                    damageTrailImage.fillAmount = Mathf.MoveTowards(
                        damageTrailImage.fillAmount,
                        targetFill,
                        Time.deltaTime * trailSpeed
                    );
                }
            }
            else
            {
                damageTrailImage.fillAmount = targetFill;
            }
        }

        if (shakeTimer > 0f && panelTransform != null)
        {
            shakeTimer -= Time.deltaTime;
            float strength = (shakeTimer / hitShakeDuration) * hitShakeAmount;
            panelTransform.anchoredPosition = baseAnchoredPos + Random.insideUnitCircle * strength;

            if (shakeTimer <= 0f)
            {
                panelTransform.anchoredPosition = baseAnchoredPos;
            }
        }

        if (hitFlashImage != null && hitFlashAlpha > 0f)
        {
            hitFlashAlpha = Mathf.MoveTowards(hitFlashAlpha, 0f, Time.deltaTime * hitFlashFadeSpeed);
            hitFlashImage.color = new Color(hitFlashColor.r, hitFlashColor.g, hitFlashColor.b, hitFlashAlpha);
        }
    }

    private void HandleHealthChanged(float current, float max)
    {
        float newRatio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        bool tookDamage = newRatio < targetFill;
        targetFill = newRatio;

        if (fillImage != null)
        {
            fillImage.fillAmount = targetFill;

            if (targetFill <= 0.25f)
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
            hpValueText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }

        if (tookDamage)
        {
            trailTimer = trailDelay;
            shakeTimer = hitShakeDuration;
            hitFlashAlpha = hitFlashColor.a;
            if (hitFlashImage != null)
            {
                hitFlashImage.color = new Color(hitFlashColor.r, hitFlashColor.g, hitFlashColor.b, hitFlashAlpha);
            }
        }
    }
}
