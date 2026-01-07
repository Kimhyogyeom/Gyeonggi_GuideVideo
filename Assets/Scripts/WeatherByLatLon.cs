using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;     // ← 아이콘 표시용 Image
using TMPro;

public class WeatherByLatLon : MonoBehaviour
{
    [Header("Text Targets")]
    [SerializeField] private TextMeshProUGUI _tempText;     // "23°C"
    [SerializeField] private TextMeshProUGUI _weatherText;  // "맑음"

    [Header("Icon Target")]
    [SerializeField] private Image _weatherIconImage;       // 날씨 아이콘 표시용 UI Image

    [Header("Location (lat/lon) - 파주시청 기준")]
    [SerializeField] private float _latitude = 37.759481f;
    [SerializeField] private float _longitude = 126.780308f;

    [Header("OpenWeather Settings")]
    [Tooltip("OpenWeather 에서 발급받은 API Key")]
    [SerializeField] private string _apiKey = "YOUR_API_KEY_HERE";

    [Tooltip("몇 분마다 날씨를 다시 가져올지 (분 단위)")]
    [SerializeField] private float _refreshIntervalMinutes = 10f;  // 10분마다 갱신

    private Coroutine _loopCoroutine;

    private void Awake()
    {
        // 빌드에서도 이게 실제로 실행되는지 / 텍스트가 살아있는지 확인용
        if (_tempText == null || _weatherText == null)
        {
            Debug.LogError("[WeatherByLatLon] Text 참조가 비어있습니다.", this);
        }
        else
        {
            _tempText.gameObject.SetActive(true);
            _weatherText.gameObject.SetActive(true);

            _tempText.color = Color.white;
            _weatherText.color = Color.white;

            _tempText.text = "INIT TEMP";
            _weatherText.text = "INIT WEATHER";
        }

        // 아이콘 이미지가 있다면 일단 꺼두거나 기본값 설정
        if (_weatherIconImage != null)
        {
            _weatherIconImage.enabled = false;  // 아이콘 받으면 켤 거임
        }
    }

    private void OnEnable()
    {
        if (_loopCoroutine == null)
            _loopCoroutine = StartCoroutine(WeatherLoop());
    }

    private void OnDisable()
    {
        if (_loopCoroutine != null)
        {
            StopCoroutine(_loopCoroutine);
            _loopCoroutine = null;
        }
    }

    private IEnumerator WeatherLoop()
    {
        yield return FetchWeatherOnce();

        while (true)
        {
            yield return new WaitForSeconds(_refreshIntervalMinutes * 60f);
            yield return FetchWeatherOnce();
        }
    }

    private IEnumerator FetchWeatherOnce()
    {
        if (string.IsNullOrEmpty(_apiKey) || _apiKey == "YOUR_API_KEY_HERE")
        {
            Debug.LogWarning("[WeatherByLatLon] API Key 가 비어있거나 기본값(YOUR_API_KEY_HERE)입니다.");
            yield break;
        }

        string url =
            "https://api.openweathermap.org/data/2.5/weather" +
            $"?lat={_latitude}&lon={_longitude}" +
            "&units=metric" +
            "&lang=kr" +
            $"&appid={_apiKey}";

        Debug.Log("[WeatherByLatLon] Request URL = " + url);

        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
#if UNITY_2020_1_OR_NEWER
            yield return req.SendWebRequest();
            bool hasError = (req.result != UnityWebRequest.Result.Success);
#else
            yield return req.SendWebRequest();
            bool hasError = (req.isNetworkError || req.isHttpError);
#endif

            string body = req.downloadHandler != null ? req.downloadHandler.text : "(no body)";

            if (hasError)
            {
                Debug.LogError(
                    $"[WeatherByLatLon] 요청 실패\n" +
                    $"- responseCode: {req.responseCode}\n" +
                    $"- error: {req.error}\n" +
                    $"- body: {body}"
                );
                SetErrorText();
                yield break;
            }

            Debug.Log(
                $"[WeatherByLatLon] 요청 성공\n" +
                $"- responseCode: {req.responseCode}\n" +
                $"- body: {body}"
            );

            WeatherResponse data = null;
            try
            {
                data = JsonUtility.FromJson<WeatherResponse>(body);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[WeatherByLatLon] JSON 파싱 실패: " + e);
            }

            if (data == null || data.main == null)
            {
                Debug.LogWarning("[WeatherByLatLon] JSON 파싱 결과가 비정상입니다. main 이 null 입니다.");
                SetErrorText();
                yield break;
            }

            // 온도
            if (_tempText != null)
            {
                int t = Mathf.RoundToInt(data.main.temp);
                _tempText.text = $"{t}°C";
            }

            // 날씨 설명
            string iconCode = null;
            if (_weatherText != null)
            {
                string desc = "";
                if (data.weather != null && data.weather.Length > 0)
                {
                    desc = data.weather[0].description; // 예: "약간의 구름이 낀 하늘"
                    iconCode = data.weather[0].icon;    // 예: "02d"
                }

                _weatherText.text = string.IsNullOrEmpty(desc) ? "날씨 정보 없음" : desc;
            }

            // 아이콘 다운로드 및 적용
            if (_weatherIconImage != null && !string.IsNullOrEmpty(iconCode))
            {
                StartCoroutine(LoadWeatherIcon(iconCode));
            }
        }
    }

    private void SetErrorText()
    {
        if (_tempText != null)
            _tempText.text = "--°C";
        if (_weatherText != null)
            _weatherText.text = "날씨 정보 없음";

        if (_weatherIconImage != null)
            _weatherIconImage.enabled = false;
    }

    /// <summary>
    /// OpenWeather 아이콘 코드(예: "02d")로 아이콘 PNG를 받아와서 Image에 표시
    /// </summary>
    private IEnumerator LoadWeatherIcon(string iconCode)
    {
        if (string.IsNullOrEmpty(iconCode))
            yield break;

        // 2배 크기 아이콘 사용 (@2x)
        // string iconUrl = $"https://openweathermap.org/img/wn/{iconCode}@2x.png";
        string iconUrl = $"http://openweathermap.org/img/wn/{iconCode}@2x.png";
        Debug.Log("[WeatherByLatLon] Icon URL = " + iconUrl);

        using (UnityWebRequest req = UnityWebRequestTexture.GetTexture(iconUrl))
        {
#if UNITY_2020_1_OR_NEWER
            yield return req.SendWebRequest();
            bool hasError = (req.result != UnityWebRequest.Result.Success);
#else
            yield return req.SendWebRequest();
            bool hasError = (req.isNetworkError || req.isHttpError);
#endif

            if (hasError)
            {
                Debug.LogError("[WeatherByLatLon] 아이콘 다운로드 실패: " + req.error);
                yield break;
            }

            Texture2D tex = DownloadHandlerTexture.GetContent(req);
            if (tex == null)
            {
                Debug.LogError("[WeatherByLatLon] 아이콘 Texture2D null");
                yield break;
            }

            // Texture2D → Sprite 변환
            Sprite iconSprite = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f)
            );

            _weatherIconImage.sprite = iconSprite;
            _weatherIconImage.enabled = true;
        }
    }

    // ───────────────── JSON 파싱용 클래스들 ─────────────────

    [System.Serializable]
    private class WeatherResponse
    {
        public WeatherItem[] weather;
        public MainInfo main;
    }

    [System.Serializable]
    private class WeatherItem
    {
        public string main;
        public string description;
        public string icon;    // ← 아이콘 코드 (예: "02d")
    }

    [System.Serializable]
    private class MainInfo
    {
        public float temp;
    }
}
