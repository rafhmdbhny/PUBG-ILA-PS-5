using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Zona Tower Merah tempat pelarian Bos Mafia (di samping Rumah Scout pada Mission 1).
/// Jika Bos Mafia yang masih hidup sampai ke zona ini lebih dulu, misi gagal (Target Escaped)
/// dan scene otomatis di-restart/loop dengan transisi sinematik bergaya Persona.
/// Mendukung deteksi ganda (OnTriggerEnter + cek jarak XZ) agar tetap aktif meski musuh tanpa Rigidbody.
/// </summary>
public class BossEscapeZone : MonoBehaviour
{
    public static BossEscapeZone ActiveZone { get; private set; }

    [Header("Target Bos Mafia & Perilaku Kabur")]
    [SerializeField] private EnemyGuardAI mafiaBossTarget;
    [SerializeField] private bool autoDetectMafiaByReconTarget = true;
    [SerializeField] private bool triggerEscapeWhenRevealed = true;
    [SerializeField] private bool escapeImmediatelyOnStart = false;
    [SerializeField] private float escapeRadius = 3.2f;
    [SerializeField] private Transform[] escapeWaypoints;

    [Header("Visual Aura Merah 3D (Animasi Pulse)")]
    [SerializeField] private Transform outerRingTransform;
    [SerializeField] private Transform innerRingTransform;
    [SerializeField] private Transform lightPillarTransform;
    [SerializeField] private Transform beaconTransform;
    [SerializeField] private Light auraPointLight;
    [SerializeField] private float pulseSpeed = 3.8f;
    [SerializeField] private float baseLightIntensity = 18f;
    [SerializeField] private float lightPulseRange = 7f;

    [Header("Overlay Kalah / Mission Failed (HUDCanvas)")]
    [SerializeField] private GameObject failOverlayRoot;
    [SerializeField] private CanvasGroup overlayCanvasGroup;
    [SerializeField] private RectTransform titleCardRect;
    [SerializeField] private Image cardFlashOverlay;
    [SerializeField] private TMP_Text cardTagText;
    [SerializeField] private TMP_Text cardTitleText;
    [SerializeField] private TMP_Text cardSubText;
    [SerializeField] private string failTagLabel = "MISSION FAILED";
    [SerializeField] private string failTitleLabel = "TARGET ESCAPED";
    [SerializeField] private string failSubLabel = "BOS MAFIA LOLOS KE TOWER // RETRYING";
    [SerializeField] private float fadeInDuration = 0.25f;
    [SerializeField] private float cardPopDuration = 0.26f;
    [SerializeField] private float holdBeforeRestart = 2.0f;

    [Header("Audio Kalah")]
    [SerializeField] private AudioClip failSound;
    [SerializeField, Range(0f, 1f)] private float failVolume = 0.9f;

    private bool isFailed;
    private bool hasTriggeredStartEscape;
    private Vector3 outerBaseScale = Vector3.one;
    private Vector3 innerBaseScale = Vector3.one;
    private Vector3 pillarBaseScale = Vector3.one;
    private Vector2 cardBasePos;
    private bool hasCardBasePos;
    private Coroutine auraCoroutine;
    private AudioSource audioSource;
    private AudioClip proceduralFailClip;

    public bool TriggerEscapeWhenRevealed => triggerEscapeWhenRevealed;
    public Transform[] EscapeWaypoints => escapeWaypoints;
    public bool IsFailed => isFailed;

    /// <summary>
    /// Dipanggil oleh EscortConvoyManager saat pemain sudah menang agar trigger kekalahan tidak aktif lagi.
    /// </summary>
    public void SetMissionEndedExternal()
    {
        isFailed = true;
    }

    /// <summary>
    /// Memicu overlay Mission Failed dengan teks alasan khusus (mis. Bos Mafia masuk Gudang 02).
    /// </summary>
    public void TriggerMissionFailedWithReason(string customTitle, string customSubLabel)
    {
        if (isFailed)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(customTitle))
        {
            failTitleLabel = customTitle;
        }
        if (!string.IsNullOrWhiteSpace(customSubLabel))
        {
            failSubLabel = customSubLabel;
        }

        TriggerMissionFailed(mafiaBossTarget);
    }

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

        if (failSound == null)
        {
            proceduralFailClip = BuildPersonaFailChord();
        }
        else if (failSound.loadState == AudioDataLoadState.Unloaded)
        {
            failSound.LoadAudioData();
        }

        if (failOverlayRoot != null)
        {
            failOverlayRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        ActiveZone = this;
        if (auraCoroutine != null)
        {
            StopCoroutine(auraCoroutine);
        }
        auraCoroutine = StartCoroutine(AuraPulseCoroutine());
    }

    private void OnDisable()
    {
        if (ActiveZone == this)
        {
            ActiveZone = null;
        }
        if (auraCoroutine != null)
        {
            StopCoroutine(auraCoroutine);
            auraCoroutine = null;
        }
    }

    private void Start()
    {
        if (escapeImmediatelyOnStart && !hasTriggeredStartEscape)
        {
            hasTriggeredStartEscape = true;
            EnemyGuardAI boss = ResolveMafiaBoss();
            if (boss != null && !boss.IsDead)
            {
                TriggerBossEscape(boss);
            }
        }
    }

    private void Update()
    {
        if (isFailed)
        {
            return;
        }

        // Fallback deteksi jarak horizontal XZ agar tetap jalan walau musuh tidak punya Rigidbody
        float radiusSq = escapeRadius * escapeRadius;
        if (mafiaBossTarget != null && !mafiaBossTarget.IsDead)
        {
            if (IsWithinZoneXZ(mafiaBossTarget.transform.position, radiusSq))
            {
                TriggerMissionFailed(mafiaBossTarget);
                return;
            }
        }

        if (autoDetectMafiaByReconTarget)
        {
            ReconTarget[] targets = FindObjectsByType<ReconTarget>(FindObjectsSortMode.None);
            for (int i = 0; i < targets.Length; i++)
            {
                ReconTarget rt = targets[i];
                if (rt == null || !rt.IsMafia)
                {
                    continue;
                }

                EnemyGuardAI ai = rt.GetComponent<EnemyGuardAI>();
                if (ai != null && ai.IsDead)
                {
                    continue;
                }

                if (IsWithinZoneXZ(rt.transform.position, radiusSq))
                {
                    TriggerMissionFailed(ai);
                    return;
                }
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isFailed || other == null || other.CompareTag("Player"))
        {
            return;
        }

        EnemyGuardAI ai = other.GetComponentInParent<EnemyGuardAI>();
        if (ai == null || ai.IsDead)
        {
            return;
        }

        if (IsMafiaBoss(ai))
        {
            TriggerMissionFailed(ai);
        }
    }

    public void TriggerBossEscape(EnemyGuardAI boss)
    {
        if (boss == null || boss.IsDead || isFailed)
        {
            return;
        }

        boss.StartEscape(transform, escapeWaypoints);
        Debug.Log($"[ESCAPE] {boss.name} kabur menuju {name}!");
    }

    private bool IsMafiaBoss(EnemyGuardAI ai)
    {
        if (ai == null)
        {
            return false;
        }

        if (mafiaBossTarget != null && ai == mafiaBossTarget)
        {
            return true;
        }

        if (autoDetectMafiaByReconTarget)
        {
            ReconTarget rt = ai.GetComponent<ReconTarget>();
            if (rt != null && rt.IsMafia)
            {
                return true;
            }
        }

        return ai.name.ToUpperInvariant().Contains("MAFIA") && !ai.name.ToUpperInvariant().Contains("PENJAGA");
    }

    private EnemyGuardAI ResolveMafiaBoss()
    {
        if (mafiaBossTarget != null)
        {
            return mafiaBossTarget;
        }

        if (autoDetectMafiaByReconTarget)
        {
            ReconTarget[] targets = FindObjectsByType<ReconTarget>(FindObjectsSortMode.None);
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null && targets[i].IsMafia)
                {
                    EnemyGuardAI ai = targets[i].GetComponent<EnemyGuardAI>();
                    if (ai != null)
                    {
                        return ai;
                    }
                }
            }
        }

        return null;
    }

    private bool IsWithinZoneXZ(Vector3 pos, float radiusSq)
    {
        float dx = pos.x - transform.position.x;
        float dz = pos.z - transform.position.z;
        return (dx * dx + dz * dz) <= radiusSq;
    }

    private void TriggerMissionFailed(EnemyGuardAI escapedBoss)
    {
        if (isFailed)
        {
            return;
        }

        isFailed = true;
        Debug.Log($"[MISSION FAILED] Bos Mafia ({(escapedBoss != null ? escapedBoss.name : "Unknown")}) berhasil mencapai Tower Merah!");
        StartCoroutine(MissionFailedCoroutine());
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
                float s = 1f + wave * 0.06f;
                outerRingTransform.localScale = new Vector3(outerBaseScale.x * s, outerBaseScale.y, outerBaseScale.z * s);
            }

            if (innerRingTransform != null)
            {
                float s = 1f - wave * 0.07f;
                innerRingTransform.localScale = new Vector3(innerBaseScale.x * s, innerBaseScale.y, innerBaseScale.z * s);
            }

            if (lightPillarTransform != null)
            {
                float xz = 1f + wave * 0.08f;
                lightPillarTransform.localScale = new Vector3(pillarBaseScale.x * xz, pillarBaseScale.y, pillarBaseScale.z * xz);
            }

            if (beaconTransform != null)
            {
                beaconTransform.Rotate(0f, dt * 110f, 0f, Space.Self);
            }

            if (auraPointLight != null)
            {
                auraPointLight.intensity = baseLightIntensity + (wave01 - 0.5f) * 2f * lightPulseRange;
            }

            yield return null;
        }
    }

    private IEnumerator MissionFailedCoroutine()
    {
        Time.timeScale = 1f;
        LockPlayerControls();
        PlayFailSound();

        if (failOverlayRoot != null)
        {
            if (cardTagText != null) cardTagText.text = failTagLabel;
            if (cardTitleText != null) cardTitleText.text = failTitleLabel;
            if (cardSubText != null) cardSubText.text = failSubLabel;

            if (!hasCardBasePos && titleCardRect != null)
            {
                cardBasePos = titleCardRect.anchoredPosition;
                hasCardBasePos = true;
            }

            failOverlayRoot.SetActive(true);
            failOverlayRoot.transform.SetAsLastSibling();

            if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 0f;
            if (cardFlashOverlay != null) cardFlashOverlay.color = new Color(1f, 0.1f, 0.18f, 0.9f);

            Vector2 cardStartPos = cardBasePos + new Vector2(150f, 0f);
            float introDur = Mathf.Max(fadeInDuration, cardPopDuration);
            float elapsed = 0f;

            while (elapsed < introDur)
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
                    float scalePop = 1f + Mathf.Sin(popT * Mathf.PI) * 0.1f;
                    titleCardRect.localScale = new Vector3(scalePop, scalePop, 1f);
                }

                if (cardFlashOverlay != null)
                {
                    cardFlashOverlay.color = new Color(1f, 0.1f, 0.18f, Mathf.Lerp(0.9f, 0f, easeOut));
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

        yield return new WaitForSecondsRealtime(Mathf.Max(0.4f, holdBeforeRestart));

        string currentScene = SceneManager.GetActiveScene().name;
        SceneManager.LoadScene(currentScene);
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

    private void PlayFailSound()
    {
        if (audioSource == null)
        {
            return;
        }

        AudioClip clip = failSound != null ? failSound : proceduralFailClip;
        if (clip != null)
        {
            audioSource.PlayOneShot(clip, failVolume);
        }
    }

    private static AudioClip BuildPersonaFailChord()
    {
        const int sampleRate = 22050;
        float duration = 0.72f;
        int length = (int)(sampleRate * duration);
        float[] data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 3.6f);
            // Dramatic descending minor/diminished Persona alert sting
            float s1 = Mathf.Sin(2f * Mathf.PI * 196f * t);
            float s2 = Mathf.Sin(2f * Mathf.PI * 233.08f * t) * 0.7f;
            float s3 = Mathf.Sin(2f * Mathf.PI * 277.18f * t) * 0.5f;
            float drop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 65f, Mathf.Clamp01(t / duration)) * t) * 0.45f;
            data[i] = (s1 + s2 + s3 + drop) * env * 0.25f;
        }

        AudioClip clip = AudioClip.Create("PersonaEscapeFail", length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.9f, 0.1f, 0.18f, 0.55f);
        Gizmos.DrawWireSphere(transform.position, escapeRadius);

        if (escapeWaypoints != null && escapeWaypoints.Length > 0)
        {
            Gizmos.color = new Color(0.98f, 0.8f, 0.08f, 0.85f);
            for (int i = 0; i < escapeWaypoints.Length; i++)
            {
                if (escapeWaypoints[i] == null) continue;
                Gizmos.DrawSphere(escapeWaypoints[i].position, 0.55f);
                if (i + 1 < escapeWaypoints.Length && escapeWaypoints[i + 1] != null)
                {
                    Gizmos.DrawLine(escapeWaypoints[i].position, escapeWaypoints[i + 1].position);
                }
            }
            if (escapeWaypoints[escapeWaypoints.Length - 1] != null)
            {
                Gizmos.DrawLine(escapeWaypoints[escapeWaypoints.Length - 1].position, transform.position);
            }
        }
    }
}
