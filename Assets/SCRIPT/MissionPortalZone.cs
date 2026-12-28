using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Zona Aura Merah 3D di ujung Training Room yang muncul setelah Tutorial selesai/di-skip.
/// Mengatur animasi denyut aura & cahaya (unscaledDeltaTime), penguncian input pemain saat masuk,
/// overlay transisi sinematik bergaya Persona, dan pemuatan scene Mission 1 ("I SEE YOU, NOT SEE").
/// </summary>
public class MissionPortalZone : MonoBehaviour
{
    [Header("Tujuan Scene Mission")]
    [SerializeField] private string targetSceneName = "Mission1";
    [SerializeField] private string missionTagLabel = "MISSION 01";
    [SerializeField] private string missionTitleLabel = "I SEE YOU, NOT SEE";
    [SerializeField] private string missionSubLabel = "INFILTRATION PHASE // LOADING";

    [Header("Visual Aura Merah 3D (Animasi Pulse)")]
    [SerializeField] private Transform outerRingTransform;
    [SerializeField] private Transform innerRingTransform;
    [SerializeField] private Transform lightPillarTransform;
    [SerializeField] private Light auraPointLight;
    [SerializeField] private float pulseSpeed = 3.2f;
    [SerializeField] private float baseLightIntensity = 18f;
    [SerializeField] private float lightPulseRange = 6f;

    [Header("Overlay Transisi Sinematik Persona (HUDCanvas)")]
    [SerializeField] private GameObject transitionOverlayRoot;
    [SerializeField] private CanvasGroup overlayCanvasGroup;
    [SerializeField] private RectTransform titleCardRect;
    [SerializeField] private Image cardFlashOverlay;
    [SerializeField] private TMP_Text cardTagText;
    [SerializeField] private TMP_Text cardTitleText;
    [SerializeField] private TMP_Text cardSubText;
    [SerializeField] private float fadeInDuration = 0.28f;
    [SerializeField] private float cardPopDuration = 0.26f;
    [SerializeField] private float holdDuration = 1.08f;

    [Header("Audio Transisi")]
    [SerializeField] private AudioClip transitionSound;
    [SerializeField, Range(0f, 1f)] private float transitionVolume = 0.85f;

    private bool isTransitioning;
    private Vector3 outerBaseScale = Vector3.one;
    private Vector3 innerBaseScale = Vector3.one;
    private Vector3 pillarBaseScale = Vector3.one;
    private Vector2 cardBasePos;
    private bool hasCardBasePos;
    private Coroutine auraAnimCoroutine;
    private AudioSource audioSource;
    private AudioClip proceduralStingClip;

    private void Awake()
    {
        if (outerRingTransform != null) outerBaseScale = outerRingTransform.localScale;
        if (innerRingTransform != null) innerBaseScale = innerRingTransform.localScale;
        if (lightPillarTransform != null) pillarBaseScale = lightPillarTransform.localScale;

        if (titleCardRect != null)
        {
            cardBasePos = titleCardRect.anchoredPosition;
            hasCardBasePos = true;
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.priority = 0;

        if (transitionSound == null)
        {
            proceduralStingClip = BuildPersonaTransitionChord();
        }
        else if (transitionSound.loadState == AudioDataLoadState.Unloaded)
        {
            transitionSound.LoadAudioData();
        }

        if (transitionOverlayRoot != null)
        {
            transitionOverlayRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (auraAnimCoroutine != null)
        {
            StopCoroutine(auraAnimCoroutine);
        }
        auraAnimCoroutine = StartCoroutine(AuraPulseCoroutine());
    }

    private void OnDisable()
    {
        if (auraAnimCoroutine != null)
        {
            StopCoroutine(auraAnimCoroutine);
            auraAnimCoroutine = null;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isTransitioning || other == null)
        {
            return;
        }

        if (!other.CompareTag("Player"))
        {
            return;
        }

        StartCoroutine(TransitionToMissionCoroutine());
    }

    private IEnumerator AuraPulseCoroutine()
    {
        float phase = 0f;
        while (true)
        {
            float dt = Time.unscaledDeltaTime;
            phase += dt * pulseSpeed;
            float wave = Mathf.Sin(phase);
            float wave01 = 0.5f + 0.5f * wave;

            if (outerRingTransform != null)
            {
                float s = 1f + wave * 0.055f;
                outerRingTransform.localScale = new Vector3(outerBaseScale.x * s, outerBaseScale.y, outerBaseScale.z * s);
                outerRingTransform.Rotate(0f, dt * 28f, 0f, Space.Self);
            }

            if (innerRingTransform != null)
            {
                float s = 1f - wave * 0.065f;
                innerRingTransform.localScale = new Vector3(innerBaseScale.x * s, innerBaseScale.y, innerBaseScale.z * s);
                innerRingTransform.Rotate(0f, -dt * 45f, 0f, Space.Self);
            }

            if (lightPillarTransform != null)
            {
                float xz = 1f + wave * 0.07f;
                lightPillarTransform.localScale = new Vector3(pillarBaseScale.x * xz, pillarBaseScale.y, pillarBaseScale.z * xz);
            }

            if (auraPointLight != null)
            {
                auraPointLight.intensity = baseLightIntensity + (wave01 - 0.5f) * 2f * lightPulseRange;
            }

            yield return null;
        }
    }

    private IEnumerator TransitionToMissionCoroutine()
    {
        isTransitioning = true;
        Time.timeScale = 1f;

        LockPlayerControls();
        PlayTransitionSound();

        if (transitionOverlayRoot != null)
        {
            if (cardTagText != null) cardTagText.text = missionTagLabel;
            if (cardTitleText != null) cardTitleText.text = missionTitleLabel;
            if (cardSubText != null) cardSubText.text = missionSubLabel;

            if (!hasCardBasePos && titleCardRect != null)
            {
                cardBasePos = titleCardRect.anchoredPosition;
                hasCardBasePos = true;
            }

            transitionOverlayRoot.SetActive(true);
            transitionOverlayRoot.transform.SetAsLastSibling();

            if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;
            if (cardFlashOverlay != null) cardFlashOverlay.color = new Color(1f, 1f, 1f, 0.9f);

            // 1. Layar gelap menutup + slide-in judul Persona
            Vector2 cardStartPos = cardBasePos + new Vector2(-140f, 0f);
            float totalIntro = Mathf.Max(fadeInDuration, cardPopDuration);
            float elapsed = 0f;

            while (elapsed < totalIntro)
            {
                elapsed += Time.unscaledDeltaTime;

                float fadeT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInDuration));
                if (overlayCanvasGroup != null)
                {
                    overlayCanvasGroup.alpha = fadeT * fadeT;
                }

                float popT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, cardPopDuration));
                float inv = 1f - popT;
                float easeOut = 1f - (inv * inv * inv);

                if (titleCardRect != null)
                {
                    titleCardRect.anchoredPosition = Vector2.LerpUnclamped(cardStartPos, cardBasePos, easeOut);
                    float scalePop = 1f + Mathf.Sin(popT * Mathf.PI) * 0.09f;
                    titleCardRect.localScale = new Vector3(scalePop, scalePop, 1f);
                }

                if (cardFlashOverlay != null)
                {
                    cardFlashOverlay.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.9f, 0f, easeOut));
                }

                yield return null;
            }

            if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 1f;
            if (titleCardRect != null)
            {
                titleCardRect.anchoredPosition = cardBasePos;
                titleCardRect.localScale = Vector3.one;
            }
            if (cardFlashOverlay != null) cardFlashOverlay.color = new Color(1f, 1f, 1f, 0f);
        }

        // 2. Tahan kartu judul sinematik sebelum pindah scene (~1.6s total)
        yield return new WaitForSecondsRealtime(Mathf.Max(0.2f, holdDuration));

        if (!string.IsNullOrEmpty(targetSceneName) && Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            Debug.Log($"[PORTAL] Memuat scene '{targetSceneName}' ({missionTitleLabel})...");
            SceneManager.LoadScene(targetSceneName);
        }
        else
        {
            Debug.LogWarning($"[PORTAL] Scene '{targetSceneName}' belum terdaftar di Build Settings! Pastikan sudah ditambahkan di File > Build Profiles.", this);
            isTransitioning = false;
        }
    }

    private void LockPlayerControls()
    {
        CharacterSwitchManager switchMgr = FindAnyObjectByType<CharacterSwitchManager>();
        if (switchMgr != null) switchMgr.enabled = false;

        MichaelMovement[] movements = FindObjectsByType<MichaelMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < movements.Length; i++)
        {
            if (movements[i] != null) movements[i].enabled = false;
        }

        SniperShoot[] shooters = FindObjectsByType<SniperShoot>(FindObjectsSortMode.None);
        for (int i = 0; i < shooters.Length; i++)
        {
            if (shooters[i] != null) shooters[i].enabled = false;
        }

        SniperScope[] scopes = FindObjectsByType<SniperScope>(FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
            {
                scopes[i].ForceExitScope();
                scopes[i].enabled = false;
            }
        }

        ScoutRecon[] recons = FindObjectsByType<ScoutRecon>(FindObjectsSortMode.None);
        for (int i = 0; i < recons.Length; i++)
        {
            if (recons[i] != null)
            {
                recons[i].ForceExitRecon();
                recons[i].enabled = false;
            }
        }
    }

    private void PlayTransitionSound()
    {
        if (audioSource == null)
        {
            return;
        }

        AudioClip clip = transitionSound != null ? transitionSound : proceduralStingClip;
        if (clip != null)
        {
            audioSource.PlayOneShot(clip, transitionVolume);
        }
    }

    private static AudioClip BuildPersonaTransitionChord()
    {
        const int sampleRate = 22050;
        float duration = 0.55f;
        int length = (int)(sampleRate * duration);
        float[] data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 4.5f);
            // Stylish minor-9th Persona synth sting (A3 + E4 + C5 + B5)
            float s1 = Mathf.Sin(2f * Mathf.PI * 220f * t);
            float s2 = Mathf.Sin(2f * Mathf.PI * 329.63f * t) * 0.7f;
            float s3 = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.5f;
            float s4 = Mathf.Sin(2f * Mathf.PI * 987.77f * t) * 0.25f * Mathf.Exp(-t * 8f);
            data[i] = (s1 + s2 + s3 + s4) * env * 0.24f;
        }

        AudioClip clip = AudioClip.Create("PersonaMissionTransition", length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
