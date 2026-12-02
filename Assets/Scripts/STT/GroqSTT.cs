using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class GroqSTT : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private VoiceControl voiceControl;

    [Header("Groq Settings")]
    [SerializeField] private string model = "whisper-large-v3-turbo";
    [SerializeField] private string language = "en"; // "" = auto-detect

    private const string Url = "https://api.groq.com/openai/v1/audio/transcriptions";

    // The LLM script will subscribe to this later
    public event Action<string> OnTranscriptReady;

    private string apiKey;

    [Serializable]
    private class TranscriptResponse
    {
        public string text;
    }

    private void Awake()
    {
        apiKey = Environment.GetEnvironmentVariable("GROQ_API_KEY");

        if (string.IsNullOrEmpty(apiKey))
            Debug.LogError("GROQ_API_KEY not found. Set it, then fully quit Unity Hub and restart the Editor.");
    }

    private void OnEnable()
    {
        if (voiceControl != null)
            voiceControl.OnRecordingFinished += HandleRecording;
        else
            Debug.LogError("GroqSTT: VoiceControl reference is not assigned.");
    }

    private void OnDisable()
    {
        if (voiceControl != null)
            voiceControl.OnRecordingFinished -= HandleRecording;
    }

    private void HandleRecording(byte[] wav)
    {
        if (string.IsNullOrEmpty(apiKey))
        {
            Debug.LogError("Can't transcribe: no API key.");
            return;
        }

        StartCoroutine(Transcribe(wav));
    }

    private IEnumerator Transcribe(byte[] wav)
    {
        WWWForm form = new WWWForm();
        form.AddBinaryData("file", wav, "audio.wav", "audio/wav");
        form.AddField("model", model);
        if (!string.IsNullOrEmpty(language))
            form.AddField("language", language);

        using (UnityWebRequest request = UnityWebRequest.Post(Url, form))
        {
            request.SetRequestHeader("Authorization", "Bearer " + apiKey);

            // Pauses here until Groq answers, without freezing the game
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"STT failed: {request.error}\n{request.downloadHandler.text}");
                yield break;
            }

            TranscriptResponse result = JsonUtility.FromJson<TranscriptResponse>(request.downloadHandler.text);
            string text = result?.text?.Trim();

            if (string.IsNullOrWhiteSpace(text))
            {
                Debug.Log("Heard nothing.");
                yield break;
            }

            Debug.Log("You said: " + text);
            OnTranscriptReady?.Invoke(text);
        }
    }
}