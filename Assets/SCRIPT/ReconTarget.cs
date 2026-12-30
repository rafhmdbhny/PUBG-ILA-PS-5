using System.Collections;
using UnityEngine;

/// <summary>
/// Menandai NPC yang dapat dipindai oleh mode Recon Scout (Penjaga biasa vs Mafia).
/// Mendukung sistem penyamaran: Bos Mafia bisa memakai sprite penjaga biasa saat awal game,
/// lalu otomatis berubah ke sprite asli + memunculkan marker merah saat selesai di-scan Scout.
/// </summary>
public class ReconTarget : MonoBehaviour
{
    [Header("Identitas Target")]
    [SerializeField] private string displayName = "GUARD";
    [SerializeField] private string roleLabel = "PATROL UNIT";
    [SerializeField] private bool isMafia;

    [Header("Pengaturan Pemindaian")]
    [SerializeField] private float scanDuration = 0.85f;
    [SerializeField] private float suspicionMultiplier = 1f;
    [SerializeField] private float focusHeightOffset = 0.2f;

    [Header("Penyamaran Bos Mafia (Reveal Saat Di-scan Scout)")]
    [SerializeField] private bool startDisguised;
    [SerializeField] private Sprite disguisedSprite;
    [SerializeField] private Vector3 disguisedScale = Vector3.one;
    [SerializeField] private Sprite trueSprite;
    [SerializeField] private Vector3 trueScale = new Vector3(0.5720577f, 0.51844287f, 1f);
    [SerializeField] private bool disableCombatOnReveal = true;
    [SerializeField] private SpriteRenderer targetSpriteRenderer;
    [SerializeField] private GameObject revealedMarker;
    [SerializeField] private Color revealFlashWhite = Color.white;
    [SerializeField] private Color revealFlashRed = new Color(0.902f, 0.098f, 0.18f, 1f);
    [SerializeField] private float revealFlashDuration = 0.28f;
    [SerializeField] private AudioClip revealSound;
    [SerializeField, Range(0f, 1f)] private float revealVolume = 0.95f;

    private bool isRevealed;
    private Color baseColor = Color.white;
    private Vector3 baseScale = Vector3.one;
    private Coroutine revealFxCoroutine;
    private AudioSource revealAudioSource;

    public string DisplayName => displayName;
    public string RoleLabel => roleLabel;
    public bool IsMafia => isMafia;
    public bool IsRevealed => isRevealed;
    public float ScanDuration => Mathf.Max(0.2f, scanDuration);
    public float SuspicionMultiplier => Mathf.Max(0.1f, suspicionMultiplier);
    public float FocusHeightOffset => focusHeightOffset;

    private void Awake()
    {
        if (targetSpriteRenderer == null)
        {
            targetSpriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (targetSpriteRenderer != null)
        {
            baseColor = targetSpriteRenderer.color;
        }

        baseScale = transform.localScale;
        revealAudioSource = gameObject.AddComponent<AudioSource>();
        revealAudioSource.playOnAwake = false;
        revealAudioSource.loop = false;
        revealAudioSource.spatialBlend = 0f;
        revealAudioSource.volume = 1f;

        if (revealSound != null && revealSound.loadState == AudioDataLoadState.Unloaded)
        {
            revealSound.LoadAudioData();
        }
    }

    private void Start()
    {
        isRevealed = false;

        if (startDisguised && isMafia && targetSpriteRenderer != null && disguisedSprite != null)
        {
            targetSpriteRenderer.sprite = disguisedSprite;
            ApplyScale(disguisedScale);
        }

        if (revealedMarker != null)
        {
            revealedMarker.SetActive(false);
        }
    }

    /// <summary>
    /// Dipanggil otomatis oleh ScoutRecon saat pemindaian mencapai 100%.
    /// </summary>
    public void Reveal()
    {
        if (isRevealed)
        {
            return;
        }

        isRevealed = true;

        if (!isMafia)
        {
            return;
        }

        // Ganti dari sprite penyamaran ke wujud asli Bos Mafia + kembalikan ukuran asli
        if (targetSpriteRenderer != null && trueSprite != null)
        {
            targetSpriteRenderer.sprite = trueSprite;
            ApplyScale(trueScale);
        }

        // Setelah penyamaran dibongkar Scout, hentikan tembakan tapi tetap biarkan Boss bergerak keliling
        // Jika ada Tower Merah Escape (Mission 1), langsung picu Bos Mafia kabur ke sana!
        EnemyGuardAI guardAI = GetComponent<EnemyGuardAI>();
        if (disableCombatOnReveal && guardAI != null)
        {
            guardAI.DisableCombatPermanently();
        }

        if (BossEscapeZone.ActiveZone != null && BossEscapeZone.ActiveZone.TriggerEscapeWhenRevealed && guardAI != null)
        {
            BossEscapeZone.ActiveZone.TriggerBossEscape(guardAI);
        }

        // Nyalakan penanda merah di atas kepala agar tetap terlihat saat pindah ke Michael
        if (revealedMarker != null)
        {
            revealedMarker.SetActive(true);
        }

        if (revealSound != null && revealAudioSource != null)
        {
            revealAudioSource.PlayOneShot(revealSound, revealVolume);
            Debug.Log($"[SFX] Playing revealSound: {revealSound.name}");
        }

        if (revealFxCoroutine != null)
        {
            StopCoroutine(revealFxCoroutine);
        }
        revealFxCoroutine = StartCoroutine(RevealFlashCoroutine());

        Debug.Log($"[RECON] Penyamaran terbongkar! {name} adalah {displayName} (MAFIA).");
    }

    private void ApplyScale(Vector3 newScale)
    {
        baseScale = newScale;
        EnemyGuardAI guardAI = GetComponent<EnemyGuardAI>();
        if (guardAI != null)
        {
            guardAI.SetBaseScale(newScale);
        }
        else
        {
            transform.localScale = newScale;
        }
    }

    private IEnumerator RevealFlashCoroutine()
    {
        float half = Mathf.Max(0.05f, revealFlashDuration * 0.35f);
        float rest = Mathf.Max(0.05f, revealFlashDuration - half);
        Vector3 popScale = new Vector3(baseScale.x * 1.18f, baseScale.y * 1.18f, baseScale.z);

        // Fase 1: kilatan putih + pop scale
        if (targetSpriteRenderer != null)
        {
            targetSpriteRenderer.color = revealFlashWhite;
        }
        transform.localScale = popScale;
        yield return new WaitForSecondsRealtime(half);

        // Fase 2: flash merah Persona lalu kembali ke warna & skala normal
        float elapsed = 0f;
        while (elapsed < rest)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / rest);
            if (targetSpriteRenderer != null)
            {
                targetSpriteRenderer.color = Color.Lerp(revealFlashRed, baseColor, t);
            }
            transform.localScale = Vector3.Lerp(popScale, baseScale, t);
            yield return null;
        }

        if (targetSpriteRenderer != null)
        {
            targetSpriteRenderer.color = baseColor;
        }
        transform.localScale = baseScale;
        revealFxCoroutine = null;
    }
}
