using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(AudioSource))]
public class VoiceControl : MonoBehaviour
{
    [Header("UI")]
    public GameObject micOn;
    public GameObject micOff;

    [Header("Recording")]
    [SerializeField] private int maxSeconds = 30;
    [SerializeField] private int sampleRate = 16000;

    [Header("Debug")]
    [SerializeField] private bool playbackAfterRecording = true;
    [SerializeField] private bool saveDebugWav = true;

    // Other scripts (like the STT script later) can subscribe to this
    public event Action<byte[]> OnRecordingFinished;

    private AudioSource audioSource;
    private AudioClip recording;   // class-level so it survives between frames
    private bool isTalking;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    private void Start()
    {
        SetMicUI(false);

        if (Microphone.devices.Length == 0)
            Debug.LogWarning("No microphone detected.");
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.vKey.wasPressedThisFrame)
        {
            StartRecording();
        }
        else if (Keyboard.current.vKey.wasReleasedThisFrame)
        {
            StopRecording();
        }
        else if (isTalking && !Microphone.IsRecording(null))
        {
            // Hit the max length while V is still held
            StopRecording();
        }
    }

    private void StartRecording()
    {
        if (isTalking) return;

        recording = Microphone.Start(null, false, maxSeconds, sampleRate);
        isTalking = true;
        SetMicUI(true);
    }

    private void StopRecording()
    {
        if (!isTalking) return;

        isTalking = false;
        SetMicUI(false);

        // Must read the position BEFORE calling End, it resets afterwards.
        // If the mic already stopped on its own (max length), use the full clip.
        int samplesRecorded = Microphone.IsRecording(null)
            ? Microphone.GetPosition(null)
            : recording.samples;

        Microphone.End(null);

        if (samplesRecorded <= 0)
        {
            Debug.LogWarning("Recording too short, nothing captured.");
            return;
        }

        // Copy only the part that was actually recorded (this is the "trim")
        float[] samples = new float[samplesRecorded];
        recording.GetData(samples, 0);

        byte[] wavBytes = ToWav(samples, sampleRate);
        Debug.Log($"Recorded {samplesRecorded / (float)sampleRate:F1}s ({wavBytes.Length} bytes).");

        if (saveDebugWav)
        {
            string path = Path.Combine(Application.persistentDataPath, "test.wav");
            File.WriteAllBytes(path, wavBytes);
            Debug.Log("Saved debug WAV to: " + path);
        }

        if (playbackAfterRecording)
        {
            AudioClip trimmed = AudioClip.Create("Trimmed", samplesRecorded, 1, sampleRate, false);
            trimmed.SetData(samples, 0);
            audioSource.clip = trimmed;
            audioSource.Play();
        }

        OnRecordingFinished?.Invoke(wavBytes);
    }

    private void SetMicUI(bool on)
    {
        if (micOn != null) micOn.SetActive(on);
        if (micOff != null) micOff.SetActive(!on);
    }

    // 44-byte WAV header + 16-bit mono PCM samples
    private static byte[] ToWav(float[] samples, int rate)
    {
        int dataSize = samples.Length * 2;

        using (MemoryStream stream = new MemoryStream(44 + dataSize))
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(new char[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataSize);
            writer.Write(new char[] { 'W', 'A', 'V', 'E' });

            writer.Write(new char[] { 'f', 'm', 't', ' ' });
            writer.Write(16);              // fmt chunk size
            writer.Write((short)1);        // 1 = PCM
            writer.Write((short)1);        // mono
            writer.Write(rate);            // sample rate
            writer.Write(rate * 2);        // byte rate (rate * channels * 2 bytes)
            writer.Write((short)2);        // block align
            writer.Write((short)16);       // bits per sample

            writer.Write(new char[] { 'd', 'a', 't', 'a' });
            writer.Write(dataSize);

            foreach (float s in samples)
                writer.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32767f));

            writer.Flush();
            return stream.ToArray();
        }
    }
}