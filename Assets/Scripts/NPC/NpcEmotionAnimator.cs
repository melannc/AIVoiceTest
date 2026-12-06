using System;
using System.Collections.Generic;
using UnityEngine;

// Plays an animation state that matches the emotion the LLM tagged its reply with.
// Put this on the NPC's root object (next to NpcTarget).
public class NpcEmotionAnimator : MonoBehaviour
{
    [Serializable]
    public class EmotionEntry
    {
        [Tooltip("The word the LLM puts in square brackets, e.g. angry. Lowercase, no spaces.")]
        public string emotion;

        [Tooltip("Animator state name(s) to play, spelled EXACTLY like in the Animator window. If there are several, one is picked at random.")]
        public string[] states;
    }

    [Header("Animator")]
    [Tooltip("Leave empty to find the Animator on this object or its children.")]
    [SerializeField] private Animator animator;
    [SerializeField] private int layer = 0;
    [Tooltip("Seconds to blend between animations.")]
    [SerializeField] private float fadeTime = 0.25f;

    [Header("States")]
    [Tooltip("The state she returns to when she stops talking.")]
    [SerializeField] private string restState = "Idle_start";
    [Tooltip("Used when the LLM sends a tag that isn't in the list below.")]
    [SerializeField] private string fallbackEmotion = "neutral";

    [Header("Emotion -> animation")]
    [SerializeField]
    private List<EmotionEntry> emotions = new List<EmotionEntry>
    {
        new EmotionEntry { emotion = "neutral",   states = new[] { "Idle_generic" } },
        new EmotionEntry { emotion = "angry",     states = new[] { "Idle_angry" } },
        new EmotionEntry { emotion = "confident", states = new[] { "Idle_brave" } },
        new EmotionEntry { emotion = "calm",      states = new[] { "Idle_calm_A" } },
        new EmotionEntry { emotion = "worried",   states = new[] { "Idle_concern" } },
        new EmotionEntry { emotion = "excited",   states = new[] { "Idle_energetic_A", "Idle_energetic_B" } },
        new EmotionEntry { emotion = "sad",       states = new[] { "Idle_pitiable_A" } },
        new EmotionEntry { emotion = "surprised", states = new[] { "Idle_surprised" } },
        new EmotionEntry { emotion = "greeting",  states = new[] { "Other_waving_arm" } },
    };

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (animator == null)
            Debug.LogError("NpcEmotionAnimator: no Animator found on this NPC.", this);
    }

    // The list of emotion words, so the LLM prompt always matches this table
    public List<string> GetEmotionNames()
    {
        List<string> names = new List<string>();
        foreach (EmotionEntry entry in emotions)
        {
            if (!string.IsNullOrWhiteSpace(entry.emotion))
                names.Add(entry.emotion.Trim().ToLowerInvariant());
        }
        return names;
    }

    // Turns whatever tag the LLM sent into a known emotion (or the fallback)
    public string Normalize(string tag)
    {
        EmotionEntry entry = Find(tag);
        if (entry != null)
            return entry.emotion.Trim().ToLowerInvariant();

        return fallbackEmotion;
    }

    public void PlayEmotion(string tag)
    {
        if (animator == null) return;

        EmotionEntry entry = Find(tag) ?? Find(fallbackEmotion);
        if (entry == null || entry.states == null || entry.states.Length == 0) return;

        string state = entry.states[UnityEngine.Random.Range(0, entry.states.Length)];
        CrossFade(state);
    }

    public void ReturnToRest()
    {
        if (animator == null) return;
        CrossFade(restState);
    }

    private void CrossFade(string stateName)
    {
        // Jumps straight to the state by name, so the controller's own transitions don't matter.
        // If the name doesn't match, Unity prints "State could not be found" in the console.
        animator.CrossFadeInFixedTime(Animator.StringToHash(stateName), fadeTime, layer);
    }

    private EmotionEntry Find(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;

        foreach (EmotionEntry entry in emotions)
        {
            if (!string.IsNullOrWhiteSpace(entry.emotion) &&
                string.Equals(entry.emotion.Trim(), tag.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }
        return null;
    }
}