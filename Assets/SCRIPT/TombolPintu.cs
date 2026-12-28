using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem; // Untuk Unity 6 New Input System

public class TombolPintu : MonoBehaviour
{
    public static event Action<bool> OnAnyDoorToggled;
    [Header("Hubungkan PintuGanda ke sini")]
    public Animator animatorPintu;
    public string namaParameter = "IsOpen";

    [Header("UI Prompt Tombol E")]
    public GameObject uiTombolE;
    public TMP_Text labelTombolE;
    public string teksBuka = "BUKA PINTU";
    public string teksTutup = "TUTUP PINTU";

    [Header("Audio Pintu")]
    [SerializeField] private AudioClip doorSound;
    [SerializeField, Range(0f, 1f)] private float doorVolume = 0.75f;
    [SerializeField] private float toggleCooldown = 0.85f;

    private BoxCollider triggerCollider;
    private AudioSource audioSource;
    private float nextToggleTime;

    private void Awake()
    {
        triggerCollider = GetComponent<BoxCollider>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
        }

        body.isKinematic = true;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeAll;
        if (doorSound != null && doorSound.loadState == AudioDataLoadState.Unloaded)
        {
            doorSound.LoadAudioData();
        }
    }

    private void Start()
    {
        if (uiTombolE != null)
        {
            uiTombolE.SetActive(false);
        }
    }

    private void Update()
    {
        // Kalau pemain ada di dalam area trigger tombol dan menekan huruf E
        bool ePressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.E);
        if (ePressed)
        {
            CobaTekanTombol();
        }
    }

    public void CobaTekanTombol()
    {
        if (CekPemainDiAreaTrigger())
        {
            TekanTombol();
        }
    }

    private bool CekPemainDiAreaTrigger()
    {
        if (triggerCollider == null)
        {
            return false;
        }

        Vector3 worldCenter = transform.TransformPoint(triggerCollider.center);
        Vector3 halfExtents = Vector3.Scale(triggerCollider.size, transform.lossyScale) * 0.5f;
        Collider[] hits = Physics.OverlapBox(worldCenter, halfExtents, transform.rotation, ~0, QueryTriggerInteraction.Collide);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                return true;
            }
        }

        return false;
    }

    public void TekanTombol()
    {
        if (Time.time < nextToggleTime)
        {
            return;
        }

        if (animatorPintu == null)
        {
            Debug.LogError("Animator PintuGanda belum dipasang pada tombol.", this);
            return;
        }

        AnimatorControllerParameter parameterBool = CariParameterBool();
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
        nextToggleTime = Time.time + Mathf.Max(0.1f, toggleCooldown);
        bool statusBaru = !animatorPintu.GetBool(parameterBool.name);
        animatorPintu.SetBool(parameterBool.name, statusBaru);
        if (doorSound != null && audioSource != null)
        {
            audioSource.spatialBlend = 0f;
            audioSource.PlayOneShot(doorSound, doorVolume);
            Debug.Log($"[SFX] Playing doorSound: {doorSound.name}");
        }
        PerbaruiLabelUI(statusBaru);
        OnAnyDoorToggled?.Invoke(statusBaru);
        Debug.Log($"Status pintu diminta: {parameterBool.name} = {statusBaru}", this);
    }

    private AnimatorControllerParameter CariParameterBool()
    {
        if (animatorPintu == null)
        {
            return null;
        }

        foreach (AnimatorControllerParameter parameter in animatorPintu.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool &&
                string.Equals(parameter.name, namaParameter, System.StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        return null;
    }

    private void PerbaruiLabelUI(bool sedangTerbuka)
    {
        if (labelTombolE != null)
        {
            labelTombolE.text = sedangTerbuka ? teksTutup : teksBuka;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            AnimatorControllerParameter parameterBool = CariParameterBool();
            if (parameterBool != null)
            {
                PerbaruiLabelUI(animatorPintu.GetBool(parameterBool.name));
            }

            if (uiTombolE != null)
            {
                uiTombolE.SetActive(true);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (uiTombolE != null)
            {
                uiTombolE.SetActive(false);
            }
        }
    }
}
