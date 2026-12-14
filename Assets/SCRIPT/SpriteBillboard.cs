using UnityEngine;

/// <summary>
/// Menjaga sprite 2D tetap menghadap kamera secara horizontal agar tidak hilang saat dilihat dari samping.
/// </summary>
public class SpriteBillboard : MonoBehaviour
{
    [SerializeField] private bool lockVerticalRotation = true;

    private Camera cachedCamera;

    private void LateUpdate()
    {
        if (cachedCamera == null)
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
