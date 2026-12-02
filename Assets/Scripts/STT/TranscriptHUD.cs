using System;
using System.Collections;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class TranscriptHUD : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Assign on the PLAYER's HUD so it shows what you said. Leave EMPTY on the NPC reply HUD.")]
    [SerializeField] private GroqSTT stt;
    [SerializeField] private TMP_Text textLabel;

    [Header("Text")]
    [SerializeField] private string playerPrefix = "You: ";

    [Header("Timing")]
    [Tooltip("Typewriter speed.")]
    [SerializeField] private float charsPerSecond = 30f;
    [Tooltip("Fade-in when a new line starts.")]
    [SerializeField] private float fadeInTime = 0.25f;
    [Tooltip("Minimum time the full line stays on screen.")]
    [SerializeField] private float baseHoldTime = 2f;
    [Tooltip("Extra hold time per word, so long sentences stay up longer.")]
    [SerializeField] private float holdPerWord = 0.25f;
    [Tooltip("Slow fade-out at the end.")]
    [SerializeField] private float fadeOutTime = 1f;

    private CanvasGroup canvasGroup;
    private Coroutine current;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;

        if (textLabel != null)
            textLabel.text = "";
    }

    private void OnEnable()
    {
        // Optional: an HUD without an STT reference only shows what other scripts send via Show()
        if (stt != null)
            stt.OnTranscriptReady += HandleTranscript;
    }

    private void OnDisable()
    {
        if (stt != null)
            stt.OnTranscriptReady -= HandleTranscript;
    }

    private void HandleTranscript(string text)
    {
        Show(text, playerPrefix);
    }

    // Public so other scripts (like the LLM) can reuse this HUD, e.g. Show(reply, "Aling Rosa: ")
    public void Show(string text, string label = "")
    {
        if (textLabel == null || string.IsNullOrWhiteSpace(text)) return;

        // A new line cancels whatever is still animating
        if (current != null)
            StopCoroutine(current);

        current = StartCoroutine(ShowRoutine(text, label));
    }

    private IEnumerator ShowRoutine(string text, string label)
    {
        textLabel.text = label + text;
        textLabel.maxVisibleCharacters = label.Length; // label shows instantly, text types out
        textLabel.ForceMeshUpdate();                   // makes TMP count the characters now

        int totalChars = textLabel.textInfo.characterCount;

        // 1. Fade in (from wherever the alpha currently is)
        yield return Fade(canvasGroup.alpha, 1f, fadeInTime);

        // 2. Typewriter
        float visible = label.Length;
        while (visible < totalChars)
        {
            visible += charsPerSecond * Time.unscaledDeltaTime;
            textLabel.maxVisibleCharacters = Mathf.Min(Mathf.FloorToInt(visible), totalChars);
            yield return null;
        }
        textLabel.maxVisibleCharacters = totalChars;

        // 3. Hold, longer for longer sentences
        int wordCount = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
        yield return new WaitForSecondsRealtime(baseHoldTime + holdPerWord * wordCount);

        // 4. Slow fade out
        yield return Fade(1f, 0f, fadeOutTime);

        textLabel.text = "";
        current = null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / duration;
            // SmoothStep makes it ease in and out instead of a flat linear fade
            canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        canvasGroup.alpha = to;
    }
}