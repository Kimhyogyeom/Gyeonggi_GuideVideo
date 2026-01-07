using UnityEngine;
using TMPro;

public class CurrentTimeText : MonoBehaviour
{
    [Header("시간 표시할 Text (TMP)")]
    [SerializeField] private TextMeshProUGUI _timeText;

    [Header("표시 포맷")]
    [Tooltip("HH:mm -> 24시간제 00:00 형식, hh:mm tt -> 12시간제 (AM/PM)")]
    [SerializeField] private string _timeFormat = "HH:mm";

    private void OnEnable()
    {
        // 처음 켜질 때 한 번 업데이트
        UpdateTime();
        // 1초마다 UpdateTime 호출
        InvokeRepeating(nameof(UpdateTime), 1f, 1f);
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(UpdateTime));
    }

    private void UpdateTime()
    {
        if (_timeText == null) return;

        System.DateTime now = System.DateTime.Now;
        _timeText.text = now.ToString(_timeFormat);
    }
}
