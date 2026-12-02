
using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class ClaraInitiativeController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UnityChatController chatController;
    [SerializeField] private ClaraMicrophoneController microphone;
    [SerializeField] private AudioSource claraAudioSource;

    [Header("Python API")]
    [SerializeField] private string apiUrl = "http://127.0.0.1:8001";

    [Header("Settings")]
    [SerializeField] private bool proactiveEnabled = true;
    [SerializeField] private float minIdleMinutes = 5f;
    [SerializeField] private float maxIdleMinutes = 10f;

    [Range(0f, 1f)]
    [SerializeField] private float initiationChance = 0.7f;

    [Header("Proactive Cooldown")]
    [SerializeField] private float proactiveCooldownMinutes = 10f;

    [Header("Reunion")]
    [SerializeField] private int reunionAfterDays = 14;

    private const string LastReunionKey = "ClaraLastReunionUTC";

    private float lastUserMessageTime;
    private float nextIdleDelay;

    private bool hasUserInteracted;
    private float lastProactiveTime = -1f;
    private bool requestInProgress;

    [Serializable]
    private class ProactiveRequest
    {
        public string mode;
    }

    [Serializable]
    private class ProactiveResponse
    {
        public bool generated;
        public string response;
        public string emotion;
        public float intensity;
    }

    [Serializable]
    private class ProactiveStatus
    {
        public bool reunion_eligible;
        public float days_since_user;
    }

    private void OnEnable()
    {
        if (chatController != null)
        {
            chatController.UserMessageSubmitted += OnUserMessage;
        }
    }

    private void Start()
    {
        lastUserMessageTime = Time.realtimeSinceStartup;
        ScheduleNextAttempt();

        if (proactiveEnabled)
            StartCoroutine(CheckStartupReunion());
    }

    private void OnDisable()
    {
        if (chatController != null)
        {
            chatController.UserMessageSubmitted -= OnUserMessage;
            chatController.SetProactiveRequestPending(false);
        }
    }

    private void OnUserMessage()
    {
        lastUserMessageTime = Time.realtimeSinceStartup;
        hasUserInteracted = true;

        ScheduleNextAttempt();
    }

    private void ScheduleNextAttempt()
    {
        float min = Mathf.Max(0.1f, minIdleMinutes);
        float max = Mathf.Max(min, maxIdleMinutes);

        nextIdleDelay = UnityEngine.Random.Range(
            min * 60f,
            max * 60f
        );
    }

    private void Update()
    {
        if (!proactiveEnabled || requestInProgress)
            return;
        
        float now = Time.realtimeSinceStartup;

        float inactiveSeconds = now - lastUserMessageTime;

        if (inactiveSeconds < nextIdleDelay)
            return;
        
        if (lastProactiveTime >= 0f)
        {
            float cooldownSeconds = proactiveCooldownMinutes * 60f;

            if (now - lastProactiveTime < cooldownSeconds)
            return;
        }

        // Only initiate when Clara and the user are available.
        if (!CanInitiate())
            return;

        if (UnityEngine.Random.value <= initiationChance)
        {
            string mode = ChooseMode();
            lastProactiveTime = now;
            StartCoroutine(RequestProactive(mode));
        }
        
        // Schedule next attempt (does not disable initiative).
        lastUserMessageTime = now;
        ScheduleNextAttempt();
    }

    private bool CanInitiate()
    {
        if (chatController == null ||
            !chatController.HistoryLoaded ||
            chatController.IsBusy ||
            chatController.IsTyping)
            return false;

        if (microphone != null && microphone.IsBusy)
            return false;

        if (claraAudioSource != null &&
            claraAudioSource.isPlaying)
            return false;

        return true;
    }

    private string ChooseMode()
    {
        float roll = UnityEngine.Random.value;

        if (roll < 0.5f)
            return "follow_up";

        if (roll < 0.75f)
            return "check_in";

        return "observation";
    }

    private IEnumerator RequestProactive(string mode)
    {
        requestInProgress = true;
        chatController.SetProactiveRequestPending(true);

        ProactiveRequest data = new ProactiveRequest
        {
            mode = mode
        };

        string json = JsonUtility.ToJson(data);

        using (UnityWebRequest request =
            new UnityWebRequest(apiUrl + "/proactive", "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(
                Encoding.UTF8.GetBytes(json)
            );

            request.downloadHandler =
                new DownloadHandlerBuffer();

            request.SetRequestHeader(
                "Content-Type",
                "application/json"
            );

            request.timeout = 180;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                ProactiveResponse result =
                    JsonUtility.FromJson<ProactiveResponse>(
                        request.downloadHandler.text
                    );

                chatController.SetProactiveRequestPending(false);

                if (result != null && result.generated)
                {
                    chatController.ShowProactiveMessage(
                        result.response,
                        result.emotion,
                        result.intensity
                    );
                }
            }
            else
            {
                Debug.LogWarning(
                    "Proactive request failed: " + request.error
                );

                chatController.SetProactiveRequestPending(false);
            }
        }

        requestInProgress = false;
    }

    private IEnumerator CheckStartupReunion()
    {
        // Wait for saved history to finish loading.
        while (chatController != null &&
               !chatController.HistoryLoaded)
        {
            yield return null;
        }

        if (!CanInitiate())
            yield break;

        string previous = PlayerPrefs.GetString(
            LastReunionKey, ""
        );

        if (DateTime.TryParse(previous, out DateTime lastReunion))
        {
            if ((DateTime.UtcNow - lastReunion.ToUniversalTime())
                .TotalDays < reunionAfterDays)
            {
                yield break;
            }
        }

        using (UnityWebRequest request =
            UnityWebRequest.Get(apiUrl + "/proactive/status"))
        {
            request.timeout = 15;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                yield break;

            ProactiveStatus status =
                JsonUtility.FromJson<ProactiveStatus>(
                    request.downloadHandler.text
                );

            if (status == null ||
                !status.reunion_eligible ||
                status.days_since_user < reunionAfterDays)
                yield break;
        }

        if (!CanInitiate())
            yield break;

        yield return StartCoroutine(RequestProactive("reunion"));

        // A reunion attempt has finished. Avoid repeating it
        // every time the application opens.
        PlayerPrefs.SetString(
            LastReunionKey,
            DateTime.UtcNow.ToString("o")
        );

        PlayerPrefs.Save();
    }
}