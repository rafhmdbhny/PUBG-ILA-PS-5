using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur alur 6 langkah Tutorial interaktif bergaya Persona di RUANG tutor:
/// 1. Move & Look (WASD + Mouse)
/// 2. Interact Door ([E] pada TombolPintu)
/// 3. Sniper ADS (Tahan [RMB] Scope)
/// 4. Eliminate Guard (Tembak & matikan PenjagaMafia)
/// 5. Switch to Scout (Tekan [1])
/// 6. Recon Scan (Tahan [RMB] di mode Scout & pindai target hingga 100%)
/// </summary>
public class TutorialManager : MonoBehaviour
{
    private const int TotalSteps = 6;

    [Header("Referensi Gameplay")]
    [SerializeField] private Transform michaelTransform;
    [SerializeField] private SniperScope sniperScope;
    [SerializeField] private CharacterSwitchManager switchManager;

    [Header("Referensi UI Objective Persona")]
    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private Image redShadowImage;
    [SerializeField] private Image accentBarImage;
    [SerializeField] private Image flashOverlayImage;
    [SerializeField] private Image stepProgressFill;
    [SerializeField] private TMP_Text stepCounterText;
    [SerializeField] private TMP_Text stepTitleText;
    [SerializeField] private TMP_Text stepHintText;

    [Header("Pengaturan Trigger & Animasi")]
    [SerializeField] private float moveDistanceRequired = 2.5f;
    [SerializeField] private float scopeHoldRequired = 0.35f;
    [SerializeField] private float clearBannerDuration = 4.5f;
    [SerializeField] private AudioClip stepCompleteSound;

    [Header("Warna Persona")]
    [SerializeField] private Color personaCrimson = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private Color personaYellow = new Color(0.98f, 0.80f, 0.08f, 1f);
    [SerializeField] private Color personaGreen = new Color(0.16f, 0.90f, 0.56f, 1f);

    private int currentStepIndex;
    private bool tutorialCompleted;
    private Vector3 michaelStartPos;
    private float scopeHoldTimer;

    // Flag agar jika pemain menyelesaikan aksi lebih awal, step langsung terdeteksi tanpa nyangkut
    private bool doorOpenedFlag;
    private bool scopedFlag;
    private bool enemyKilledFlag;
    private bool switchedToScoutFlag;
    private bool targetScannedFlag;

    private Vector2 baseAnchoredPos;
    private bool hasBasePos;
    private Coroutine transitionCoroutine;
    private AudioSource uiAudioSource;
    private AudioClip proceduralClickClip;

    private void Awake()
    {
        if (panelRoot == null)
        {
            panelRoot = GetComponent<RectTransform>();
        }

        if (panelCanvasGroup == null)
        {
            panelCanvasGroup = GetComponent<CanvasGroup>();
        }

        if (panelRoot != null)
        {
            baseAnchoredPos = panelRoot.anchoredPosition;
            hasBasePos = true;
        }

        uiAudioSource = GetComponent<AudioSource>();
        if (uiAudioSource == null)
        {
            uiAudioSource = gameObject.AddComponent<AudioSource>();
            uiAudioSource.playOnAwake = false;
            uiAudioSource.spatialBlend = 0f;
            uiAudioSource.volume = 0.35f;
        }

        if (stepCompleteSound == null)
        {
            proceduralClickClip = BuildStepChimeClip();
        }
    }

    private void OnEnable()
    {
        TombolPintu.OnAnyDoorToggled += HandleDoorToggled;
        EnemyGuardAI.OnAnyEnemyKilled += HandleEnemyKilled;
        ScoutRecon.OnAnyTargetScanned += HandleTargetScanned;
    }

    private void OnDisable()
    {
        TombolPintu.OnAnyDoorToggled -= HandleDoorToggled;
        EnemyGuardAI.OnAnyEnemyKilled -= HandleEnemyKilled;
        ScoutRecon.OnAnyTargetScanned -= HandleTargetScanned;

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
    }

    private void Start()
    {
        if (switchManager == null)
        {
            switchManager = FindAnyObjectByType<CharacterSwitchManager>();
        }

        if (sniperScope == null)
        {
            sniperScope = FindAnyObjectByType<SniperScope>();
        }

        if (michaelTransform == null)
        {
            MichaelMovement mm = FindAnyObjectByType<MichaelMovement>();
            if (mm != null)
            {
                michaelTransform = mm.transform;
            }
        }

        if (michaelTransform != null)
        {
            michaelStartPos = michaelTransform.position;
        }

        currentStepIndex = 0;
        tutorialCompleted = false;
        ApplyStepUI(currentStepIndex, playFx: false);
    }

    private void Update()
    {
        if (tutorialCompleted)
        {
            return;
        }

        // Track aksi lintas-step agar progres tidak pernah macet
        if (sniperScope != null && sniperScope.IsScoped)
        {
            scopeHoldTimer += Time.unscaledDeltaTime;
            if (scopeHoldTimer >= scopeHoldRequired)
            {
                scopedFlag = true;
            }
        }

        if (switchManager != null && !switchManager.IsMichaelActive)
        {
            switchedToScoutFlag = true;
        }

        bool stepDone = false;
        switch (currentStepIndex)
        {
            case 0: // Step 1: Move & Look
                if (michaelTransform != null &&
                    Vector3.Distance(michaelTransform.position, michaelStartPos) >= moveDistanceRequired)
                {
                    stepDone = true;
                }
                break;

            case 1: // Step 2: Buka Pintu [E]
                stepDone = doorOpenedFlag;
                break;

            case 2: // Step 3: Sniper ADS [RMB]
                stepDone = scopedFlag;
                break;

            case 3: // Step 4: Eliminate Guard
                stepDone = enemyKilledFlag;
                break;

            case 4: // Step 5: Switch ke Scout [1]
                stepDone = switchedToScoutFlag;
                break;

            case 5: // Step 6: Recon Scan Target [RMB]
                stepDone = targetScannedFlag;
                break;
        }

        if (stepDone)
        {
            AdvanceStep();
        }
    }

    private void HandleDoorToggled(bool isOpen)
    {
        if (isOpen)
        {
            doorOpenedFlag = true;
        }
    }

    private void HandleEnemyKilled(EnemyHitData killData)
    {
        enemyKilledFlag = true;
    }

    private void HandleTargetScanned(ReconTarget target)
    {
        targetScannedFlag = true;
    }

    private void AdvanceStep()
    {
        currentStepIndex++;

        if (currentStepIndex >= TotalSteps)
        {
            tutorialCompleted = true;
            PlayStepSound(isFinal: true);
            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }
            transitionCoroutine = StartCoroutine(TutorialClearCoroutine());
            return;
        }

        PlayStepSound(isFinal: false);
        ApplyStepUI(currentStepIndex, playFx: true);
    }

    private void ApplyStepUI(int index, bool playFx)
    {
        string counter = $"OBJECTIVE {(index + 1):00} / {TotalSteps:00}";
        string title;
        string hint;

        switch (index)
        {
            case 0:
                title = "MOVE & LOOK";
                hint = "[WASD] JALAN  //  [MOUSE] BIDIK";
                break;
            case 1:
                title = "OPEN THE DOOR";
                hint = "DEKATI TOMBOL & TEKAN [E]";
                break;
            case 2:
                title = "SNIPER SCOPE";
                hint = "TAHAN [RMB] BIDIK  //  [SCROLL] ZOOM";
                break;
            case 3:
                title = "ELIMINATE GUARD";
                hint = "[LMB] TEMBAK (HEADSHOT 1 HIT)  //  [R] RELOAD";
                break;
            case 4:
                title = "SWITCH TO SCOUT";
                hint = "TEKAN [1]  //  CEK TIMER 30s DI ATAS MICHAEL";
                break;
            default:
                title = "RECON SCANNER";
                hint = "TAHAN [RMB] & PINDAI PENJAGA / MAFIA";
                break;
        }

        if (stepCounterText != null)
        {
            stepCounterText.text = counter;
            stepCounterText.color = personaCrimson;
        }

        if (stepTitleText != null)
        {
            stepTitleText.text = title;
        }

        if (stepHintText != null)
        {
            stepHintText.text = hint;
        }

        if (redShadowImage != null) redShadowImage.color = personaCrimson;
        if (accentBarImage != null) accentBarImage.color = personaCrimson;

        if (stepProgressFill != null)
        {
            stepProgressFill.fillAmount = (index + 1f) / TotalSteps;
            stepProgressFill.color = personaCrimson;
        }

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 1f;
        }

        if (playFx)
        {
            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }
            transitionCoroutine = StartCoroutine(StepPopCoroutine());
        }
    }

    private IEnumerator StepPopCoroutine()
    {
        if (!hasBasePos && panelRoot != null)
        {
            baseAnchoredPos = panelRoot.anchoredPosition;
            hasBasePos = true;
        }

        float duration = 0.22f;
        float elapsed = 0f;
        Vector2 startPos = baseAnchoredPos + new Vector2(46f, 0f);

        if (flashOverlayImage != null)
        {
            flashOverlayImage.color = new Color(1f, 1f, 1f, 0.85f);
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv * inv);

            if (panelRoot != null)
            {
                panelRoot.anchoredPosition = Vector2.LerpUnclamped(startPos, baseAnchoredPos, easeOut);
                float pop = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                panelRoot.localScale = new Vector3(pop, pop, 1f);
            }

            if (flashOverlayImage != null)
            {
                flashOverlayImage.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.85f, 0f, easeOut));
            }

            yield return null;
        }

        if (panelRoot != null)
        {
            panelRoot.anchoredPosition = baseAnchoredPos;
            panelRoot.localScale = Vector3.one;
        }

        if (flashOverlayImage != null)
        {
            flashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        }

        transitionCoroutine = null;
    }

    private IEnumerator TutorialClearCoroutine()
    {
        if (stepCounterText != null)
        {
            stepCounterText.text = "TUTORIAL CLEAR // 06 / 06";
            stepCounterText.color = personaGreen;
        }

        if (stepTitleText != null)
        {
            stepTitleText.text = "ALL SYSTEMS READY!";
        }

        if (stepHintText != null)
        {
            stepHintText.text = "TEKAN [1] KEMBALI KE MICHAEL & EKSEKUSI MAFIA";
        }

        if (redShadowImage != null) redShadowImage.color = personaYellow;
        if (accentBarImage != null) accentBarImage.color = personaGreen;
        if (stepProgressFill != null)
        {
            stepProgressFill.fillAmount = 1f;
            stepProgressFill.color = personaGreen;
        }

        yield return StartCoroutine(StepPopCoroutine());
        yield return new WaitForSecondsRealtime(clearBannerDuration);

        float fadeDur = 0.35f;
        float elapsed = 0f;
        Vector2 endPos = baseAnchoredPos + new Vector2(60f, 0f);
        while (elapsed < fadeDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDur);
            if (panelRoot != null)
            {
                panelRoot.anchoredPosition = Vector2.Lerp(baseAnchoredPos, endPos, t * t);
            }
            if (panelCanvasGroup != null)
            {
                panelCanvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
            }
            yield return null;
        }

        if (panelRoot != null)
        {
            panelRoot.gameObject.SetActive(false);
        }

        transitionCoroutine = null;
    }

    private void PlayStepSound(bool isFinal)
    {
        if (uiAudioSource == null)
        {
            return;
        }

        AudioClip clip = stepCompleteSound != null ? stepCompleteSound : proceduralClickClip;
        if (clip != null)
        {
            uiAudioSource.pitch = isFinal ? 1.25f : 1.0f;
            uiAudioSource.PlayOneShot(clip);
        }
    }

    private static AudioClip BuildStepChimeClip()
    {
        const int sampleRate = 22050;
        int length = (int)(sampleRate * 0.09f);
        float[] data = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = 1f - ((float)i / length);
            float freq = i < length / 2 ? 880f : 1320f;
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.35f;
        }

        AudioClip clip = AudioClip.Create("PersonaStepChime", length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
