using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Mengatur mekanik Konvoi Bos Mafia pada Mission 1 ("I SEE YOU, NOT SEE"):
/// - 1 Bos Mafia menyamar (Friend.png) + 3-4 Penjaga Pengawal bergerak dalam formasi dari GUDANG 01 -> GUDANG 02.
/// - Berhenti inspeksi 6 detik di bawah JembatanTrussKuning_Atas (kesempatan emas Scout melakukan Recon Scan).
/// - Jika Michael menembak/membunuh penjaga sebelum Bos terungkap -> konvoi panik & mempercepat laju (plus batas salah tembak).
/// - Jika Scout membongkar penyamaran Bos -> Bos berubah ke DoodleMafiaNoir.png dan kabur cepat ke TowerMerah_EscapeBos,
///   sementara pengawal menembaki pemain untuk melindungi Bos.
/// - Menang (MISSION CLEAR): Bos tereliminasi sebelum sampai Gudang 02 / Tower Merah.
/// - Kalah (MISSION FAILED): Bos sampai Gudang 02 atau Tower Merah (atau terlalu banyak salah tembak penjaga).
/// </summary>
public class EscortConvoyManager : MonoBehaviour
{
    [Header("NPC Konvoi (Terpisah dari Michael & Scout)")]
    [SerializeField] private EnemyGuardAI bossAI;
    [SerializeField] private ReconTarget bossRecon;
    [SerializeField] private EnemyGuardAI[] escortGuards;
    [SerializeField] private Vector3[] escortFormationOffsets = new Vector3[]
    {
        new Vector3(2.8f, 0f, 0.35f),
        new Vector3(-0.35f, 0f, 2.35f),
        new Vector3(-0.35f, 0f, -2.35f),
        new Vector3(-2.9f, 0f, 0f)
    };

    [Header("Rute Konvoi (Gudang 01 -> Bawah Truss -> Gudang 02)")]
    [SerializeField] private Transform[] routeWaypoints;
    [SerializeField] private int inspectionWaypointIndex = 2;
    [SerializeField] private float inspectionHoldSeconds = 6f;
    [SerializeField] private float normalWalkSpeed = 1.65f;
    [SerializeField] private float alertWalkSpeed = 2.85f;
    [SerializeField] private float guardFollowSpeedMultiplier = 1.35f;
    [SerializeField] private float bossEscapeSpeed = 3.65f;
    [SerializeField] private int maxWrongGuardKillsBeforeFail = 3;

    [Header("Integrasi Zona Escape Tower Merah")]
    [SerializeField] private BossEscapeZone escapeZone;

    [Header("HUD Bar Progres Konvoi (Atas-Tengah)")]
    [SerializeField] private RectTransform progressTrackRect;
    [SerializeField] private RectTransform progressMarkerRect;
    [SerializeField] private Image progressFillImage;
    [SerializeField] private Image convoyAccentBar;
    [SerializeField] private TMP_Text convoyStatusText;

    [Header("HUD Objective Banner Ringkas (Kiri Atas)")]
    [SerializeField] private RectTransform objectiveRoot;
    [SerializeField] private Image objectiveAccentBar;
    [SerializeField] private Image objectiveFlashOverlay;
    [SerializeField] private TMP_Text objectiveHeaderText;
    [SerializeField] private TMP_Text objectiveBodyText;

    [Header("HUD Overlay Menang (MissionClearOverlay)")]
    [SerializeField] private GameObject victoryOverlayRoot;
    [SerializeField] private CanvasGroup victoryCanvasGroup;
    [SerializeField] private RectTransform victoryCardRect;
    [SerializeField] private Image victoryFlashOverlay;
    [SerializeField] private TMP_Text victoryTagText;
    [SerializeField] private TMP_Text victoryTitleText;
    [SerializeField] private TMP_Text victorySubText;
    [SerializeField] private string nextSceneName = "";
    [SerializeField] private float victoryHoldSeconds = 2.5f;

    [Header("Warna Persona")]
    [SerializeField] private Color personaCrimson = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private Color personaYellow = new Color(0.98f, 0.80f, 0.08f, 1f);
    [SerializeField] private Color personaGreen = new Color(0.16f, 0.90f, 0.56f, 1f);

    private int currentWaypointIndex = 1;
    private bool isInspecting;
    private bool hasCompletedInspection;
    private float inspectionTimer;
    private bool isAlerted;
    private bool isBossRevealed;
    private bool missionEnded;
    private int wrongGuardKills;
    private float totalRouteLength = 1f;
    private float[] cumulativeSegmentDistances;
    private float bossGroundY;
    private float[] guardGroundYs;
    private Vector2 objectiveBasePos;
    private bool hasObjectiveBasePos;
    private Vector2 victoryCardBasePos;
    private bool hasVictoryBasePos;
    private Coroutine alertFlashCoroutine;
    private AudioSource audioSource;
    private AudioClip victoryChordClip;
    private AudioClip alertPingClip;

    private void Awake()
    {
        if (objectiveRoot != null)
        {
            objectiveBasePos = objectiveRoot.anchoredPosition;
            hasObjectiveBasePos = true;
        }

        if (victoryCardRect != null)
        {
            victoryCardBasePos = victoryCardRect.anchoredPosition;
            hasVictoryBasePos = true;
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

        victoryChordClip = BuildVictoryChord();
        alertPingClip = BuildAlertPing();

        if (victoryOverlayRoot != null)
        {
            victoryOverlayRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        EnemyGuardAI.OnAnyEnemyHit += HandleAnyEnemyHit;
        EnemyGuardAI.OnAnyEnemyKilled += HandleAnyEnemyKilled;
        ScoutRecon.OnAnyTargetScanned += HandleAnyTargetScanned;
    }

    private void OnDisable()
    {
        EnemyGuardAI.OnAnyEnemyHit -= HandleAnyEnemyHit;
        EnemyGuardAI.OnAnyEnemyKilled -= HandleAnyEnemyKilled;
        ScoutRecon.OnAnyTargetScanned -= HandleAnyTargetScanned;
    }

    private void Start()
    {
        if (escapeZone == null)
        {
            escapeZone = BossEscapeZone.ActiveZone != null
                ? BossEscapeZone.ActiveZone
                : FindAnyObjectByType<BossEscapeZone>();
        }

        if (bossRecon == null && bossAI != null)
        {
            bossRecon = bossAI.GetComponent<ReconTarget>();
        }

        PrecomputeRouteMetrics();

        // Inisialisasi posisi & kontrol gerak eksternal untuk Bos dan seluruh pengawal
        if (bossAI != null)
        {
            bossGroundY = bossAI.transform.position.y;
            bossAI.SetExternalMovement(true);
            bossAI.SetCombatEnabled(false);
            bossAI.SetEscapeSpeed(bossEscapeSpeed);

            if (routeWaypoints != null && routeWaypoints.Length > 0 && routeWaypoints[0] != null)
            {
                Vector3 wp0 = routeWaypoints[0].position;
                bossAI.transform.position = new Vector3(wp0.x, bossGroundY, wp0.z);
            }
        }

        if (escortGuards != null)
        {
            guardGroundYs = new float[escortGuards.Length];
            for (int i = 0; i < escortGuards.Length; i++)
            {
                EnemyGuardAI g = escortGuards[i];
                if (g == null) continue;

                guardGroundYs[i] = g.transform.position.y;
                g.SetExternalMovement(true);
                g.SetCombatEnabled(false);

                if (bossAI != null)
                {
                    Vector3 offset = GetFormationOffset(i);
                    Vector3 bPos = bossAI.transform.position;
                    g.transform.position = new Vector3(bPos.x + offset.x, guardGroundYs[i], bPos.z + offset.z);
                }
            }
        }

        currentWaypointIndex = (routeWaypoints != null && routeWaypoints.Length > 1) ? 1 : 0;
        SetObjectiveText(
            "MISSION 01 // CONVOY",
            "INFILTRATE // GANTI KE <color=#FACC15>SCOUT [1]</color> & PINDAI KONVOI",
            personaYellow
        );
        UpdateConvoyProgressUI(0f);
    }

    private void Update()
    {
        if (missionEnded)
        {
            return;
        }

        if (escapeZone != null && escapeZone.IsFailed)
        {
            missionEnded = true;
            return;
        }

        if (bossAI == null || bossAI.IsDead)
        {
            return;
        }

        // Cek jaga-jaga jika Bos terungkap tanpa melewati event
        if (!isBossRevealed && bossRecon != null && bossRecon.IsRevealed)
        {
            OnBossExposed();
        }

        if (!isBossRevealed)
        {
            UpdateBossConvoyMarch();
            UpdateEscortFormation(bossAI.transform.position);
            UpdateConvoyProgressUI(ComputeRouteProgress01());
        }
        else
        {
            // Bos sedang kabur cepat ke Tower Merah; pengawal tetap mengejar/melindungi & menembaki pemain
            UpdateEscortFormation(bossAI.transform.position);
            UpdateEscapeProgressUI();
        }
    }

    private void UpdateBossConvoyMarch()
    {
        if (routeWaypoints == null || routeWaypoints.Length == 0)
        {
            return;
        }

        // Jeda inspeksi di bawah jembatan truss kuning (kesempatan emas Scout memindai!)
        if (isInspecting)
        {
            if (isAlerted)
            {
                isInspecting = false;
                hasCompletedInspection = true;
            }
            else
            {
                inspectionTimer -= Time.deltaTime;
                if (convoyStatusText != null)
                {
                    convoyStatusText.text = $"INSPECTION HOLD // {Mathf.Max(0f, inspectionTimer):0.0}s  \u2022  SCAN NOW!";
                    convoyStatusText.color = personaYellow;
                }
                if (inspectionTimer <= 0f)
                {
                    isInspecting = false;
                    hasCompletedInspection = true;
                    currentWaypointIndex++;
                }
                return;
            }
        }

        if (currentWaypointIndex >= routeWaypoints.Length)
        {
            TriggerGudang02Defeat();
            return;
        }

        Transform wp = routeWaypoints[currentWaypointIndex];
        if (wp == null)
        {
            currentWaypointIndex++;
            return;
        }

        Vector3 cur = bossAI.transform.position;
        Vector3 target = new Vector3(wp.position.x, bossGroundY, wp.position.z);
        Vector3 toTarget = target - cur;
        float dist = toTarget.magnitude;
        float speed = isAlerted ? alertWalkSpeed : normalWalkSpeed;

        if (dist <= 0.35f)
        {
            bossAI.transform.position = target;

            if (!hasCompletedInspection && !isAlerted && currentWaypointIndex == inspectionWaypointIndex && inspectionHoldSeconds > 0f)
            {
                isInspecting = true;
                inspectionTimer = inspectionHoldSeconds;
                SetObjectiveText(
                    "INSPECTION STOP!",
                    "KONVOI BERHENTI DI TENGAH // <color=#FACC15>[1] SCOUT + [KLIK KANAN]</color> SCAN!",
                    personaYellow
                );
                TriggerObjectiveFlash(personaYellow);
                return;
            }

            currentWaypointIndex++;
            if (currentWaypointIndex >= routeWaypoints.Length)
            {
                TriggerGudang02Defeat();
            }
            return;
        }

        float step = Mathf.Min(dist, speed * Time.deltaTime);
        bossAI.transform.position = cur + (toTarget / dist) * step;
    }

    private void UpdateEscortFormation(Vector3 anchorPos)
    {
        if (escortGuards == null || escortGuards.Length == 0)
        {
            return;
        }

        float baseSpeed = isBossRevealed
            ? (bossEscapeSpeed * 0.85f)
            : (isAlerted ? alertWalkSpeed : normalWalkSpeed);
        float followSpeed = baseSpeed * guardFollowSpeedMultiplier;

        for (int i = 0; i < escortGuards.Length; i++)
        {
            EnemyGuardAI g = escortGuards[i];
            if (g == null || g.IsDead) continue;

            Vector3 offset = GetFormationOffset(i);
            float gy = (guardGroundYs != null && i < guardGroundYs.Length) ? guardGroundYs[i] : g.transform.position.y;
            Vector3 desired = new Vector3(anchorPos.x + offset.x, gy, anchorPos.z + offset.z);
            Vector3 cur = g.transform.position;
            Vector3 delta = desired - cur;
            float dist = delta.magnitude;
            if (dist > 0.08f)
            {
                float step = Mathf.Min(dist, followSpeed * Time.deltaTime);
                g.transform.position = cur + (delta / dist) * step;
            }
        }
    }

    private void HandleAnyTargetScanned(ReconTarget target)
    {
        if (missionEnded || target == null)
        {
            return;
        }

        if (target == bossRecon || target.IsMafia)
        {
            OnBossExposed();
        }
    }

    private void OnBossExposed()
    {
        if (isBossRevealed || missionEnded)
        {
            return;
        }

        isBossRevealed = true;
        isInspecting = false;
        isAlerted = true;

        // Aktifkan seluruh pengawal tersisa untuk melindungi Bos yang kabur!
        EnableAllGuardCombat();

        if (bossAI != null && !bossAI.IsDead)
        {
            bossAI.SetEscapeSpeed(bossEscapeSpeed);
            if (!bossAI.IsEscaping && escapeZone != null)
            {
                escapeZone.TriggerBossEscape(bossAI);
            }
        }

        SetObjectiveText(
            "TARGET EXPOSED!",
            "<color=#E6192E>EKSEKUSI BOS</color> SEBELUM KABUR KE <color=#FACC15>TOWER MERAH</color>!",
            personaCrimson
        );
        TriggerObjectiveFlash(personaCrimson);
        PlayClip(alertPingClip, 0.85f);
    }

    private void HandleAnyEnemyHit(EnemyHitData hitData)
    {
        if (missionEnded || hitData.Enemy == null)
        {
            return;
        }

        // Jika Michael menembak siapa pun di konvoi sebelum Bos terungkap -> konvoi panik & menembak balik!
        if (!isBossRevealed && !isAlerted && IsConvoyMember(hitData.Enemy))
        {
            TriggerConvoyAlert(fromWrongKill: false);
        }
    }

    private void HandleAnyEnemyKilled(EnemyHitData killData)
    {
        if (missionEnded || killData.Enemy == null)
        {
            return;
        }

        if (killData.Enemy == bossAI)
        {
            TriggerMissionClear();
            return;
        }

        if (!isBossRevealed && IsEscortGuard(killData.Enemy))
        {
            wrongGuardKills++;
            TriggerConvoyAlert(fromWrongKill: true);

            if (maxWrongGuardKillsBeforeFail > 0 && wrongGuardKills >= maxWrongGuardKillsBeforeFail)
            {
                missionEnded = true;
                if (escapeZone != null)
                {
                    escapeZone.TriggerMissionFailedWithReason(
                        "COVER BLOWN",
                        "TERLALU BANYAK SALAH TEMBAK PENGAWAL // GUNAKAN SCOUT [1]"
                    );
                }
            }
        }
    }

    private void TriggerConvoyAlert(bool fromWrongKill)
    {
        isAlerted = true;
        isInspecting = false;
        EnableAllGuardCombat();
        if (bossAI != null && !bossAI.IsDead && !isBossRevealed)
        {
            bossAI.SetCombatEnabled(true);
        }

        string killInfo = (fromWrongKill && maxWrongGuardKillsBeforeFail > 0)
            ? $" ({wrongGuardKills}/{maxWrongGuardKillsBeforeFail})"
            : string.Empty;

        SetObjectiveText(
            $"ALERT!{killInfo}",
            "<color=#E6192E>KONVOI MEMPERCEPAT LAJU!</color> GANTI KE <color=#FACC15>SCOUT [1]</color> & SCAN BOS!",
            personaCrimson
        );
        TriggerObjectiveFlash(personaCrimson);
        PlayClip(alertPingClip, 0.75f);
    }

    private void TriggerGudang02Defeat()
    {
        if (missionEnded)
        {
            return;
        }

        missionEnded = true;
        if (escapeZone != null)
        {
            escapeZone.TriggerMissionFailedWithReason(
                "TARGET ESCAPED",
                "BOS MAFIA MASUK GUDANG 02 // RETRYING"
            );
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private void TriggerMissionClear()
    {
        if (missionEnded)
        {
            return;
        }

        missionEnded = true;
        if (escapeZone != null)
        {
            escapeZone.SetMissionEndedExternal();
        }

        // Hentikan tembakan pengawal sisa saat misi selesai
        if (escortGuards != null)
        {
            for (int i = 0; i < escortGuards.Length; i++)
            {
                if (escortGuards[i] != null)
                {
                    escortGuards[i].SetCombatEnabled(false);
                }
            }
        }

        SetObjectiveText(
            "MISSION 01 CLEAR",
            "<color=#29E68F>BOS MAFIA TERELIMINASI!</color>",
            personaGreen
        );
        StartCoroutine(MissionClearCoroutine());
    }

    private IEnumerator MissionClearCoroutine()
    {
        Time.timeScale = 1f;
        LockPlayerControls();
        PlayClip(victoryChordClip, 0.9f);

        if (victoryOverlayRoot != null)
        {
            if (victoryTagText != null) victoryTagText.text = "MISSION 01 CLEAR";
            if (victoryTitleText != null) victoryTitleText.text = "TARGET ELIMINATED";
            if (victorySubText != null) victorySubText.text = "KONVOI MAFIA BERHASIL DIGAGALKAN // RESTARTING";

            if (!hasVictoryBasePos && victoryCardRect != null)
            {
                victoryCardBasePos = victoryCardRect.anchoredPosition;
                hasVictoryBasePos = true;
            }

            victoryOverlayRoot.SetActive(true);
            victoryOverlayRoot.transform.SetAsLastSibling();

            if (victoryCanvasGroup != null) victoryCanvasGroup.alpha = 0f;
            if (victoryFlashOverlay != null) victoryFlashOverlay.color = new Color(1f, 0.95f, 0.55f, 0.9f);

            Vector2 startPos = victoryCardBasePos + new Vector2(-150f, 0f);
            float introDur = 0.28f;
            float elapsed = 0f;

            while (elapsed < introDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / introDur);
                float inv = 1f - t;
                float easeOut = 1f - (inv * inv * inv);

                if (victoryCanvasGroup != null) victoryCanvasGroup.alpha = t * t;
                if (victoryCardRect != null)
                {
                    victoryCardRect.anchoredPosition = Vector2.LerpUnclamped(startPos, victoryCardBasePos, easeOut);
                    float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.1f;
                    victoryCardRect.localScale = new Vector3(s, s, 1f);
                }
                if (victoryFlashOverlay != null)
                {
                    victoryFlashOverlay.color = new Color(1f, 0.95f, 0.55f, Mathf.Lerp(0.9f, 0f, easeOut));
                }

                yield return null;
            }

            if (victoryCanvasGroup != null) victoryCanvasGroup.alpha = 1f;
            if (victoryCardRect != null)
            {
                victoryCardRect.anchoredPosition = victoryCardBasePos;
                victoryCardRect.localScale = Vector3.one;
            }
            if (victoryFlashOverlay != null) victoryFlashOverlay.color = new Color(1f, 1f, 1f, 0f);
        }

        yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, victoryHoldSeconds));

        if (!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private void UpdateConvoyProgressUI(float progress01)
    {
        float p = Mathf.Clamp01(progress01);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
        Color activeColor = isAlerted
            ? Color.Lerp(personaCrimson, personaYellow, pulse * 0.55f)
            : personaYellow;

        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = p;
            progressFillImage.color = activeColor;
        }

        if (convoyAccentBar != null)
        {
            convoyAccentBar.color = isAlerted ? personaCrimson : personaYellow;
        }

        if (progressMarkerRect != null && progressTrackRect != null)
        {
            float halfW = progressTrackRect.rect.width * 0.5f;
            if (halfW <= 1f) halfW = 180f;
            progressMarkerRect.anchoredPosition = new Vector2(Mathf.Lerp(-halfW, halfW, p), 0f);
        }

        if (convoyStatusText != null && !isInspecting)
        {
            int pct = Mathf.RoundToInt(p * 100f);
            convoyStatusText.text = isAlerted
                ? $"ALERT! CONVOY RUSHING // {pct}%"
                : $"CONVOY EN ROUTE // {pct}%";
            convoyStatusText.color = isAlerted ? personaCrimson : Color.white;
        }
    }

    private void UpdateEscapeProgressUI()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
        Color alertCol = Color.Lerp(personaCrimson, Color.white, pulse * 0.45f);

        float distToTower = (escapeZone != null && bossAI != null)
            ? HorizontalDistance(bossAI.transform.position, escapeZone.transform.position)
            : 25f;
        float progress = Mathf.Clamp01(1f - (distToTower / 62f));

        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = progress;
            progressFillImage.color = alertCol;
        }

        if (convoyAccentBar != null)
        {
            convoyAccentBar.color = personaCrimson;
        }

        if (progressMarkerRect != null && progressTrackRect != null)
        {
            float halfW = progressTrackRect.rect.width * 0.5f;
            if (halfW <= 1f) halfW = 180f;
            progressMarkerRect.anchoredPosition = new Vector2(Mathf.Lerp(-halfW, halfW, progress), 0f);
        }

        if (convoyStatusText != null)
        {
            convoyStatusText.text = $"BOSS ESCAPING -> TOWER MERAH ({distToTower:0}m)";
            convoyStatusText.color = alertCol;
        }
    }

    private void SetObjectiveText(string header, string body, Color accent)
    {
        if (objectiveHeaderText != null)
        {
            objectiveHeaderText.text = header;
            objectiveHeaderText.color = accent;
        }
        if (objectiveBodyText != null)
        {
            objectiveBodyText.text = body;
        }
        if (objectiveAccentBar != null)
        {
            objectiveAccentBar.color = accent;
        }
    }

    private void TriggerObjectiveFlash(Color flashColor)
    {
        if (alertFlashCoroutine != null)
        {
            StopCoroutine(alertFlashCoroutine);
        }
        alertFlashCoroutine = StartCoroutine(ObjectiveFlashCoroutine(flashColor));
    }

    private IEnumerator ObjectiveFlashCoroutine(Color flashColor)
    {
        float dur = 0.24f;
        float elapsed = 0f;
        Vector2 startPos = hasObjectiveBasePos ? objectiveBasePos + new Vector2(28f, 0f) : Vector2.zero;

        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            if (objectiveRoot != null && hasObjectiveBasePos)
            {
                objectiveRoot.anchoredPosition = Vector2.LerpUnclamped(startPos, objectiveBasePos, easeOut);
            }
            if (objectiveFlashOverlay != null)
            {
                objectiveFlashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Lerp(0.75f, 0f, easeOut));
            }
            yield return null;
        }

        if (objectiveRoot != null && hasObjectiveBasePos)
        {
            objectiveRoot.anchoredPosition = objectiveBasePos;
        }
        if (objectiveFlashOverlay != null)
        {
            objectiveFlashOverlay.color = new Color(1f, 1f, 1f, 0f);
        }
        alertFlashCoroutine = null;
    }

    private void EnableAllGuardCombat()
    {
        if (escortGuards == null) return;
        for (int i = 0; i < escortGuards.Length; i++)
        {
            if (escortGuards[i] != null && !escortGuards[i].IsDead)
            {
                escortGuards[i].SetCombatEnabled(true);
            }
        }
    }

    private bool IsEscortGuard(EnemyGuardAI enemy)
    {
        if (escortGuards == null || enemy == null) return false;
        for (int i = 0; i < escortGuards.Length; i++)
        {
            if (escortGuards[i] == enemy) return true;
        }
        return false;
    }

    private bool IsConvoyMember(EnemyGuardAI enemy)
    {
        return enemy == bossAI || IsEscortGuard(enemy);
    }

    private Vector3 GetFormationOffset(int idx)
    {
        if (escortFormationOffsets != null && idx < escortFormationOffsets.Length)
        {
            return escortFormationOffsets[idx];
        }
        float angle = idx * 90f * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(angle) * 2.6f, 0f, Mathf.Sin(angle) * 2.6f);
    }

    private void PrecomputeRouteMetrics()
    {
        if (routeWaypoints == null || routeWaypoints.Length < 2)
        {
            totalRouteLength = 1f;
            cumulativeSegmentDistances = new float[] { 0f };
            return;
        }

        cumulativeSegmentDistances = new float[routeWaypoints.Length];
        cumulativeSegmentDistances[0] = 0f;
        float sum = 0f;

        for (int i = 1; i < routeWaypoints.Length; i++)
        {
            if (routeWaypoints[i - 1] != null && routeWaypoints[i] != null)
            {
                sum += HorizontalDistance(routeWaypoints[i - 1].position, routeWaypoints[i].position);
            }
            cumulativeSegmentDistances[i] = sum;
        }

        totalRouteLength = Mathf.Max(0.1f, sum);
    }

    private float ComputeRouteProgress01()
    {
        if (bossAI == null || routeWaypoints == null || routeWaypoints.Length < 2 || cumulativeSegmentDistances == null)
        {
            return 0f;
        }

        int segIdx = Mathf.Clamp(currentWaypointIndex, 1, routeWaypoints.Length - 1);
        Transform prev = routeWaypoints[segIdx - 1];
        Transform next = routeWaypoints[segIdx];
        if (prev == null || next == null)
        {
            return Mathf.Clamp01((float)segIdx / (routeWaypoints.Length - 1));
        }

        float segLen = Mathf.Max(0.01f, HorizontalDistance(prev.position, next.position));
        float rem = HorizontalDistance(bossAI.transform.position, next.position);
        float along = Mathf.Clamp(segLen - rem, 0f, segLen);
        float totalCovered = cumulativeSegmentDistances[segIdx - 1] + along;
        return Mathf.Clamp01(totalCovered / totalRouteLength);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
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

    private void PlayClip(AudioClip clip, float vol)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, Mathf.Clamp01(vol));
        }
    }

    private static AudioClip BuildVictoryChord()
    {
        const int sampleRate = 22050;
        float duration = 0.7f;
        int length = (int)(sampleRate * duration);
        float[] data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 3.2f);
            // Bright Persona victory major-9th chord (C4 + G4 + B4 + D5 + E5)
            float s = Mathf.Sin(2f * Mathf.PI * 261.63f * t)
                    + Mathf.Sin(2f * Mathf.PI * 392.00f * t) * 0.7f
                    + Mathf.Sin(2f * Mathf.PI * 493.88f * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.45f
                    + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.35f;
            data[i] = s * env * 0.18f;
        }

        AudioClip clip = AudioClip.Create("PersonaMissionClear", length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildAlertPing()
    {
        const int sampleRate = 22050;
        float duration = 0.24f;
        int length = (int)(sampleRate * duration);
        float[] data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = 1f - (t / duration);
            float freq = t < 0.11f ? 780f : 1040f;
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.28f;
        }

        AudioClip clip = AudioClip.Create("PersonaConvoyAlert", length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void OnDrawGizmosSelected()
    {
        if (routeWaypoints == null || routeWaypoints.Length < 2) return;
        Gizmos.color = new Color(0.98f, 0.8f, 0.08f, 0.9f);
        for (int i = 0; i < routeWaypoints.Length; i++)
        {
            if (routeWaypoints[i] == null) continue;
            Gizmos.DrawSphere(routeWaypoints[i].position + Vector3.up * 0.5f, 0.6f);
            if (i + 1 < routeWaypoints.Length && routeWaypoints[i + 1] != null)
            {
                Gizmos.DrawLine(routeWaypoints[i].position + Vector3.up * 0.5f, routeWaypoints[i + 1].position + Vector3.up * 0.5f);
            }
        }
    }
}
