using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public class GroqLLM : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GroqSTT stt;
    [SerializeField] private NpcDetector detector;
    [Tooltip("Optional: the NPC reply HUD. Used for the fallback line when something fails. Its own 'Stt' slot must be EMPTY.")]
    [SerializeField] private TranscriptHUD replyHud;
    [Tooltip("Leave OFF when the KokoroTTS script is in the scene. It shows the reply text in sync with the voice. Turn ON for text-only testing.")]
    [SerializeField] private bool showReplyImmediately = false;

    [Header("Groq Settings")]
    [Tooltip("Check console.groq.com/docs/models for what your account can use. Try openai/gpt-oss-120b for smarter acting.")]
    [SerializeField] private string model = "openai/gpt-oss-20b";
    [Tooltip("Upper limit only. Reasoning models also spend tokens 'thinking', so don't set this too low or replies come back empty.")]
    [SerializeField] private int maxCompletionTokens = 400;
    [Range(0f, 1.5f)]
    [SerializeField] private float temperature = 0.7f;
    [Tooltip("For gpt-oss models: low / medium / high. Low = fastest. Leave EMPTY for non-reasoning models.")]
    [SerializeField] private string reasoningEffort = "low";
    [Tooltip("How many back-and-forth exchanges each NPC remembers.")]
    [SerializeField] private int maxHistoryTurns = 10;

    [Header("Rules added to every NPC")]
    [Tooltip("NOTE: Unity keeps the text already saved in the Inspector. If you change the default in code, paste the new text here too.")]
    [TextArea(8, 16)]
    [SerializeField] private string globalRules =
        "Rules you must always follow:\n" +
        "- You are speaking out loud in a video game, so reply in 1 to 2 short sentences.\n" +
        "- Speak ONLY as your own character, and only for your single turn. Never write the player's lines, never write any other character's lines, and never continue the conversation by yourself. After your reply, stop and wait for the player to answer.\n" +
        "- Never start your reply with your name or a label like \"Name:\".\n" +
        "- Plain text only. Never use emojis, asterisks, markdown, lists, or stage directions like *smiles*, because your words are read aloud.\n" +
        "- Stay in character at all times. Never say you are an AI or a language model.\n" +
        "- If the player asks about things your character would not know, react in character with confusion or steer the conversation back.";

    [Header("Errors")]
    [SerializeField] private string fallbackLine = "Hmm, give me a moment...";

    private const string Url = "https://api.groq.com/openai/v1/chat/completions";

    // The TTS script subscribes to this. Arguments: the NPC, the line to speak, the emotion tag (e.g. "angry").
    public event Action<NpcTarget, string, string> OnReplyReady;

    private string apiKey;
    private bool busy;
    private readonly Dictionary<NpcTarget, List<ChatMessage>> histories = new Dictionary<NpcTarget, List<ChatMessage>>();

    // ---- JSON shapes (names must match what Groq expects/returns) ----

    [Serializable]
    private class ChatMessage
    {
        public string role;
        public string content;

        public ChatMessage() { }
        public ChatMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }

    [Serializable]
    private class ChatRequest
    {
        public string model;
        public List<ChatMessage> messages;
        public int max_completion_tokens;
        public float temperature;
    }

    // Same as above plus the reasoning options, only sent when Reasoning Effort is filled in
    [Serializable]
    private class ReasoningChatRequest : ChatRequest
    {
        public string reasoning_effort;
        public bool include_reasoning; // false = don't send the model's "thinking" back
    }

    [Serializable]
    private class ChatChoice
    {
        public ChatMessage message;
        public string finish_reason;
    }

    [Serializable]
    private class ChatResponse
    {
        public ChatChoice[] choices;
    }

    // ------------------------------------------------------------------

    private void Awake()
    {
        apiKey = Environment.GetEnvironmentVariable("GROQ_API_KEY");

        if (string.IsNullOrEmpty(apiKey))
            Debug.LogError("GROQ_API_KEY not found. Set it, then fully quit Unity Hub and restart the Editor.");
    }

    private void OnEnable()
    {
        if (stt != null)
            stt.OnTranscriptReady += HandleTranscript;
        else
            Debug.LogError("GroqLLM: GroqSTT reference is not assigned.");

        if (detector == null)
            Debug.LogError("GroqLLM: NpcDetector reference is not assigned.");
    }

    private void OnDisable()
    {
        if (stt != null)
            stt.OnTranscriptReady -= HandleTranscript;
    }

    private void HandleTranscript(string playerText)
    {
        if (string.IsNullOrEmpty(apiKey) || detector == null) return;

        if (busy)
        {
            Debug.Log("NPC is still thinking, ignoring that.");
            return;
        }

        NpcTarget npc = detector.CurrentNpc;
        if (npc == null)
        {
            Debug.Log("Not looking at an NPC, so nobody heard that.");
            return;
        }

        if (npc.profile == null)
        {
            Debug.LogError($"{npc.name} has no NpcProfile assigned.");
            return;
        }

        StartCoroutine(Ask(npc, playerText));
    }

    private IEnumerator Ask(NpcTarget npc, string playerText)
    {
        busy = true;

        try
        {
            List<ChatMessage> history = GetHistory(npc);

            // NPCs with an NpcEmotionAnimator also get the emotion-tag rule (built from their own emotion list)
            NpcEmotionAnimator emotionAnimator = npc.GetComponentInChildren<NpcEmotionAnimator>();

            string systemPrompt = npc.profile.systemPrompt + "\n\n" + globalRules;
            if (emotionAnimator != null)
                systemPrompt += "\n\n" + BuildEmotionRule(emotionAnimator);

            // system prompt + past conversation + the new line
            List<ChatMessage> messages = new List<ChatMessage>();
            messages.Add(new ChatMessage("system", systemPrompt));
            messages.AddRange(history);
            ChatMessage userMessage = new ChatMessage("user", playerText);
            messages.Add(userMessage);

            string json;
            if (string.IsNullOrEmpty(reasoningEffort))
            {
                json = JsonUtility.ToJson(new ChatRequest
                {
                    model = model,
                    messages = messages,
                    max_completion_tokens = maxCompletionTokens,
                    temperature = temperature
                });
            }
            else
            {
                json = JsonUtility.ToJson(new ReasoningChatRequest
                {
                    model = model,
                    messages = messages,
                    max_completion_tokens = maxCompletionTokens,
                    temperature = temperature,
                    reasoning_effort = reasoningEffort,
                    include_reasoning = false
                });
            }

            using (UnityWebRequest request = new UnityWebRequest(Url, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + apiKey);

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"LLM failed: {request.error}\n{request.downloadHandler.text}");
                    ShowOnReplyHud(npc, fallbackLine);
                    yield break; // history stays untouched, so the failed line isn't remembered
                }

                ChatResponse response = JsonUtility.FromJson<ChatResponse>(request.downloadHandler.text);

                string reply = null;
                string finishReason = null;
                if (response != null && response.choices != null && response.choices.Length > 0)
                {
                    finishReason = response.choices[0].finish_reason;
                    if (response.choices[0].message != null)
                        reply = response.choices[0].message.content;
                }

                if (string.IsNullOrWhiteSpace(reply))
                {
                    if (finishReason == "length")
                        Debug.LogWarning("LLM ran out of tokens before answering. Raise 'Max Completion Tokens' or lower 'Reasoning Effort'.");
                    else
                        Debug.LogWarning("LLM returned an empty reply.");

                    ShowOnReplyHud(npc, fallbackLine);
                    yield break;
                }

                // Clean up, then split the reply into: the emotion tag + the line that is actually spoken
                reply = CleanReply(reply, npc.DisplayName, out string rawEmotion);

                if (string.IsNullOrWhiteSpace(reply))
                {
                    Debug.LogWarning("LLM reply was empty after cleanup.");
                    ShowOnReplyHud(npc, fallbackLine);
                    yield break;
                }

                string emotion = emotionAnimator != null
                    ? emotionAnimator.Normalize(rawEmotion) // unknown or missing tag -> neutral
                    : "neutral";

                // Remember this exchange. The tag stays in the history so the model keeps using the format.
                string historyContent = emotionAnimator != null ? $"[{emotion}] {reply}" : reply;
                history.Add(userMessage);
                history.Add(new ChatMessage("assistant", historyContent));
                while (history.Count > maxHistoryTurns * 2)
                    history.RemoveRange(0, 2);

                Debug.Log($"{npc.DisplayName} ({emotion}): {reply}");

                if (showReplyImmediately)
                    ShowOnReplyHud(npc, reply);

                OnReplyReady?.Invoke(npc, reply, emotion);
            }
        }
        finally
        {
            busy = false;
        }
    }

    // The rule that asks the model to tag each reply with an emotion
    private string BuildEmotionRule(NpcEmotionAnimator animator)
    {
        List<string> names = animator.GetEmotionNames();
        string tags = "[" + string.Join("], [", names) + "]";

        return "Emotion tag rule: Begin every reply with exactly one emotion tag in square brackets, " +
               "chosen from this list: " + tags + ". " +
               "Pick the tag that matches how your character feels while saying the line. " +
               "The tag is a hidden animation cue and is never spoken. It is the only thing allowed in square brackets. " +
               "Examples: \"[excited] Oh, welcome! Come in, come in!\" or \"[worried] Hmm, that doesn't sound good.\"";
    }

    // Safety net for when the model slips, even with good rules
    private string CleanReply(string reply, string npcName, out string emotion)
    {
        emotion = null;

        // No *actions*
        reply = reply.Replace("*", "").Trim();

        // Keep only the first paragraph. Anything after a line break is usually the model
        // inventing the rest of the conversation (the player's lines, the NPC answering itself...)
        int lineBreak = reply.IndexOfAny(new[] { '\r', '\n' });
        if (lineBreak > 0)
            reply = reply.Substring(0, lineBreak).Trim();

        // "Name:" label, then the emotion tag, then a "Name:" label again in case it came after the tag
        reply = StripNameLabel(reply, npcName);

        if (reply.StartsWith("["))
        {
            int close = reply.IndexOf(']');
            if (close > 1 && close <= 25)
            {
                emotion = reply.Substring(1, close - 1).Trim().ToLowerInvariant();
                reply = reply.Substring(close + 1).Trim();
            }
        }

        reply = StripNameLabel(reply, npcName);

        // Remove any stray [tags] left in the middle of the text. The voice would read them out loud.
        reply = Regex.Replace(reply, @"\[[^\]]*\]", "").Trim();

        return reply;
    }

    private string StripNameLabel(string reply, string npcName)
    {
        string label = npcName + ":";
        if (reply.StartsWith(label, StringComparison.OrdinalIgnoreCase))
            reply = reply.Substring(label.Length).Trim();

        return reply;
    }

    private List<ChatMessage> GetHistory(NpcTarget npc)
    {
        if (!histories.TryGetValue(npc, out List<ChatMessage> history))
        {
            history = new List<ChatMessage>();
            histories[npc] = history;
        }
        return history;
    }

    private void ShowOnReplyHud(NpcTarget npc, string text)
    {
        if (replyHud != null)
            replyHud.Show(text, npc.DisplayName + ": ");
    }
}