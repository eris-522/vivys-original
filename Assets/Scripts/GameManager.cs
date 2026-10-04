using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    // Feature: Global static instance for easy access across scripts
    public static GameManager Instance { get; private set; }

    [Header("Round Settings")]
    public float roundDuration = 30f;
    private float timeRemaining;
    private int score = 0;
    private bool isRoundActive = true;

    [Header("UI References")]
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI roundOverText;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        StartNewRound();
    }

    void Update()
    {
        if (isRoundActive)
        {
            timeRemaining -= Time.deltaTime;

            if (timeRemaining <= 0f)
            {
                timeRemaining = 0f;
                EndRound();
            }

            UpdateUI();
        }
    }

    // Functionality: Starts or restarts the timed challenge
    public void StartNewRound()
    {
        score = 0;
        timeRemaining = roundDuration;
        isRoundActive = true;

        if (roundOverText != null)
            roundOverText.gameObject.SetActive(false);

        UpdateUI();
    }

    // Functionality: Freezes scoring when timer expires and displays final summary
    void EndRound()
    {
        isRoundActive = false;

        if (roundOverText != null)
        {
            roundOverText.gameObject.SetActive(true);
            roundOverText.text = $"TIME'S UP!\nFinal Score: {score}\nShoot a target to restart!";
        }
    }

    // Functionality: Called by targets when destroyed; counts score or restarts round if expired
    public void RegisterTargetHit()
    {
        if (!isRoundActive)
        {
            StartNewRound();
            return;
        }

        score++;
        UpdateUI();
    }

    // Functionality: Synchronizes text fields with internal state
    void UpdateUI()
    {
        if (timerText != null)
            timerText.text = $"Time: {Mathf.CeilToInt(timeRemaining)}s";

        if (scoreText != null)
            scoreText.text = $"Hits: {score}";
    }

    public bool IsRoundActive() => isRoundActive;
}