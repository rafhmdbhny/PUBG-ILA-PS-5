using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Mengatur alur 6 langkah Tutorial interaktif bergaya Persona di RUANG tutor:
/// 1. Move & Look (WASD + Mouse)
/// 2. Interact Door ([E] pada TombolPintu) -> Waypoint 3D ke TOMBOL Dalam
/// 3. Sniper ADS (Tahan [KLIK KANAN] Scope)
/// 4. Eliminate Guard (Tembak & matikan PenjagaMafia) -> Waypoint 3D ke PenjagaMafia, aktifkan combat guard
/// 5. Switch to Scout (Tekan [1])
/// 6. Recon Scan (Tahan [KLIK KANAN] di mode Scout & pindai Boss Mafia) -> Waypoint 3D ke Mafia Sholawat
/// Mendukung 6 pip indikator step bergaya Persona, pintasan [F2] SKIP, dan perlindungan awal tutorial.
/// </summary>
public class TutorialManager : MonoBehaviour
{
    private const int TotalSteps = 6;

    [Header("Referensi Gameplay")]
    [SerializeField] private Transform michaelTransform;
    [SerializeField] private SniperScope sniperScope;
    [SerializeField] private CharacterSwitchManager switchManager;
    [SerializeField] private EnemyGuardAI tutorialGuard;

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
    [SerializeField] private TMP_Text skipHintText;
    [SerializeField] private Image[] stepPipImages;

    [Header("World-Space Waypoint 3D")]
    [SerializeField] private Transform waypointRoot;
    [SerializeField] private TMP_Text waypointLabelText;
    [SerializeField] private Image waypointArrowImage;
    [SerializeField] private Image waypointBadgeAccentImage;
    [SerializeField] private Transform doorButtonTarget;
    [SerializeField] private Vector3 doorButtonOffset = new Vector3(0f, 0.95f, -1.25f);
    [SerializeField] private Transform guardTarget;
    [SerializeField] private Vector3 guardTargetOffset = new Vector3(0f, 2.85f, 0f);
    [SerializeField] private Transform mafiaTarget;
    [SerializeField] private Vector3 mafiaTargetOffset = new Vector3(0f, 2.85f, 0f);
    [SerializeField] private float waypointBobAmplitude = 0.22f;
    [SerializeField] private float waypointBobSpeed = 3.6f;

    [Header("Zona Portal Mission 1 (Aktif Setelah Tutorial)")]
    [SerializeField] private GameObject mission1PortalZone;
    [SerializeField] private Transform mission1PortalTarget;
    [SerializeField] private Vector3 mission1PortalOffset = new Vector3(0f, 3.8f, 0f);

    [Header("Pengaturan Trigger & Animasi")]
    [SerializeField] private float moveDistanceRequired = 2.5f;
    [SerializeField] private float scopeHoldRequired = 0.35f;
    [SerializeField] private float clearBannerDuration = 4.5f;
    [SerializeField] private AudioClip stepCompleteSound;

    [Header("Warna Persona")]
    [SerializeField] private Color personaCrimson = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private Color personaYellow = new Color(0.98f, 0.80f, 0.08f, 1f);
    [SerializeField] private Color personaGreen = new Color(0.16f, 0.90f, 0.56f, 1f);
    [SerializeField] private Color pipPendingColor = new Color(0.24f, 0.25f, 0.29f, 0.92f);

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
    private EnemyGuardAI mafiaGuard;

    private Vector2 baseAnchoredPos;
    private bool hasBasePos;
    private Coroutine transitionCoroutine;
    private Coroutine waypointBobCoroutine;
    private Transform activeWaypointTarget;
    private Vector3 activeWaypointOffset;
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

        if (waypointBobCoroutine != null)
        {
            StopCoroutine(waypointBobCoroutine);
            waypointBobCoroutine = null;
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

        if (tutorialGuard == null)
        {
            tutorialGuard = FindAnyObjectByType<EnemyGuardAI>();
        }

        if (mafiaGuard == null && mafiaTarget != null)
        {
            mafiaGuard = mafiaTarget.GetComponent<EnemyGuardAI>();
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

        // Lindungi pemain selama Step 1-3 (atau sebelum pintu dibuka)
        if (!doorOpenedFlag)
        {
            if (tutorialGuard != null) tutorialGuard.SetCombatEnabled(false);
            if (mafiaGuard != null) mafiaGuard.SetCombatEnabled(false);
        }

        if (skipHintText != null)
        {
            skipHintText.text = "<color=#FACC15>[F2]</color> SKIP";
        }

        // Sembunyikan zona portal Mission 1 selama Step 1-6 masih berlangsung
        if (mission1PortalZone != null)
        {
            mission1PortalZone.SetActive(false);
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

        // Pintasan [F2] untuk melewati tutorial kapan saja
        bool skipPressed =
            (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame) ||
            Input.GetKeyDown(KeyCode.F2);
        if (skipPressed)
        {
            SkipTutorial();
            return;
        }

        // Animasi berkedip pada pip step yang sedang aktif
        UpdateStepPipVisuals(allCleared: false);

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

            case 2: // Step 3: Sniper ADS [KLIK KANAN]
                stepDone = scopedFlag;
                break;

            case 3: // Step 4: Eliminate Guard
                stepDone = enemyKilledFlag;
                break;

            case 4: // Step 5: Switch ke Scout [1]
                stepDone = switchedToScoutFlag;
                break;

            case 5: // Step 6: Recon Scan Target [KLIK KANAN]
                stepDone = targetScannedFlag;
                break;
        }

        if (stepDone)
        {
            AdvanceStep();
        }
    }

    public void SkipTutorial()
    {
        if (tutorialCompleted)
        {
            return;
        }

        tutorialCompleted = true;
        UnlockGuardCombat();
        SetWaypointTarget(null, Vector3.zero, string.Empty, personaYellow);
        PlayStepSound(isFinal: false);

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
        }
        transitionCoroutine = StartCoroutine(TutorialSkippedCoroutine());
    }

    private void HandleDoorToggled(bool isOpen)
    {
        if (isOpen)
        {
            doorOpenedFlag = true;
            UnlockGuardCombat();
        }
    }

    private void HandleEnemyKilled(EnemyHitData killData)
    {
        enemyKilledFlag = true;

        // Cegah soft-lock Step 6 jika Bos Mafia terlanjur mati sebelum di-scan Scout
        if (mafiaGuard != null && killData.Enemy == mafiaGuard && !targetScannedFlag)
        {
            targetScannedFlag = true;
            Debug.Log("[TUTORIAL] Target Mafia sudah tereliminasi lebih awal; Step 6 ditandai selesai agar tidak soft-lock.");
        }
    }

    private void HandleTargetScanned(ReconTarget target)
    {
        targetScannedFlag = true;
    }

    private void UnlockGuardCombat()
    {
        if (tutorialGuard != null)
        {
            tutorialGuard.SetCombatEnabled(true);
        }
        if (mafiaGuard != null)
        {
            mafiaGuard.SetCombatEnabled(true);
        }
    }

    private void AdvanceStep()
    {
        currentStepIndex++;

        if (currentStepIndex >= TotalSteps)
        {
            tutorialCompleted = true;
            UnlockGuardCombat();
            SetWaypointTarget(null, Vector3.zero, string.Empty, personaGreen);
            PlayStepSound(isFinal: true);
            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }
            transitionCoroutine = StartCoroutine(TutorialClearCoroutine());
            return;
        }

        if (currentStepIndex >= 3)
        {
            UnlockGuardCombat();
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
                hint = "<color=#FACC15>[WASD]</color> JALAN  \u2022  <color=#FACC15>[MOUSE]</color> LIHAT SEKITAR";
                SetWaypointTarget(null, Vector3.zero, string.Empty, personaYellow);
                break;

            case 1:
                title = "OPEN THE DOOR";
                hint = "DEKATI TOMBOL PINTU & TEKAN <color=#FACC15>[E]</color>";
                SetWaypointTarget(doorButtonTarget, doorButtonOffset, "TOMBOL PINTU [E]", personaYellow);
                break;

            case 2:
                title = "SNIPER SCOPE";
                hint = "TAHAN <color=#FACC15>[KLIK KANAN]</color> BIDIK  \u2022  <color=#FACC15>[SCROLL]</color> ZOOM";
                SetWaypointTarget(null, Vector3.zero, string.Empty, personaYellow);
                break;

            case 3:
                title = "ELIMINATE GUARD";
                hint = "<color=#FACC15>[KLIK KIRI]</color> TEMBAK  \u2022  <color=#FACC15>[R]</color> RELOAD\n3-4x HIT BADAN  \u2022  <color=#FACC15>1x HEADSHOT</color>";
                UnlockGuardCombat();
                SetWaypointTarget(guardTarget, guardTargetOffset, "TARGET // PENJAGA", personaCrimson);
                break;

            case 4:
                title = "SWITCH TO SCOUT";
                hint = "TEKAN <color=#FACC15>[1]</color> KE SCOUT  \u2022  BOS MENYAMAR JADI PENJAGA \u2014 CARI & SCAN!\nBATAS WAKTU 30s (BISA DIULANG KAPAN SAJA)";
                SetWaypointTarget(null, Vector3.zero, string.Empty, personaYellow);
                break;

            default:
                title = "RECON SCANNER";
                hint = "TAHAN <color=#FACC15>[KLIK KANAN]</color> SCAN TARGET  \u2022  SUSPICION 100% = KETAHUAN\n<color=#29E68F>HIJAU = PENJAGA</color>  \u2022  <color=#E6192E>MERAH = MAFIA</color>";
                SetWaypointTarget(mafiaTarget, mafiaTargetOffset, "PINDAI // BOSS MAFIA", personaCrimson);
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

        UpdateStepPipVisuals(allCleared: false);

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

    private void UpdateStepPipVisuals(bool allCleared)
    {
        if (stepPipImages == null || stepPipImages.Length == 0)
        {
            return;
        }

        float activeBlink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
        Color activeColor = Color.Lerp(personaYellow, Color.white, activeBlink * 0.65f);

        for (int i = 0; i < stepPipImages.Length; i++)
        {
            Image pip = stepPipImages[i];
            if (pip == null)
            {
                continue;
            }

            if (allCleared)
            {
                pip.color = personaGreen;
                pip.rectTransform.localScale = Vector3.one;
            }
            else if (i < currentStepIndex)
            {
                pip.color = personaCrimson;
                pip.rectTransform.localScale = Vector3.one;
            }
            else if (i == currentStepIndex)
            {
                pip.color = activeColor;
                float s = 1f + activeBlink * 0.14f;
                pip.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                pip.color = pipPendingColor;
                pip.rectTransform.localScale = Vector3.one;
            }
        }
    }

    private void SetWaypointTarget(Transform target, Vector3 offset, string label, Color accentColor)
    {
        activeWaypointTarget = target;
        activeWaypointOffset = offset;

        if (waypointBobCoroutine != null)
        {
            StopCoroutine(waypointBobCoroutine);
            waypointBobCoroutine = null;
        }

        if (waypointRoot == null)
        {
            return;
        }

        if (target == null)
        {
            waypointRoot.gameObject.SetActive(false);
            return;
        }

        if (waypointLabelText != null)
        {
            waypointLabelText.text = label;
        }

        if (waypointArrowImage != null)
        {
            waypointArrowImage.color = accentColor;
        }

        if (waypointBadgeAccentImage != null)
        {
            waypointBadgeAccentImage.color = accentColor;
        }

        waypointRoot.position = target.position + offset;
        waypointRoot.gameObject.SetActive(true);
        waypointBobCoroutine = StartCoroutine(WaypointBobCoroutine());
    }

    private IEnumerator WaypointBobCoroutine()
    {
        float phase = 0f;
        while (waypointRoot != null && activeWaypointTarget != null)
        {
            phase += Time.unscaledDeltaTime * waypointBobSpeed;
            float bobY = Mathf.Sin(phase) * waypointBobAmplitude;
            waypointRoot.position = activeWaypointTarget.position + activeWaypointOffset + new Vector3(0f, bobY, 0f);
            yield return null;
        }

        if (waypointRoot != null)
        {
            waypointRoot.gameObject.SetActive(false);
        }

        waypointBobCoroutine = null;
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
            stepHintText.text = "TEKAN <color=#FACC15>[1]</color> KE MICHAEL & EKSEKUSI MAFIA, LALU MASUK PORTAL!";
        }

        if (skipHintText != null)
        {
            skipHintText.text = "COMPLETE";
            skipHintText.color = personaGreen;
        }

        if (redShadowImage != null) redShadowImage.color = personaYellow;
        if (accentBarImage != null) accentBarImage.color = personaGreen;
        if (stepProgressFill != null)
        {
            stepProgressFill.fillAmount = 1f;
            stepProgressFill.color = personaGreen;
        }

        UpdateStepPipVisuals(allCleared: true);

        yield return StartCoroutine(StepPopCoroutine());
        yield return new WaitForSecondsRealtime(1.8f);

        ActivateMission1PortalObjective();
        yield return StartCoroutine(StepPopCoroutine());

        transitionCoroutine = null;
    }

    private IEnumerator TutorialSkippedCoroutine()
    {
        ActivateMission1PortalObjective();
        yield return StartCoroutine(StepPopCoroutine());
        transitionCoroutine = null;
    }

    private void ActivateMission1PortalObjective()
    {
        if (panelRoot != null)
        {
            panelRoot.gameObject.SetActive(true);
        }

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 1f;
        }

        if (stepCounterText != null)
        {
            stepCounterText.text = "MISSION 01 // READY";
            stepCounterText.color = personaYellow;
        }

        if (stepTitleText != null)
        {
            stepTitleText.text = "I SEE YOU, NOT SEE";
        }

        if (stepHintText != null)
        {
            stepHintText.text = "MENUJU <color=#E6192E>ZONA AURA MERAH</color> DI UJUNG RUANGAN";
        }

        if (skipHintText != null)
        {
            skipHintText.text = "NEXT STAGE";
            skipHintText.color = personaCrimson;
        }

        if (redShadowImage != null) redShadowImage.color = personaCrimson;
        if (accentBarImage != null) accentBarImage.color = personaCrimson;
        if (stepProgressFill != null)
        {
            stepProgressFill.fillAmount = 1f;
            stepProgressFill.color = personaCrimson;
        }

        UpdateStepPipVisuals(allCleared: true);

        if (mission1PortalZone != null)
        {
            mission1PortalZone.SetActive(true);
        }

        Transform portalAnchor = mission1PortalTarget != null
            ? mission1PortalTarget
            : (mission1PortalZone != null ? mission1PortalZone.transform : null);

        if (portalAnchor != null)
        {
            SetWaypointTarget(
                portalAnchor,
                mission1PortalOffset,
                "GO HERE // MISSION 1: I SEE YOU, NOT SEE",
                personaCrimson
            );
        }
    }

    private IEnumerator SlideOutAndHideCoroutine()
    {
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
