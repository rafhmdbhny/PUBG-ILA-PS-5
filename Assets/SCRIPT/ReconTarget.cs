using UnityEngine;

/// <summary>
/// Menandai NPC yang dapat dipindai oleh mode Recon Scout (Penjaga biasa vs Mafia).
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

    public string DisplayName => displayName;
    public string RoleLabel => roleLabel;
    public bool IsMafia => isMafia;
    public float ScanDuration => Mathf.Max(0.2f, scanDuration);
    public float SuspicionMultiplier => Mathf.Max(0.1f, suspicionMultiplier);
    public float FocusHeightOffset => focusHeightOffset;
}
