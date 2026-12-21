using UnityEngine;
using UnityEngine.InputSystem; // Untuk Unity 6 New Input System

public class TombolPintu : MonoBehaviour
{
    [Header("Hubungkan PintuGanda ke sini")]
    public Animator animatorPintu;
    public string namaParameter = "IsOpen";

    private bool pemainDiDekatTombol = false;
    private BoxCollider triggerCollider;

    private void Awake()
    {
        triggerCollider = GetComponent<BoxCollider>();

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
        }

        body.isKinematic = true;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeAll;
    }

    private void Update()
    {
        // Kalau pemain ada di dekat tombol dan menekan huruf E
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            if ( CekPemainDiAreaTrigger())
            {
                TekanTombol();
            }
        }
    }

    private bool CekPemainDiAreaTrigger()
    {
        if (triggerCollider == null)
        {
            pemainDiDekatTombol= false;
            return false;

        }

        Vector3 worldCenter = transform.TransformPoint(triggerCollider.center);
        Vector3 halfExtents = Vector3.Scale(triggerCollider.size, transform.lossyScale) * 0.5f;
        Collider[] hits = Physics.OverlapBox(worldCenter, halfExtents, transform.rotation, ~0, QueryTriggerInteraction.Collide);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                pemainDiDekatTombol = true;
                return true;
            }
        }

        return false;
    }

    public void TekanTombol()
    {
        if (animatorPintu == null)
        {
            Debug.LogError("Animator PintuGanda belum dipasang pada tombol.", this);
            return;
        }

        AnimatorControllerParameter parameterBool = null;
        foreach (AnimatorControllerParameter parameter in animatorPintu.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool &&
                string.Equals(parameter.name, namaParameter, System.StringComparison.OrdinalIgnoreCase))
            {
                parameterBool = parameter;
                break;
            }
        }

        if (parameterBool == null)
        {
            Debug.LogError($"Animator PintuGanda tidak memiliki parameter Bool yang cocok dengan '{namaParameter}'.", this);
            return;
        }

        if (parameterBool.name != namaParameter)
        {
            Debug.LogWarning($"Nama parameter '{namaParameter}' berbeda kapitalisasi; memakai '{parameterBool.name}'.", this);
        }

        // Toggle: kalau tertutup jadi terbuka, kalau terbuka jadi tertutup
        bool statusSekarang = animatorPintu.GetBool(parameterBool.name);
        animatorPintu.SetBool(parameterBool.name, !statusSekarang);
        Debug.Log($"Status pintu diminta: {parameterBool.name} = {!statusSekarang}", this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            pemainDiDekatTombol = true;
            Debug.Log("Tekan E untuk buka/tutup pintu");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            pemainDiDekatTombol = false;
        }
    }
}