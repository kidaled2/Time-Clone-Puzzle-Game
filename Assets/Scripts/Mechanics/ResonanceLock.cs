using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class ResonanceLock : MonoBehaviour
{
    [Serializable]
    private struct Chord
    {
        public string label;
        public PressurePlate[] plates;
    }

    private static readonly List<ResonanceLock> ActiveLocks = new List<ResonanceLock>(2);
    private static readonly string[] CountWords = { "zero", "one", "two", "three", "four", "five", "six" };

    [SerializeField] private Chord[] sequence;
    [SerializeField] private SlidingDoor gate;
    [SerializeField] private TMP_Text score;

    public int CompletedChords { get; private set; }
    private int displayedCount = -1;

    private void OnEnable()
    {
        ActiveLocks.Add(this);
    }

    private void OnDisable()
    {
        ActiveLocks.Remove(this);
    }

    /// <summary>Turn start: every lock forgets its chords (the gate itself is closed by the door reset).</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < ActiveLocks.Count; i++)
        {
            ActiveLocks[i].ResetLock();
        }
    }

    public void ResetLock()
    {
        CompletedChords = 0;
        displayedCount = -1;
    }

    private void Update()
    {
        if (CompletedChords >= sequence.Length) return;

        Chord target = sequence[CompletedChords];
        int occupied = 0;
        foreach (PressurePlate plate in target.plates)
        {
            if (plate.IsActivated) occupied++;
        }

        if (occupied == target.plates.Length)
        {
            CompletedChords++;
            displayedCount = -1;
            if (CompletedChords == sequence.Length)
            {
                gate.Open();
                score.text = "Exit open";
            }
            return;
        }

        if (occupied == displayedCount) return;
        displayedCount = occupied;
        int count = target.plates.Length;
        string countWord = count < CountWords.Length ? CountWords[count] : count.ToString();
        string text = $"Hold {countWord} {target.label} together   {occupied}/{count}";
        if (sequence.Length > 1)
        {
            text += "\nTriangles   /   Diamonds   /   Rings";
        }

        score.text = text;
    }
}
