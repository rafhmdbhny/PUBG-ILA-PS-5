using UnityEngine;
using UnityEngine.InputSystem;

public class CharacterSwitchManager : MonoBehaviour
{
    [Header("Referensi Michael")]
    [SerializeField] private MichaelMovement michaelMovement;
    [SerializeField] private GameObject michaelCameraObj;
    [SerializeField] private SniperScope sniperScope;
    [SerializeField] private SniperShoot sniperShoot;
    [SerializeField] private GameObject michaelCrosshairUI;

    [Header("Referensi Scout")]
    [SerializeField] private MichaelMovement scoutMovement;
    [SerializeField] private GameObject scoutCameraObj;

    [Header("2 Lingkaran UI (Seret UI Buatanmu ke Sini)")]
    [SerializeField] private RectTransform lingkaranMichaelUI;
    [SerializeField] private RectTransform lingkaranScoutUI;

    private bool sedangJadiMichael = true;

    private void Start()
    {
        TerapkanKarakter(true);
    }

    private void Update()
    {
        // Tekan TAB untuk pindah sudut pandang Michael <-> Scout
        if (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            // Jangan pindah saat Michael sedang menahan Scope agar kamera tidak nyangkut zoom
            if (sedangJadiMichael && sniperScope != null && sniperScope.IsScoped)
            {
                return;
            }

            TerapkanKarakter(!sedangJadiMichael);
        }
    }

    public void TerapkanKarakter(bool jadiMichael)
    {
        sedangJadiMichael = jadiMichael;

        // 1. Atur Michael
        if (michaelMovement != null) michaelMovement.enabled = jadiMichael;
        if (michaelCameraObj != null) michaelCameraObj.SetActive(jadiMichael);
        if (sniperScope != null) sniperScope.enabled = jadiMichael;
        if (sniperShoot != null) sniperShoot.enabled = jadiMichael;
        if (michaelCrosshairUI != null) michaelCrosshairUI.SetActive(jadiMichael);

        // 2. Atur Scout
        if (scoutMovement != null) scoutMovement.enabled = !jadiMichael;
        if (scoutCameraObj != null) scoutCameraObj.SetActive(!jadiMichael);

        // 3. Animasi skala sederhana untuk 2 lingkaran UI Anda
        if (lingkaranMichaelUI != null)
        {
            lingkaranMichaelUI.localScale = jadiMichael ? Vector3.one * 1.15f : Vector3.one * 0.8f;
        }

        if (lingkaranScoutUI != null)
        {
            lingkaranScoutUI.localScale = !jadiMichael ? Vector3.one * 1.15f : Vector3.one * 0.8f;
        }
    }
}