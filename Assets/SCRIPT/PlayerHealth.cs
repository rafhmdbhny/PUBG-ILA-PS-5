using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menyimpan dan mengelola HP pemain serta memancarkan event saat nilai HP berubah.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Pengaturan Darah")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;

    [Header("Loop / Reset Saat Kalah")]
    [SerializeField] private bool autoResetOnDeath = true;
    [SerializeField] private float autoResetDelay = 1.0f;

    [Header("Tes Cepat (Opsional)")]
    [Tooltip("Jika aktif: F9 untuk tes kena damage, F10 untuk tes heal")]
    [SerializeField] private bool enableDebugKeys = false;

    public event Action<float, float> OnHealthChanged;
    public event Action OnPlayerDied;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public bool IsDead => currentHealth <= 0f;

    private void Awake()
    {
        currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Update()
    {
        if (!enableDebugKeys || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.f9Key.wasPressedThisFrame)
        {
            TakeDamage(20f);
        }
        else if (Keyboard.current.f10Key.wasPressedThisFrame)
        {
            Heal(20f);
        }
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsDead)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (IsDead)
        {
            OnPlayerDied?.Invoke();
            Debug.Log($"{name} kalah (HP = 0)!", this);
            if (autoResetOnDeath)
            {
                Invoke(nameof(ResetHealth), Mathf.Max(0.2f, autoResetDelay));
            }
        }
    }

    public void Heal(float amount)
    {
        if (amount <= 0f || IsDead)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    [ContextMenu("Tes Damage 20")]
    private void DebugTakeDamage() => TakeDamage(20f);

    [ContextMenu("Tes Heal 20")]
    private void DebugHeal() => Heal(20f);
}
