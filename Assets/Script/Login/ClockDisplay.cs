using System;
using System.Globalization;
using TMPro;
using UnityEngine;

public sealed class ClockDisplay : MonoBehaviour
{
    [Header("Clock Settings")]
    [SerializeField] private int startingHour = 9;
    [SerializeField] private int startingMinute = 27;

    [Tooltip("Real-world seconds for 1 in-game minute.")]
    [SerializeField] private float secondsPerGameMinute = 3f;

    [Header("UI")]
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text dateText;

    private float minuteTimer;
    private int currentHour;
    private int currentMinute;

    private void Awake()
    {
        if (timeText == null || dateText == null)
        {
            Debug.LogError(
                "Assign both the time and date TMP text fields in the Inspector.",
                this
            );

            enabled = false;
            return;
        }

        currentHour = Mathf.Clamp(startingHour, 0, 23);
        currentMinute = Mathf.Clamp(startingMinute, 0, 59);

        UpdateClockDisplay();
    }

    private void Update()
    {
        minuteTimer += Time.deltaTime;

        if (minuteTimer >= secondsPerGameMinute)
        {
            minuteTimer -= secondsPerGameMinute;

            AdvanceOneMinute();
            UpdateClockDisplay();
        }
    }

    private void AdvanceOneMinute()
    {
        currentMinute++;

        if (currentMinute >= 60)
        {
            currentMinute = 0;
            currentHour++;

            if (currentHour >= 24)
            {
                currentHour = 0;
            }
        }
    }

    private void UpdateClockDisplay()
    {
        DateTime gameTime = new DateTime(
            2026,
            10,
            2,
            currentHour,
            currentMinute,
            0
        );

        timeText.text = gameTime.ToString(
            "HH:mm",
            CultureInfo.InvariantCulture
        );

        dateText.text = gameTime.ToString(
            "dddd, d MMMM yyyy",
            CultureInfo.InvariantCulture
        );
    }
}