using System.Collections;
using UnityEngine;

/// <summary>
/// 화면(패널)이 켜질 때 살짝 크게 시작해 제자리로 부드럽게 내려앉는 연출
/// - 페이드가 걷히는 동안 재생되어 화면이 툭 나타나지 않게 한다
/// - 크기만 바꾸며, 끝나거나 패널이 꺼지면 원래 크기로 정확히 되돌린다
/// - 촬영/인쇄 화면처럼 화면 좌표로 캡처하는 패널에는 붙이지 않는다
/// </summary>
[DisallowMultipleComponent]
public class PanelEntranceFx : MonoBehaviour
{
    [Header("Entrance Settings")]
    [Tooltip("시작 크기 비율 (1보다 커야 가장자리에 빈틈이 생기지 않음)")]
    [SerializeField, Range(1f, 1.1f)] private float _startScale = 1.035f;

    [Tooltip("제자리로 돌아오는 시간(초). 페이드가 걷히는 1초 안에 끝나게")]
    [SerializeField, Min(0.05f)] private float _duration = 0.75f;

    private Vector3 _baseScale = Vector3.one;
    private bool _hasBaseScale;
    private Coroutine _routine;

    private void OnEnable()
    {
        if (!_hasBaseScale)
        {
            _baseScale = transform.localScale;
            _hasBaseScale = true;
        }
        transform.localScale = _baseScale * _startScale;
        _routine = StartCoroutine(EntranceRoutine());
    }

    private void OnDisable()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
        if (_hasBaseScale) transform.localScale = _baseScale;
    }

    // ===== Coroutine =====

    private IEnumerator EntranceRoutine()
    {
        float t = 0f;
        while (t < _duration)
        {
            t += Time.unscaledDeltaTime;
            float n = Mathf.Clamp01(t / _duration);
            float k = 1f - Mathf.Pow(1f - n, 3f); // 끝으로 갈수록 느려짐
            transform.localScale = _baseScale * Mathf.Lerp(_startScale, 1f, k);
            yield return null;
        }
        transform.localScale = _baseScale;
        _routine = null;
    }
}
