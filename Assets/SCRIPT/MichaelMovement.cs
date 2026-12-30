using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class MichaelMovement : MonoBehaviour
{
    [Header("Gerakan")]
    public float walkSpeed = 6f;
    public float sprintSpeed = 10f;
    public float jumpHeight = 1.5f;
    public float gravity = -20f;

    [Header("Jongkok / Crouch (Tahan [Ctrl] atau Toggle [C])")]
    [SerializeField] private bool enableCrouch = true;
    [SerializeField] private float crouchWorldDrop = 1.45f;
    [SerializeField, Range(0.25f, 0.9f)] private float crouchSpeedMultiplier = 0.55f;
    [SerializeField] private float crouchTransitionSpeed = 10f;
    [SerializeField, Range(0.1f, 1f)] private float crouchFootstepVolumeMultiplier = 0.4f;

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

    private bool isCrouching;
    private float standingCamLocalY;
    private float currentCamLocalY;
    private bool hasStandingCamY;
    private float standingControllerHeight;
    private Vector3 standingControllerCenter;

    public bool IsCrouching => isCrouching;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        if (controller != null)
        {
            standingControllerHeight = controller.height;
            standingControllerCenter = controller.center;
        }

        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }

        if (playerCamera != null)
        {
            standingCamLocalY = playerCamera.localPosition.y;
            currentCamLocalY = standingCamLocalY;
            hasStandingCamY = true;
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

        // 2. Jongkok (toggle [C] atau tahan [Left Control])
        UpdateCrouchState();

        // 3. Jalan pakai WASD & Lari pakai Shift (batal lari saat jongkok)
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        bool isSprinting = !isCrouching && Input.GetKey(KeyCode.LeftShift);
        float currentSpeed = isCrouching
            ? walkSpeed * crouchSpeedMultiplier
            : (isSprinting ? sprintSpeed : walkSpeed);
        Vector3 move = transform.right * x + transform.forward * z;
        controller.Move(move * currentSpeed * Time.deltaTime);

        // 4. Lompat pakai Spasi & Gravitasi
        if (controller.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        if (!isCrouching && Input.GetKeyDown(KeyCode.Space) && controller.isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);

        // 5. Audio langkah kaki (pelan saat jongkok, mati saat diam / lompat / pindah karakter)
        UpdateFootstepAudio(move, isSprinting);
    }

    private void UpdateCrouchState()
    {
        if (!enableCrouch)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.C))
        {
            isCrouching = !isCrouching;
        }
        else if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
        {
            isCrouching = true;
        }
        else if (Input.GetKeyUp(KeyCode.LeftControl) || Input.GetKeyUp(KeyCode.RightControl))
        {
            isCrouching = false;
        }

        if (playerCamera != null && hasStandingCamY)
        {
            float scaleY = Mathf.Max(0.05f, transform.localScale.y);
            float localDrop = crouchWorldDrop / scaleY;
            float crouchCamLocalY = Mathf.Max(standingCamLocalY * 0.35f, standingCamLocalY - localDrop);

            // Khusus skala Michael (scaleY >= 0.8), pastikan kamera turun penuh di bawah tembok cover atas
            if (scaleY >= 0.8f)
            {
                crouchCamLocalY = standingCamLocalY - crouchWorldDrop;
            }

            float targetY = isCrouching ? crouchCamLocalY : standingCamLocalY;
            currentCamLocalY = Mathf.Lerp(currentCamLocalY, targetY, Time.deltaTime * crouchTransitionSpeed);

            Vector3 camPos = playerCamera.localPosition;
            camPos.y = currentCamLocalY;
            playerCamera.localPosition = camPos;
        }

        if (controller != null && standingControllerHeight > 0.01f)
        {
            float targetH = isCrouching ? standingControllerHeight * 0.62f : standingControllerHeight;
            controller.height = Mathf.Lerp(controller.height, targetH, Time.deltaTime * crouchTransitionSpeed);

            float deltaH = standingControllerHeight - controller.height;
            Vector3 targetCenter = standingControllerCenter - new Vector3(0f, deltaH * 0.5f, 0f);
            controller.center = targetCenter;
        }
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
            footstepAudioSource.pitch = isCrouching ? 0.82f : (isSprinting ? sprintPitch : 1f);
            footstepAudioSource.volume = isCrouching ? walkVolume * crouchFootstepVolumeMultiplier : walkVolume;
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
