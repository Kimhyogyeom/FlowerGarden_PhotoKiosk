using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 버튼을 누르는 동안 살짝 작아지고, 떼면 살짝 튕기며 돌아오는 눌림 효과
/// - 보이는 것만 바꾸고 클릭 처리에는 관여하지 않는다
/// - 작아진 만큼 터치 영역(raycastPadding)을 넓혀, 가장자리를 눌러도 클릭이 빠지지 않게 한다
/// </summary>
[DisallowMultipleComponent]
public class ButtonPressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [Header("Press Settings")]
    [Tooltip("누르고 있을 때 크기 비율")]
    [SerializeField, Range(0.85f, 1f)] private float _pressedScale = 0.95f;

    [Tooltip("작아지는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _pressDuration = 0.07f;

    [Tooltip("돌아오는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _releaseDuration = 0.22f;

    [Header("Idle Breath (주요 버튼)")]
    [Tooltip("누를 수 있는 동안 천천히 숨 쉬듯 커졌다 작아지기")]
    [SerializeField] private bool _idleBreath;

    [Tooltip("가장 커질 때 늘어나는 비율 (1보다 커지기만 해서 터치 영역이 줄지 않음)")]
    [SerializeField, Range(0f, 0.1f)] private float _breathAmount = 0.035f;

    [Tooltip("한 번 숨 쉬는 시간(초)")]
    [SerializeField, Min(0.3f)] private float _breathPeriod = 2.2f;

    private const float BreathFadeSeconds = 0.4f;

    private Selectable _selectable;
    private Vector3 _baseScale = Vector3.one;
    private bool _isAnimating;
    private float _currentRatio = 1f;
    private Coroutine _routine;
    private float _breathTime;
    private float _breathWeight;

    private Graphic[] _raycastGraphics;
    private Vector4[] _basePaddings;

    private void Awake()
    {
        _selectable = GetComponent<Selectable>();
        // 버튼 크기를 바꾸는 다른 스크립트가 없으므로 처음 크기를 기준으로 고정
        _baseScale = transform.localScale;
    }

    private void OnDisable()
    {
        // 누른 채로 화면이 바뀌어도 다음에 켜질 때 원래 크기로
        ResetImmediately();
        _breathWeight = 0f;
        _breathTime = 0f;
        if (_idleBreath) ApplyRatio(1f);
    }

    private void Update()
    {
        if (!_idleBreath) return;

        // 누르는 중이거나 누를 수 없는 버튼은 숨쉬기를 서서히 멈춘다 (튀지 않게)
        bool canBreathe = !_isAnimating && (_selectable == null || _selectable.IsInteractable());
        float dt = Time.unscaledDeltaTime;
        _breathWeight = Mathf.MoveTowards(_breathWeight, canBreathe ? 1f : 0f, dt / BreathFadeSeconds);
        _breathTime += dt;
        if (_isAnimating) return;

        float wave = 0.5f - 0.5f * Mathf.Cos(_breathTime * Mathf.PI * 2f / _breathPeriod);
        _currentRatio = 1f + _breathAmount * _breathWeight * wave;
        transform.localScale = _baseScale * _currentRatio;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (_selectable != null && !_selectable.IsInteractable()) return;

        if (!_isAnimating) CacheRaycastGraphics();
        _breathWeight = 0f;
        Play(_pressedScale, _pressDuration, false);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_isAnimating) return;
        Play(1f, _releaseDuration, true);
    }

    private void Play(float target, float duration, bool overshoot)
    {
        if (!isActiveAndEnabled) return;
        if (_routine != null) StopCoroutine(_routine);
        _isAnimating = true;
        _routine = StartCoroutine(ScaleRoutine(_currentRatio, target, duration, overshoot));
    }

    private void ResetImmediately()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
        if (!_isAnimating) return;
        ApplyRatio(1f);
        RestorePaddings();
        _isAnimating = false;
    }

    private void CacheRaycastGraphics()
    {
        _raycastGraphics = GetComponentsInChildren<Graphic>();
        _basePaddings = new Vector4[_raycastGraphics.Length];
        for (int i = 0; i < _raycastGraphics.Length; i++)
            _basePaddings[i] = _raycastGraphics[i].raycastPadding;
    }

    private void ApplyRatio(float ratio)
    {
        _currentRatio = ratio;
        transform.localScale = _baseScale * ratio;
        if (_raycastGraphics == null) return;

        // 작아진 만큼 터치 영역을 바깥으로 넓혀 화면상 터치 영역을 그대로 유지
        float grow = ratio < 1f ? (1f / ratio - 1f) * 0.5f : 0f;
        for (int i = 0; i < _raycastGraphics.Length; i++)
        {
            Graphic g = _raycastGraphics[i];
            if (g == null) continue;
            Vector2 size = g.rectTransform.rect.size;
            float px = size.x * grow, py = size.y * grow;
            g.raycastPadding = _basePaddings[i] - new Vector4(px, py, px, py);
        }
    }

    private void RestorePaddings()
    {
        if (_raycastGraphics == null) return;
        for (int i = 0; i < _raycastGraphics.Length; i++)
            if (_raycastGraphics[i] != null) _raycastGraphics[i].raycastPadding = _basePaddings[i];
        _raycastGraphics = null;
    }

    // ===== Coroutine =====

    private IEnumerator ScaleRoutine(float from, float to, float duration, bool overshoot)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float n = Mathf.Clamp01(t / duration);
            float k = overshoot ? EaseOutBack(n) : 1f - (1f - n) * (1f - n);
            ApplyRatio(Mathf.LerpUnclamped(from, to, k));
            yield return null;
        }
        ApplyRatio(to);
        _routine = null;

        if (to >= 1f)
        {
            RestorePaddings();
            _isAnimating = false;
        }
    }

    // 끝에서 살짝 넘쳤다 돌아오는 곡선 (넘침 약 2%)
    private static float EaseOutBack(float n)
    {
        const float c1 = 0.9f;
        const float c3 = c1 + 1f;
        float m = n - 1f;
        return 1f + c3 * m * m * m + c1 * m * m;
    }
}
