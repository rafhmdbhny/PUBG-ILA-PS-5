using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class MichaelMovement : MonoBehaviour
{
    [Header("Gerakan")]
    public float walkSpeed = 6f;
    public float sprintSpeed = 10f;
    public float jumpHeight = 1.5f;
    public float gravity = -20f;

    [Header("Kamera")]
    public Transform playerCamera;
    public float mouseSensitivity = 2f;
    public bool hideOwnSpriteOnPlay = true;

    [Header("Audio Langkah Kaki")]
    [SerializeField] private AudioClip walkSound;
    [SerializeField, Range(0f, 1f)] private float walkVolume = 0.45f;
    [SerializeField] private float sprintPitch = 1.25f;

    private CharacterController controller;
    private AudioSource footstepAudioSource;
    private Vector3 velocity;
    private float xRotation = 0f;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }

        if (hideOwnSpriteOnPlay)
        {
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.enabled = false;
            }
        }

        if (walkSound != null)
        {
            if (walkSound.loadState == AudioDataLoadState.Unloaded)
            {
                walkSound.LoadAudioData();
            }
            footstepAudioSource = gameObject.AddComponent<AudioSource>();
            footstepAudioSource.clip = walkSound;
            footstepAudioSource.loop = true;
            footstepAudioSource.playOnAwake = false;
            footstepAudioSource.spatialBlend = 0f;
            footstepAudioSource.volume = walkVolume;
        }

        // Kunci kursor mouse di tengah layar pas main
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable()
    {
        if (footstepAudioSource != null && footstepAudioSource.isPlaying)
        {
            footstepAudioSource.Stop();
        }
    }

    void Update()
    {
        // 1. Nengok pakai Mouse
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -85f, 85f);

        if (playerCamera != null)
        {
            playerCamera.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }
        transform.Rotate(Vector3.up * mouseX);

        // 2. Jalan pakai WASD & Lari pakai Shift
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        bool isSprinting = Input.GetKey(KeyCode.LeftShift);
        float currentSpeed = isSprinting ? sprintSpeed : walkSpeed;
        Vector3 move = transform.right * x + transform.forward * z;
        controller.Move(move * currentSpeed * Time.deltaTime);

        // 3. Lompat pakai Spasi & Gravitasi
        if (controller.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        if (Input.GetKeyDown(KeyCode.Space) && controller.isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);

        // 4. Audio langkah kaki (otomatis mati saat berhenti, lompat, atau pindah karakter)
        UpdateFootstepAudio(move, isSprinting);
    }

    private void UpdateFootstepAudio(Vector3 move, bool isSprinting)
    {
        if (footstepAudioSource == null || walkSound == null)
        {
            return;
        }

        bool isMovingOnGround = controller.isGrounded && move.sqrMagnitude > 0.01f;
        if (isMovingOnGround)
        {
            footstepAudioSource.pitch = isSprinting ? sprintPitch : 1f;
            footstepAudioSource.volume = walkVolume;
            if (!footstepAudioSource.isPlaying)
            {
                footstepAudioSource.Play();
            }
        }
        else if (footstepAudioSource.isPlaying)
        {
            footstepAudioSource.Stop();
        }
    }
}
