
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class ClaraMicrophoneController : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler
{
    [Header("Python API")]
    [SerializeField] private string apiUrl =
        "http://127.0.0.1:8001";

    [Header("Chat Reference")]
    [SerializeField] private UnityChatController chatController;

    [Header("Recording Settings")]
    [SerializeField] private int sampleRate = 16000;
    [SerializeField] private int maxRecordingSeconds = 30;

    [Header("UI")]
    [FormerlySerializedAs("buttonBackground")]
    [SerializeField] private Image recordingIndicator;
    [SerializeField] private Color recordingColor = Color.red;

    private Color idleIndicatorColor;
    private AudioClip recordedClip;
    private string microphoneDevice;
    private bool isRecording;
    private bool isTranscribing;
    private float recordingStartTime;
    public bool IsBusy => isRecording || isTranscribing;

    [Serializable]
    private class TranscriptionResponse
    {
        public string text;
    }

    private void Awake()
    {
        if (recordingIndicator != null)
            idleIndicatorColor = recordingIndicator.color;
    }

    private void SetRecordingIndicator(bool recording)
    {
        if (recordingIndicator != null)
            recordingIndicator.color = recording ? recordingColor : idleIndicatorColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            StartRecording();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            StopRecording();
    }

    private void Update()
    {
        if (!isRecording)
            return;

        // Covers releasing the mouse outside the button.
        if (Input.GetMouseButtonUp(0))
        {
            StopRecording();
            return;
        }

        // Stop slightly before the recording buffer runs out.
        if (Time.realtimeSinceStartup - recordingStartTime >=
            maxRecordingSeconds - 0.2f)
        {
            StopRecording();
        }
    }

    private void StartRecording()
    {
        if (isRecording || isTranscribing)
            return;

        if (Microphone.devices.Length == 0)
        {
            Debug.LogWarning("No microphone detected.");
            return;
        }

        microphoneDevice = Microphone.devices[0];

        recordedClip = Microphone.Start(
            microphoneDevice,
            false,
            maxRecordingSeconds,
            sampleRate
        );

        if (recordedClip == null)
        {
            Debug.LogError("Microphone.Start failed.");
            return;
        }

        recordingStartTime = Time.realtimeSinceStartup;
        isRecording = true;

        SetRecordingIndicator(true);

        Debug.Log("Recording started.");
    }

    private void StopRecording()
    {
        if (!isRecording)
            return;

        isRecording = false;
        SetRecordingIndicator(false);

        int recordedFrames =
            Microphone.GetPosition(microphoneDevice);

        // Read only the recorded portion, not the full buffer.
        float[] samples = null;
        int channels = recordedClip.channels;
        int frequency = recordedClip.frequency;

        if (recordedFrames > 0)
        {
            samples = new float[recordedFrames * channels];
            recordedClip.GetData(samples, 0);
        }

        Microphone.End(microphoneDevice);

        Destroy(recordedClip);
        recordedClip = null;

        if (samples == null ||
            recordedFrames < frequency / 5)
        {
            Debug.LogWarning("Recording too short.");
            return;
        }

        byte[] wavData = EncodeWav(
            samples,
            frequency,
            channels
        );

        Debug.Log(
            $"Recorded {recordedFrames / (float)frequency:F2} seconds."
        );

        StartCoroutine(UploadRecording(wavData));
    }

    private byte[] EncodeWav(
        float[] samples,
        int frequency,
        int channels)
    {
        using (MemoryStream stream = new MemoryStream())
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            int dataLength = samples.Length * 2;
            int byteRate = frequency * channels * 2;

            // WAV header: 16-bit PCM.
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataLength);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));

            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)channels);
            writer.Write(frequency);
            writer.Write(byteRate);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);

            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataLength);

            // Convert Unity floats to signed 16-bit PCM.
            foreach (float sample in samples)
            {
                float clamped = Mathf.Clamp(sample, -1f, 1f);

                short pcm = (short)Mathf.RoundToInt(
                    clamped * 32767f
                );

                writer.Write(pcm);
            }

            writer.Flush();
            return stream.ToArray();
        }
    }

    private IEnumerator UploadRecording(byte[] wavData)
    {
        isTranscribing = true;

        WWWForm form = new WWWForm();
        form.AddBinaryData(
            "file",
            wavData,
            "recording.wav",
            "audio/wav"
        );

        using (UnityWebRequest request = UnityWebRequest.Post(
            apiUrl + "/transcribe",
            form))
        {
            request.timeout = 180;

            Debug.Log("Sending audio to faster-whisper...");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "Transcription failed: " +
                    request.error + "\n" +
                    request.downloadHandler.text
                );

                isTranscribing = false;
                yield break;
            }

            TranscriptionResponse result =
                JsonUtility.FromJson<TranscriptionResponse>(
                    request.downloadHandler.text
                );

            if (result != null &&
                !string.IsNullOrWhiteSpace(result.text))
            {
                Debug.Log("You said: " + result.text);

                if (chatController != null)
                    chatController.SubmitTranscribedMessage(result.text);
                else
                    Debug.LogWarning("Chat Controller not assigned.");
            }
            else
            {
                Debug.Log("No speech detected.");
            }
        }

        isTranscribing = false;
    }

    private void OnDisable()
    {
        if (isRecording)
        {
            Microphone.End(microphoneDevice);
            isRecording = false;
        }

        if (recordedClip != null)
        {
            Destroy(recordedClip);
            recordedClip = null;
        }

        SetRecordingIndicator(false);
    }
}
