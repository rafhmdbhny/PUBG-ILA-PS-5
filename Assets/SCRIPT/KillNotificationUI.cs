using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menampilkan notifikasi Kill bergaya Persona 3 lapis miring di HUDCanvas:
/// - Body Kill: tag "ELIMINATED" + nama target dengan aksen merah #E6192E
/// - Headshot Kill: tag "HEADSHOT! // ONE SHOT" + aksen merah-kuning #FACC15 + kilatan putih
/// - Counter streak beruntun (x2, x3, ...)
/// - Semua animasi menggunakan Coroutine berbasis Time.unscaledDeltaTime
/// </summary>
public class KillNotificationUI : MonoBehaviour
{
    [Header("Referensi Panel 3 Lapis")]
    [SerializeField] private RectTransform notificationRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image redShadowImage;
    [SerializeField] private Image whiteRimImage;
    [SerializeField] private Image accentBarImage;
    [SerializeField] private Image flashOverlayImage;

    [Header("Tipografi & Streak")]
    [SerializeField] private TMP_Text killTagText;
    [SerializeField] private TMP_Text targetNameText;
    [SerializeField] private GameObject streakBadgeObject;
    [SerializeField] private RectTransform streakBadgeRect;
    [SerializeField] private TMP_Text streakCountText;

    [Header("Warna Persona")]
    [SerializeField] private Color personaCrimson = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private Color personaYellow = new Color(0.98f, 0.80f, 0.08f, 1f);
    [SerializeField] private Color personaWhite = Color.white;

    [Header("Timing Animasi (Unscaled Time)")]
    [SerializeField] private float slideInDuration = 0.18f;
    [SerializeField] private float holdDuration = 1.85f;
    [SerializeField] private float slideOutDuration = 0.24f;
    [SerializeField] private Vector2 slideInOffset = new Vector2(110f, 16f);
    [SerializeField] private Vector2 slideOutOffset = new Vector2(-50f, 18f);
    [SerializeField] private float streakWindowSeconds = 5.5f;

    private Vector2 baseAnchoredPos;
    private bool hasBasePos;
    private int currentStreak;
    private float lastKillUnscaledTime = -999f;
    private Coroutine displayCoroutine;
    private Coroutine flashCoroutine;

    private void Awake()
    {
        if (notificationRoot == null)
        {
            notificationRoot = GetComponent<RectTransform>();
        }

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (notificationRoot != null)
        {
            baseAnchoredPos = notificationRoot.anchoredPosition;
            hasBasePos = true;
        }

        HideInstant();
    }

    private void OnEnable()
    {
        EnemyGuardAI.OnAnyEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        EnemyGuardAI.OnAnyEnemyKilled -= HandleEnemyKilled;
        if (displayCoroutine != null)
        {
            StopCoroutine(displayCoroutine);
            displayCoroutine = null;
        }
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        HideInstant();
    }

    public void ShowKill(string targetName, bool isHeadshot)
    {
        if (Time.unscaledTime - lastKillUnscaledTime <= streakWindowSeconds)
        {
            currentStreak++;
        }
        else
        {
            currentStreak = 1;
        }
        lastKillUnscaledTime = Time.unscaledTime;

        ApplyVisualStyle(targetName, isHeadshot, currentStreak);

        if (displayCoroutine != null)
        {
            StopCoroutine(displayCoroutine);
        }
        displayCoroutine = StartCoroutine(DisplaySequenceCoroutine(isHeadshot));

        if (isHeadshot && flashOverlayImage != null)
        {
            if (flashCoroutine != null)
            {
                StopCoroutine(flashCoroutine);
            }
            flashCoroutine = StartCoroutine(HeadshotFlashCoroutine());
        }
        else if (flashOverlayImage != null)
        {
            flashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        }
    }

    private void HandleEnemyKilled(EnemyHitData killData)
    {
        ShowKill(killData.DisplayName, killData.IsHeadshot);
    }

    private void ApplyVisualStyle(string targetName, bool isHeadshot, int streak)
    {
        string cleanName = string.IsNullOrWhiteSpace(targetName) ? "TARGET" : targetName.ToUpperInvariant();

        if (killTagText != null)
        {
            killTagText.text = isHeadshot ? "HEADSHOT! // ONE SHOT" : "ELIMINATED";
            killTagText.color = isHeadshot ? personaYellow : personaCrimson;
        }

        if (targetNameText != null)
        {
            targetNameText.text = cleanName;
            targetNameText.color = personaWhite;
        }

        if (redShadowImage != null)
        {
            redShadowImage.color = isHeadshot ? personaYellow : personaCrimson;
        }

        if (whiteRimImage != null)
        {
            whiteRimImage.color = isHeadshot ? personaCrimson : personaWhite;
        }

        if (accentBarImage != null)
        {
            accentBarImage.color = isHeadshot ? personaYellow : personaCrimson;
        }

        bool showStreak = streak >= 2;
        if (streakBadgeObject != null)
        {
            streakBadgeObject.SetActive(showStreak);
        }

        if (showStreak && streakCountText != null)
        {
            streakCountText.text = $"x{streak}";
        }
    }

    private IEnumerator DisplaySequenceCoroutine(bool isHeadshot)
    {
        if (!hasBasePos && notificationRoot != null)
        {
            baseAnchoredPos = notificationRoot.anchoredPosition;
            hasBasePos = true;
        }

        Vector2 startPos = baseAnchoredPos + slideInOffset;
        float popPeak = isHeadshot ? 1.16f : 1.08f;

        // 1. Slide-In + Pop Scale cepat
        float elapsed = 0f;
        while (elapsed < slideInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, slideInDuration));
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv * inv);

            if (notificationRoot != null)
            {
                notificationRoot.anchoredPosition = Vector2.LerpUnclamped(startPos, baseAnchoredPos, easeOut);
                float scale = 1f + Mathf.Sin(t * Mathf.PI) * (popPeak - 1f);
                notificationRoot.localScale = new Vector3(scale, scale, 1f);
            }

            if (streakBadgeRect != null && currentStreak >= 2)
            {
                float sPop = 1f + Mathf.Sin(t * Mathf.PI) * 0.25f;
                streakBadgeRect.localScale = new Vector3(sPop, sPop, 1f);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Clamp01(t * 2.2f);
            }

            yield return null;
        }

        if (notificationRoot != null)
        {
            notificationRoot.anchoredPosition = baseAnchoredPos;
            notificationRoot.localScale = Vector3.one;
        }
        if (streakBadgeRect != null)
        {
            streakBadgeRect.localScale = Vector3.one;
        }
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }

        // 2. Hold (unscaled time)
        yield return new WaitForSecondsRealtime(holdDuration);

        // 3. Slide-Out + Fade halus
        Vector2 endPos = baseAnchoredPos + slideOutOffset;
        elapsed = 0f;
        while (elapsed < slideOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, slideOutDuration));
            float easeIn = t * t;

            if (notificationRoot != null)
            {
                notificationRoot.anchoredPosition = Vector2.LerpUnclamped(baseAnchoredPos, endPos, easeIn);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
            }

            yield return null;
        }

        HideInstant();
        displayCoroutine = null;
    }

    private IEnumerator HeadshotFlashCoroutine()
    {
        float duration = 0.22f;
        float elapsed = 0f;
        flashOverlayImage.color = new Color(1f, 1f, 1f, 0.92f);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            flashOverlayImage.color = new Color(1f, 0.96f, 0.85f, Mathf.Lerp(0.92f, 0f, t));
            yield return null;
        }

        flashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        flashCoroutine = null;
    }

    private void HideInstant()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }

        if (notificationRoot != null && hasBasePos)
        {
            notificationRoot.anchoredPosition = baseAnchoredPos;
            notificationRoot.localScale = Vector3.one;
        }

        if (flashOverlayImage != null)
        {
            flashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        }
    }
}
