using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 시간초 숫자가 바뀔 때마다 "통" 하고 커졌다 돌아오는 연출
/// - 숫자를 바꾸는 쪽 코드는 그대로 두고, 글자가 바뀐 것만 보고 반응한다
/// - 마지막 몇 초는 색을 바꾸고 더 크게 튀어 남은 시간을 알린다
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class TimerTextPopFx : MonoBehaviour
{
    [Header("Pop Settings")]
    [Tooltip("숫자가 바뀔 때 최대 크기 비율")]
    [SerializeField, Range(1f, 1.8f)] private float _popScale = 1.3f;

    [Tooltip("커졌다가 제자리로 돌아오는 시간(초)")]
    [SerializeField, Min(0.05f)] private float _popDuration = 0.45f;

    [Header("Warning Settings")]
    [Tooltip("마지막 몇 초에 경고 연출을 할지")]
    [SerializeField] private bool _useWarning = true;

    [SerializeField, Min(1)] private int _warningSeconds = 5;

    [SerializeField] private Color _warningColor = new Color(1f, 0.25f, 0.25f, 1f);

    [SerializeField, Range(1f, 1.8f)] private float _warningPopScale = 1.45f;

    private TMP_Text _text;
    private string _lastText;
    private Vector3 _baseScale = Vector3.one;
    private Color _baseColor;
    private bool _isWarning;
    private Coroutine _routine;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
        _baseScale = transform.localScale;
        _baseColor = _text.color;
    }

    private void OnEnable()
    {
        // 화면이 켜질 때 이미 있던 숫자에는 반응하지 않는다
        _lastText = _text.text;
    }

    private void OnDisable()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
        transform.localScale = _baseScale;
        SetWarning(false);
    }

    private void LateUpdate()
    {
        string current = _text.text;
        if (current == _lastText) return;
        _lastText = current;

        bool hasSeconds = int.TryParse(current.Trim(), out int seconds);
        bool warning = _useWarning && hasSeconds && seconds > 0 && seconds <= _warningSeconds;
        SetWarning(warning);

        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(PopRoutine(warning ? _warningPopScale : _popScale));
    }

    private void SetWarning(bool on)
    {
        if (!_useWarning || _isWarning == on) return;
        _isWarning = on;
        _text.color = on ? _warningColor : _baseColor;
    }

    // ===== Coroutine =====

    private IEnumerator PopRoutine(float peak)
    {
        // 앞 20%: 빠르게 커짐, 나머지: 살짝 튕기며 제자리로
        float growTime = _popDuration * 0.2f;
        float settleTime = _popDuration - growTime;
        float t = 0f;

        while (t < growTime)
        {
            t += Time.unscaledDeltaTime;
            float n = Mathf.Clamp01(t / growTime);
            transform.localScale = _baseScale * Mathf.Lerp(1f, peak, 1f - (1f - n) * (1f - n));
            yield return null;
        }

        t = 0f;
        while (t < settleTime)
        {
            t += Time.unscaledDeltaTime;
            float n = Mathf.Clamp01(t / settleTime);
            transform.localScale = _baseScale * Mathf.LerpUnclamped(peak, 1f, EaseOutBack(n));
            yield return null;
        }

        transform.localScale = _baseScale;
        _routine = null;
    }

    private static float EaseOutBack(float n)
    {
        const float c1 = 1.5f;
        const float c3 = c1 + 1f;
        float m = n - 1f;
        return 1f + c3 * m * m * m + c1 * m * m;
    }
}
