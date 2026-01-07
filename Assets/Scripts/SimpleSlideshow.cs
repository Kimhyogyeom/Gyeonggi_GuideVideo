using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 외부 폴더(PNG/JPG)를 읽어서
/// - 일정 시간마다 슬라이드 자동 전환
/// - 일정 시간마다 폴더 내용 다시 읽기
/// - 폴더 읽기 실패 시 이전 이미지를 유지 (화면 안죽게)
/// - 외부 설정 파일(GuideConfig.txt)로 슬라이드 시간(초) 조절
/// </summary>
public class SafeSlideshow : MonoBehaviour
{
    [Header("Folder Settings")]
    [Tooltip("이미지가 들어있는 폴더 경로.\n상대경로면 실행파일 위치 기준 (예: GuideImages)")]
    [SerializeField] private string _folderPath = "GuideImages";

    [Header("UI Target")]
    [SerializeField] private RawImage _targetImage;

    [Header("Slide Settings")]
    [Tooltip("기본 슬라이드 시간(초). 설정 파일이 없거나 잘못된 경우 이 값 사용")]
    [SerializeField] private float _slideDuration = 5f;      // 한 장당 표시 시간(초)

    [Tooltip("폴더 다시 읽는 주기(초)")]
    [SerializeField] private float _reloadInterval = 5f;     // 폴더 스캔 주기

    [Header("External Config (SlideDuration)")]
    [Tooltip("외부 설정 파일을 사용할지 여부")]
    [SerializeField] private bool _useExternalConfig = true;

    [Tooltip("슬라이드 시간을 읽어올 설정 파일 이름 (exe와 같은 폴더 기준)")]
    [SerializeField] private string _configFileName = "GuideConfig.txt";

    [Tooltip("슬라이드 시간 최소/최대 값 (초)")]
    [SerializeField] private float _minSlideDuration = 1f;
    [SerializeField] private float _maxSlideDuration = 120f;

    [Tooltip("설정 파일을 다시 확인하는 주기(초)")]
    [SerializeField] private float _configCheckInterval = 5f;

    // 내부용
    private readonly List<Texture2D> _textures = new List<Texture2D>();
    private int _currentIndex = 0;

    private float _slideTimer = 0f;
    private float _reloadTimer = 0f;

    private string _resolvedFolderPath = "";
    private string _configFilePath = "";
    private float _configTimer = 0f;
    private float _lastConfigValue = -1f;

    private void Start()
    {
        // 1) 폴더 경로 세팅 + 폴더 없으면 생성
        ResolveFolderPath();
        EnsureFolderExists();

        // 2) 설정 파일 경로 세팅 + 처음 한 번 읽기
        ResolveConfigPath();
        if (_useExternalConfig)
        {
            LoadSlideDurationFromConfig();
        }

        // 3) 이미지 로드
        ReloadImagesSafe();
        ShowCurrent();
    }

    private void Update()
    {
        // ─ 슬라이드 전환 ─
        if (_textures.Count > 0)
        {
            _slideTimer += Time.deltaTime;
            if (_slideTimer >= _slideDuration)
            {
                _slideTimer = 0f;
                NextImage();
            }
        }

        // ─ 폴더 다시 읽기 ─
        _reloadTimer += Time.deltaTime;
        if (_reloadTimer >= _reloadInterval)
        {
            _reloadTimer = 0f;
            ReloadImagesSafe();
        }

        // ─ 설정 파일 다시 읽기 ─
        if (_useExternalConfig)
        {
            _configTimer += Time.deltaTime;
            if (_configTimer >= _configCheckInterval)
            {
                _configTimer = 0f;
                LoadSlideDurationFromConfig();
            }
        }
    }

    // ==========================
    // 경로 관련
    // ==========================
    private void ResolveFolderPath()
    {
        string path = _folderPath;

        if (!Path.IsPathRooted(path))
        {
            // Application.dataPath:
            // - 에디터: 프로젝트/Assets
            // - 빌드:   exe폴더/프로젝트명_Data
            string basePath = Application.dataPath;
            basePath = Path.GetFullPath(Path.Combine(basePath, "..")); // 한 단계 위 (프로젝트 루트 또는 exe 폴더)
            path = Path.Combine(basePath, path);
        }

        _resolvedFolderPath = path;
        Debug.Log($"[SafeSlideshow] Image folder path = {_resolvedFolderPath}");
    }

    private void EnsureFolderExists()
    {
        if (string.IsNullOrEmpty(_resolvedFolderPath)) return;

        if (!Directory.Exists(_resolvedFolderPath))
        {
            Directory.CreateDirectory(_resolvedFolderPath);
            Debug.Log($"[SafeSlideshow] 폴더가 없어 새로 생성했습니다: {_resolvedFolderPath}");
        }
    }

    private void ResolveConfigPath()
    {
        string basePath = Application.dataPath;
        basePath = Path.GetFullPath(Path.Combine(basePath, "..")); // exe 있는 폴더
        _configFilePath = Path.Combine(basePath, _configFileName);
        Debug.Log($"[SafeSlideshow] Config path = {_configFilePath}");
    }

    // ==========================
    // 설정 파일 읽기
    // ==========================
    private void LoadSlideDurationFromConfig()
    {
        try
        {
            if (!File.Exists(_configFilePath))
            {
                // 설정 파일 자동 생성 (설명 포함)
                string configContent =
                    $"# 슬라이드쇼 설정 파일\n" +
                    $"# 실행 중에도 변경 가능 (최대 5초 후 반영)\n" +
                    $"#\n" +
                    $"# SlideDuration: 슬라이드 전환 시간 (초)\n" +
                    $"#   - 최소: {_minSlideDuration}초\n" +
                    $"#   - 최대: {_maxSlideDuration}초\n" +
                    $"#   - 소수점 가능 (예: 2.5)\n" +
                    $"\n" +
                    $"SlideDuration = {_slideDuration}";
                File.WriteAllText(_configFilePath, configContent);
                Debug.Log($"[SafeSlideshow] 설정 파일 생성됨: {_configFilePath}");
                return;
            }

            string text = File.ReadAllText(_configFilePath).Trim();

            if (string.IsNullOrEmpty(text))
            {
                Debug.LogWarning("[SafeSlideshow] 설정 파일이 비어있습니다. 기존 슬라이드 시간 유지.");
                return;
            }

            // "SlideDuration=5" 같은 형식도 허용
            string valuePart = text;
            int eqIndex = text.IndexOf('=');
            if (eqIndex >= 0 && eqIndex < text.Length - 1)
            {
                valuePart = text.Substring(eqIndex + 1).Trim();
            }

            // 소수점 포함 숫자 파싱 (영문/로컬 구분 둘 다 시도)
            float seconds;
            bool parsed =
                float.TryParse(valuePart,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out seconds) ||
                float.TryParse(valuePart, out seconds);

            if (!parsed)
            {
                Debug.LogWarning($"[SafeSlideshow] 설정 파일 파싱 실패, 내용: '{text}'. 기존 슬라이드 시간 유지.");
                return;
            }

            seconds = Mathf.Clamp(seconds, _minSlideDuration, _maxSlideDuration);

            // 값이 같으면 스킵
            if (Mathf.Approximately(seconds, _lastConfigValue))
            {
                return;
            }
            _lastConfigValue = seconds;
            _slideDuration = seconds;

            Debug.Log($"[SafeSlideshow] 설정 파일에서 슬라이드 시간 변경: {_slideDuration}초");
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[SafeSlideshow] 설정 파일 읽기 오류, 기존 슬라이드 시간 유지: {ex}");
        }
    }

    // ==========================
    // 이미지 로드
    // ==========================
    private void ReloadImagesSafe()
    {
        if (string.IsNullOrEmpty(_resolvedFolderPath)) return;

        if (!Directory.Exists(_resolvedFolderPath))
        {
            Debug.LogWarning($"[SafeSlideshow] 폴더를 찾을 수 없습니다: {_resolvedFolderPath}");
            ClearTextures();
            ShowCurrent();
            return;
        }

        List<Texture2D> newTextures = new List<Texture2D>();

        try
        {
            var files = new List<string>();
            files.AddRange(Directory.GetFiles(_resolvedFolderPath, "*.png", SearchOption.TopDirectoryOnly));
            files.AddRange(Directory.GetFiles(_resolvedFolderPath, "*.jpg", SearchOption.TopDirectoryOnly));
            files.AddRange(Directory.GetFiles(_resolvedFolderPath, "*.jpeg", SearchOption.TopDirectoryOnly));

            files.Sort(); // 이름순 정렬

            foreach (var file in files)
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(file);

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(bytes))
                    {
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.filterMode = FilterMode.Bilinear;
                        newTextures.Add(tex);
                    }
                    else
                    {
                        Debug.LogWarning($"[SafeSlideshow] 이미지 로드 실패: {file}");
                        Object.Destroy(tex);
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[SafeSlideshow] 파일 읽기 오류: {file}\n{ex}");
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[SafeSlideshow] 폴더 스캔 중 오류 발생, 이전 이미지 유지: {ex}");
            return;
        }

        // 여기까지 왔으면 폴더 읽기는 정상적으로 끝난 것

        if (newTextures.Count == 0)
        {
            ClearTextures();
            _currentIndex = 0;
            ShowCurrent();
            Debug.Log("[SafeSlideshow] 이미지가 없습니다. 화면을 비웁니다.");
            return;
        }

        ClearTextures();
        _textures.AddRange(newTextures);

        if (_currentIndex >= _textures.Count)
            _currentIndex = 0;

        Debug.Log($"[SafeSlideshow] 이미지 로드 완료: {_textures.Count}장");
        ShowCurrent();
    }

    private void ClearTextures()
    {
        foreach (var tex in _textures)
        {
            if (tex != null)
                Object.Destroy(tex);
        }
        _textures.Clear();
    }

    // ==========================
    // 표시 / 슬라이드 전환
    // ==========================
    private void ShowCurrent()
    {
        if (_targetImage == null)
        {
            Debug.LogWarning("[SafeSlideshow] Target RawImage가 설정되지 않았습니다.");
            return;
        }

        if (_textures.Count == 0)
        {
            _targetImage.texture = null;
            return;
        }

        _targetImage.texture = _textures[_currentIndex];
        // 필요하면 비율 맞추기
        // _targetImage.SetNativeSize();
    }

    private void NextImage()
    {
        if (_textures.Count == 0) return;

        _currentIndex++;
        if (_currentIndex >= _textures.Count)
            _currentIndex = 0;

        ShowCurrent();
    }
}
