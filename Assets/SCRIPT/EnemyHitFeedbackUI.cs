using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur feedback visual saat peluru pemain mengenai musuh:
/// - Hitmarker "X" dinamis tepat di tengah layar (putih untuk Body, merah lebih besar untuk Headshot/Kill)
/// - Floating Damage Number di Screen Space dari titik impact peluru (-30 putih, CRIT -100 kuning/merah miring)
/// - Headshot Kill Hit-Stop singkat (0.04s) + micro camera shake halus berbasis Time.unscaledDeltaTime
/// </summary>
public class EnemyHitFeedbackUI : MonoBehaviour
{
    [Header("Hitmarker Tengah Layar (Anchor 0.5, 0.5)")]
    [SerializeField] private Image hitmarkerImage;
    [SerializeField] private RectTransform hitmarkerRect;
    [SerializeField] private Color bodyHitColor = Color.white;
    [SerializeField] private Color headshotHitColor = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private Color critFlashYellow = new Color(0.98f, 0.80f, 0.08f, 1f);
    [SerializeField] private float bodyHitmarkerDuration = 0.18f;
    [SerializeField] private float criticalHitmarkerDuration = 0.28f;

    [Header("Floating Damage Numbers (Screen Space)")]
    [SerializeField] private RectTransform damagePopupContainer;
    [SerializeField] private TMP_FontAsset popupFontAsset;
    [SerializeField] private float bodyPopupDuration = 0.72f;
    [SerializeField] private float critPopupDuration = 0.95f;
    [SerializeField] private float popupRiseDistance = 72f;

    [Header("Headshot Kill Juice (Hit-Stop & Micro Shake)")]
    [SerializeField] private bool enableHeadshotHitStop = true;
    [SerializeField] private float hitStopDuration = 0.04f;
    [SerializeField] private float hitStopTimeScale = 0.05f;
    [SerializeField] private bool enableMicroCameraShake = true;
    [SerializeField] private float shakeDuration = 0.14f;
    [SerializeField] private float shakeAmplitude = 0.045f;

    [Header("Audio Feedback Hit & Headshot")]
    [SerializeField] private AudioClip bodyHitSound;
    [SerializeField, Range(0f, 1f)] private float bodyHitVolume = 1f;
    [SerializeField] private AudioClip headshotSound;
    [SerializeField, Range(0f, 1f)] private float headshotVolume = 1f;
    [SerializeField] private float hitSoundDelay = 0.055f;

    private Coroutine hitmarkerCoroutine;
    private Coroutine cameraShakeCoroutine;
    private AudioSource sfxAudioSource;
    private int hitStopToken;
    private Transform shakenCameraTransform;
    private Vector3 shakenCameraBaseLocalPos;
    private bool hasShakenCameraBase;

    private void Awake()
    {
        if (hitmarkerImage != null && hitmarkerRect == null)
        {
            hitmarkerRect = hitmarkerImage.GetComponent<RectTransform>();
        }

        if (damagePopupContainer == null)
        {
            damagePopupContainer = GetComponent<RectTransform>();
        }

        sfxAudioSource = GetComponent<AudioSource>();
        if (sfxAudioSource == null)
        {
            sfxAudioSource = gameObject.AddComponent<AudioSource>();
        }
        sfxAudioSource.playOnAwake = false;
        sfxAudioSource.loop = false;
        sfxAudioSource.spatialBlend = 0f;
        sfxAudioSource.priority = 0; // Prioritas audio tertinggi agar tidak pernah terpotong
        sfxAudioSource.volume = 1f;
        sfxAudioSource.ignoreListenerPause = true;

        if (bodyHitSound != null && bodyHitSound.loadState == AudioDataLoadState.Unloaded)
        {
            bodyHitSound.LoadAudioData();
        }
        if (headshotSound != null && headshotSound.loadState == AudioDataLoadState.Unloaded)
        {
            headshotSound.LoadAudioData();
        }

        HideHitmarkerInstant();
    }

    private void OnEnable()
    {
        EnemyGuardAI.OnAnyEnemyHit += HandleEnemyHit;
    }

    private void OnDisable()
    {
        EnemyGuardAI.OnAnyEnemyHit -= HandleEnemyHit;

        // Pastikan timeScale & posisi kamera selalu kembali normal saat nonaktif
        hitStopToken++;
        Time.timeScale = 1f;

        if (cameraShakeCoroutine != null)
        {
            StopCoroutine(cameraShakeCoroutine);
            cameraShakeCoroutine = null;
        }
        RestoreShakenCamera();

        if (hitmarkerCoroutine != null)
        {
            StopCoroutine(hitmarkerCoroutine);
            hitmarkerCoroutine = null;
        }
        HideHitmarkerInstant();
    }

    private void HandleEnemyHit(EnemyHitData hitData)
    {
        bool isCriticalVisual = hitData.IsHeadshot || hitData.IsKill;
        PlayHitSound(hitData.IsHeadshot);
        TriggerHitmarker(hitData.IsHeadshot, hitData.IsKill);
        SpawnDamagePopup(hitData);

        if (hitData.IsHeadshot && hitData.IsKill)
        {
            if (enableHeadshotHitStop)
            {
                StartCoroutine(HitStopCoroutine(hitStopDuration, hitStopTimeScale));
            }

            if (enableMicroCameraShake)
            {
                TriggerMicroCameraShake(1f);
            }
        }
        else if (isCriticalVisual && enableMicroCameraShake)
        {
            TriggerMicroCameraShake(0.55f);
        }
    }

    private void PlayHitSound(bool isHeadshot)
    {
        if (sfxAudioSource == null)
        {
            return;
        }

        AudioClip clip = isHeadshot ? (headshotSound != null ? headshotSound : bodyHitSound) : bodyHitSound;
        float vol = isHeadshot ? headshotVolume : bodyHitVolume;
        if (clip != null)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
            StartCoroutine(PlayHitSoundDelayedCoroutine(clip, vol, isHeadshot));
        }
    }

    private IEnumerator PlayHitSoundDelayedCoroutine(AudioClip clip, float vol, bool isHeadshot)
    {
        if (hitSoundDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(hitSoundDelay);
        }

        if (sfxAudioSource != null && clip != null)
        {
            sfxAudioSource.spatialBlend = 0f;
            sfxAudioSource.volume = 1f;
            sfxAudioSource.PlayOneShot(clip, Mathf.Clamp01(vol));
            Debug.Log($"[SFX] Playing hit sound: {clip.name} (headshot={isHeadshot}, vol={vol})");
        }
    }

    private void TriggerHitmarker(bool isHeadshot, bool isKill)
    {
        if (hitmarkerImage == null || hitmarkerRect == null)
        {
            return;
        }

        if (hitmarkerCoroutine != null)
        {
            StopCoroutine(hitmarkerCoroutine);
        }
        hitmarkerCoroutine = StartCoroutine(HitmarkerCoroutine(isHeadshot, isKill));
    }

    private IEnumerator HitmarkerCoroutine(bool isHeadshot, bool isKill)
    {
        bool isMajor = isHeadshot || isKill;
        float duration = isMajor ? criticalHitmarkerDuration : bodyHitmarkerDuration;
        float peakScale = isHeadshot ? 1.58f : (isKill ? 1.42f : 1.20f);
        float restScale = isMajor ? 1.12f : 0.96f;
        float tiltDeg = isHeadshot ? Random.Range(-10f, 10f) : (isKill ? 6f : 0f);
        Color targetColor = isMajor ? headshotHitColor : bodyHitColor;

        hitmarkerImage.gameObject.SetActive(true);
        hitmarkerRect.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv);

            float scale = Mathf.Lerp(peakScale, restScale, easeOut);
            hitmarkerRect.localScale = new Vector3(scale, scale, 1f);

            // Kilatan kuning singkat di awal khusus Headshot sebelum menjadi merah tajam
            Color c = (isHeadshot && t < 0.25f)
                ? Color.Lerp(critFlashYellow, targetColor, t / 0.25f)
                : targetColor;

            float alpha = t < 0.35f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.35f) / 0.65f);
            hitmarkerImage.color = new Color(c.r, c.g, c.b, alpha);

            yield return null;
        }

        HideHitmarkerInstant();
        hitmarkerCoroutine = null;
    }

    private void SpawnDamagePopup(EnemyHitData hitData)
    {
        if (damagePopupContainer == null)
        {
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 screenPos = cam.WorldToScreenPoint(hitData.HitPoint);
        if (screenPos.z <= 0f)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            damagePopupContainer,
            new Vector2(screenPos.x, screenPos.y),
            null,
            out Vector2 localPoint))
        {
            return;
        }

        GameObject popupObj = new GameObject("DamagePopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(Shadow));
        popupObj.transform.SetParent(damagePopupContainer, false);

        RectTransform rt = popupObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(210f, 84f);

        Vector2 jitter = new Vector2(Random.Range(-18f, 18f), Random.Range(6f, 20f));
        rt.anchoredPosition = localPoint + jitter;
        rt.localRotation = Quaternion.Euler(0f, 0f, hitData.IsHeadshot ? Random.Range(-7f, -3f) : -2f);

        TextMeshProUGUI tmp = popupObj.GetComponent<TextMeshProUGUI>();
        if (popupFontAsset != null)
        {
            tmp.font = popupFontAsset;
        }
        else if (TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
        }

        tmp.raycastTarget = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        int dmgInt = Mathf.RoundToInt(hitData.Damage);
        if (hitData.IsHeadshot)
        {
            tmp.fontSize = 36f;
            tmp.text = $"<size=56%><color=#FACC15>CRIT!</color></size>\n<color=#E6192E>-{dmgInt}</color>";
        }
        else
        {
            tmp.fontSize = 27f;
            tmp.color = Color.white;
            tmp.text = $"-{dmgInt}";
        }

        Shadow shadow = popupObj.GetComponent<Shadow>();
        shadow.effectColor = new Color(0.05f, 0.05f, 0.08f, 0.95f);
        shadow.effectDistance = new Vector2(2.5f, -2.5f);

        StartCoroutine(AnimateDamagePopupCoroutine(popupObj, rt, tmp, hitData.IsHeadshot));
    }

    private IEnumerator AnimateDamagePopupCoroutine(GameObject popupObj, RectTransform rt, TextMeshProUGUI tmp, bool isHeadshot)
    {
        float duration = isHeadshot ? critPopupDuration : bodyPopupDuration;
        float rise = isHeadshot ? popupRiseDistance * 1.22f : popupRiseDistance;
        float driftX = Random.Range(-22f, 22f);
        Vector2 startPos = rt.anchoredPosition;
        Vector2 endPos = startPos + new Vector2(driftX, rise);
        float startScale = isHeadshot ? 1.52f : 1.22f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (popupObj == null)
            {
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv * inv);

            rt.anchoredPosition = Vector2.Lerp(startPos, endPos, easeOut);

            float s = t < 0.2f
                ? Mathf.Lerp(startScale, 1f, t / 0.2f)
                : 1f;
            rt.localScale = new Vector3(s, s, 1f);

            float alpha = t < 0.55f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.55f) / 0.45f);
            tmp.alpha = alpha;

            yield return null;
        }

        if (popupObj != null)
        {
            Destroy(popupObj);
        }
    }

    private IEnumerator HitStopCoroutine(float duration, float slowScale)
    {
        // Jangan menimpa Time.timeScale = 0 jika sedang Pause Menu
        if (Time.timeScale <= 0f)
        {
            yield break;
        }

        int myToken = ++hitStopToken;
        float restoreScale = Time.timeScale;
        Time.timeScale = Mathf.Clamp(slowScale, 0.01f, 1f);
        yield return new WaitForSecondsRealtime(Mathf.Clamp(duration, 0.01f, 0.1f));
        if (myToken == hitStopToken && Time.timeScale > 0f)
        {
            Time.timeScale = restoreScale;
        }
    }

    private void TriggerMicroCameraShake(float intensityMultiplier)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        if (cameraShakeCoroutine != null)
        {
            StopCoroutine(cameraShakeCoroutine);
            RestoreShakenCamera();
        }

        shakenCameraTransform = cam.transform;
        shakenCameraBaseLocalPos = shakenCameraTransform.localPosition;
        hasShakenCameraBase = true;

        cameraShakeCoroutine = StartCoroutine(MicroCameraShakeCoroutine(intensityMultiplier));
    }

    private IEnumerator MicroCameraShakeCoroutine(float intensityMultiplier)
    {
        float elapsed = 0f;
        float amp = shakeAmplitude * intensityMultiplier;

        while (elapsed < shakeDuration && shakenCameraTransform != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = 1f - Mathf.Clamp01(elapsed / Mathf.Max(0.01f, shakeDuration));
            float decay = progress * progress;
            float phase = elapsed * 58f;

            float offsetX = Mathf.Sin(phase * 1.7f) * amp * decay;
            float offsetY = Mathf.Sin(phase * 2.3f) * amp * decay;
            shakenCameraTransform.localPosition = shakenCameraBaseLocalPos + new Vector3(offsetX, offsetY, 0f);

            yield return null;
        }

        RestoreShakenCamera();
        cameraShakeCoroutine = null;
    }

    private void RestoreShakenCamera()
    {
        if (hasShakenCameraBase && shakenCameraTransform != null)
        {
            shakenCameraTransform.localPosition = shakenCameraBaseLocalPos;
        }
        hasShakenCameraBase = false;
    }

    private void HideHitmarkerInstant()
    {
        if (hitmarkerImage != null)
        {
            hitmarkerImage.color = new Color(1f, 1f, 1f, 0f);
            hitmarkerImage.gameObject.SetActive(false);
        }

        if (hitmarkerRect != null)
        {
            hitmarkerRect.localScale = Vector3.one;
            hitmarkerRect.localRotation = Quaternion.identity;
        }
    }
}
