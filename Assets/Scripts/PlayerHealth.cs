using UnityEngine;

/// <summary>
/// Manages player health, damage feedback, fall damage audio, and death notification to GameManager.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Health Settings")]
    public float maxHealth = 100f;
    private float currentHealth;
    private bool isDead;

    public float CurrentHealth => currentHealth;

    void OnEnable()
    {
        GameSettings.OnSettingsChanged += RefreshHealthHud;
    }

    void OnDisable()
    {
        GameSettings.OnSettingsChanged -= RefreshHealthHud;
    }

    void Start()
    {
        ResetHealth();
    }

    public void RefreshHealthHud()
    {
        UIManager.Instance?.UpdateHealth(currentHealth, maxHealth, GameSettings.EffectiveInfiniteLife);
    }

    /// <summary>
    /// Restores player health to maximum and synchronizes the HUD.
    /// </summary>
    public void ResetHealth()
    {
        currentHealth = maxHealth;
        isDead = false;
        UIManager.Instance?.UpdateHealth(currentHealth, maxHealth, GameSettings.EffectiveInfiniteLife);
    }

    /// <summary>
    /// Applies damage from enemy fire or fall impacts and checks for elimination.
    /// </summary>
    public void TakeDamage(float damageAmount, bool isFallDamage = false)
    {
        if (GameSettings.EffectiveInfiniteLife) return;
        if (isDead || damageAmount <= 0f) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        currentHealth = Mathf.Clamp(currentHealth - damageAmount, 0f, maxHealth);
        UIManager.Instance?.UpdateHealth(currentHealth, maxHealth, GameSettings.EffectiveInfiniteLife);
        UIManager.Instance?.TriggerDamageFlash(isFallDamage ? 0.65f : 0.5f);

        if (isFallDamage)
            AudioManager.Instance?.PlayFallDamage();
        else
            AudioManager.Instance?.PlayPlayerHurt();

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;
        GameManager.Instance?.TriggerLose(GameManager.GameOverReason.HealthDepleted);
    }
}
