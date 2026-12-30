using UnityEngine;

/// <summary>
/// Pembatas transparan khusus pemain (mis. tepi platform sniper Michael):
/// - Secara fisik menahan CharacterController agar pemain tidak bisa keluar / jatuh dari area.
/// - Otomatis tidak terlihat saat Play (MeshRenderer disembunyikan), tetapi tetap tampak garis Gizmo di Scene view.
/// - Tembakan Michael, peluru, Line of Sight musuh, dan teropong Recon Scout otomatis menembus pembatas ini.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PlayerOnlyBarrier : MonoBehaviour
{
    [Header("Pengaturan Visual")]
    [SerializeField] private bool hideMeshOnPlay = true;
    [SerializeField] private Color gizmoColor = new Color(0.98f, 0.80f, 0.08f, 0.28f);

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = false; // Harus solid agar menahan CharacterController Michael
        }

        if (hideMeshOnPlay)
        {
            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.enabled = false;
            }
        }
    }

    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
        {
            return;
        }

        Matrix4x4 prevMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = gizmoColor;
        Gizmos.DrawCube(box.center, box.size);

        Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.9f);
        Gizmos.DrawWireCube(box.center, box.size);

        Gizmos.matrix = prevMatrix;
    }
}
