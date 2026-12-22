using UnityEngine;

/// <summary>
/// Menjaga sprite 2D tetap menghadap kamera aktif secara horizontal agar tidak hilang saat dilihat dari samping.
/// Otomatis berhenti memutar objek jika karakter tersebut sedang dikendalikan langsung oleh pemain.
/// </summary>
public class SpriteBillboard : MonoBehaviour
{
    [SerializeField] private bool lockVerticalRotation = true;

    private Camera cachedCamera;
    private MichaelMovement movementController;

    private void Awake()
    {
        movementController = GetComponent<MichaelMovement>();
    }

    private void LateUpdate()
    {
        // Jangan timpa rotasi mouse jika karakter ini sedang aktif dikendalikan pemain
        if (movementController != null && movementController.enabled)
        {
            return;
        }

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = Camera.main;
            if (cachedCamera == null)
            {
                return;
            }
        }

        Vector3 targetForward = cachedCamera.transform.forward;
        if (lockVerticalRotation)
        {
            targetForward.y = 0f;
        }

        if (targetForward.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(targetForward, Vector3.up);
        }
    }
}
