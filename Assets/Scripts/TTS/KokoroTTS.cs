using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class KokoroTTS : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GroqLLM llm;
    [SerializeField] private AudioSource audioSource;

    [Header("Kokoro-FastAPI")]
    [SerializeField] private string endpoint = "http://localhost:8880/v1/audio/speech";
    [SerializeField] private string model = "kokoro";
    [SerializeField] private string fallbackVoice = "af_heart";
    [Range(0.5f, 1.5f)]
    [SerializeField] private float speechSpeed = 0.95f;

    [SerializeField] private TranscriptHUD replyHud;

    // Each reply gets a number, so an older, slower reply can't talk over a newer one
    private int latestSpeech;

    [Serializable]
    private class SpeechRequest
    {
        public string model;
        public string input;
        public string voice;
        public string response_format;
        public float speed;
    }

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        if (llm != null)
            llm.OnReplyReady += HandleReply;
        else
            Debug.LogError("KokoroTTS: Assign the GroqLLM reference in the Inspector.");

        if (audioSource == null)
            Debug.LogError("KokoroTTS: Add or assign an AudioSource.");
    }

    private void OnDisable()
    {
        if (llm != null)
            llm.OnReplyReady -= HandleReply;
    }

    private void HandleReply(NpcTarget npc, string reply, string emotion)
    {
        if (audioSource == null || string.IsNullOrWhiteSpace(reply))
            return;

        string voice = fallbackVoice;

        if (npc != null && npc.profile != null &&
            !string.IsNullOrWhiteSpace(npc.profile.ttsVoice))
        {
            voice = npc.profile.ttsVoice;
        }

        latestSpeech++;
        StartCoroutine(Speak(npc, reply, voice, emotion, latestSpeech));
    }

    private IEnumerator Speak(NpcTarget npc, string text, string voice, string emotion, int speechId)
    {
        var body = new SpeechRequest
        {
            model = model,
            input = text,
            voice = voice,
            response_format = "mp3",
            speed = speechSpeed
        };

        byte[] jsonBytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));

        using (var request = new UnityWebRequest(endpoint, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(jsonBytes);
            request.downloadHandler =
                new DownloadHandlerAudioClip(endpoint, AudioType.MPEG);
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            // A newer reply arrived while we were waiting, so drop this one
            if (speechId != latestSpeech) yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    $"Kokoro TTS failed: {request.error} (HTTP {request.responseCode}).");

                // No voice, but still show the text
                if (replyHud != null && npc != null)
                    replyHud.Show(text, npc.DisplayName + ": ");
                yield break;
            }

            AudioClip clip =
                DownloadHandlerAudioClip.GetContent(request);

            if (clip == null)
            {
                Debug.LogError("Kokoro returned audio Unity couldn't load.");
                yield break;
            }

            if (replyHud != null && npc != null)
                replyHud.Show(text, npc.DisplayName + ": ");

            // Start the matching animation at the same moment the voice starts
            NpcEmotionAnimator emotionAnimator =
                npc != null ? npc.GetComponentInChildren<NpcEmotionAnimator>() : null;

            if (emotionAnimator != null)
                emotionAnimator.PlayEmotion(emotion);

            audioSource.clip = clip;
            audioSource.Play();

            // Wait until the voice finishes (one frame first, so isPlaying has time to turn true)
            yield return null;
            while (audioSource != null && audioSource.isPlaying && audioSource.clip == clip)
                yield return null;

            // Back to the normal idle, unless a newer reply has already taken over
            if (emotionAnimator != null && speechId == latestSpeech)
                emotionAnimator.ReturnToRest();
        }
    }
}