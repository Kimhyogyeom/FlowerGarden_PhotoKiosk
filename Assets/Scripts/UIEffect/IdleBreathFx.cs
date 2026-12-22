using UnityEngine;

/// <summary>
/// 누를 수 없는 그림(예: 대기 화면 "시작" 이미지)이 천천히 숨 쉬듯 커졌다 작아지는 연출
/// - 크기만 바꾸며 꺼지면 원래 크기로 되돌린다
/// - 버튼에는 ButtonPressFx의 Idle Breath를 쓴다 (두 효과가 크기를 동시에 바꾸지 않게)
/// </summary>
[DisallowMultipleComponent]
public class IdleBreathFx : MonoBehaviour
{
    [Header("Breath Settings")]
    [Tooltip("가장 커질 때 늘어나는 비율")]
    [SerializeField, Range(0f, 0.15f)] private float _amount = 0.04f;

    [Tooltip("한 번 숨 쉬는 시간(초)")]
    [SerializeField, Min(0.3f)] private float _period = 2.2f;

    private Vector3 _baseScale = Vector3.one;
    private float _time;

    private void Awake()
    {
        _baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        _time = 0f;
    }

    private void OnDisable()
    {
        transform.localScale = _baseScale;
    }

    private void Update()
    {
        _time += Time.unscaledDeltaTime;
        float wave = 0.5f - 0.5f * Mathf.Cos(_time * Mathf.PI * 2f / _period);
        transform.localScale = _baseScale * (1f + _amount * wave);
    }
}
