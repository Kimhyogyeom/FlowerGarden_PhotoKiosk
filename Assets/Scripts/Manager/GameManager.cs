using Unity.Barracuda;
using UnityEngine;

/// <summary>
/// 키오스크 상태 정의
/// - 전체 흐름: 결제 → 대기 → 프레임 선택 → 촬영 → 스티커 → 인쇄
/// </summary>
public enum KioskState
{
    Ready,              // 대기 화면 (시작/촬영 준비 상태) // 0-1

    Mode,               // 게임 모드 아니 프레임 모드 가로/세로

    Chroma,

    Select,             // 프레임/옵션 선택 화면          // 1-2

    Quantity,           // 수량                         // 2-3

    Payment,            // 결제                         // 3-4

    WaitingForPayment,  // 결제 대기 화면 (결제 진행 전 상태) // 4-5

    Guide,              // 촬영 안내 화면 (결제 완료 후, 촬영 전 안내)

    Filming,            // 사진 촬영 진행 중 상태

    CutWindow,          // 4컷 화면

    Sticker,            // 스티커 편집 화면

    Printing            // 인쇄 진행 중 상태
}

public enum KioskMode
{
    Hight,  // 세로 모드

    Width   // 가로 모드
}
/// <summary>
/// 키오스크 전체 흐름을 관리하는 GameManager
/// - 현재 상태를 저장하고, 상태 변경 시 로그 출력
/// - 전역에서 접근 가능한 싱글톤(Instance)으로 사용
/// </summary>
public class GameManager : MonoBehaviour
{
    /// <summary>
    /// 전역에서 접근하는 GameManager 인스턴스
    /// </summary>
    public static GameManager Instance { get; private set; }

    [SerializeField]
    private KioskState _currentState = KioskState.WaitingForPayment; // 현재 키오스크 상태

    [SerializeField]
    private KioskMode _currentMode = KioskMode.Hight;   // 키오스크 모드
    /// <summary>
    /// 현재 키오스크 상태 읽기 전용 프로퍼티
    /// </summary>
    public KioskState CurrentState => _currentState;
    /// <summary>
    /// 현재 키오스크 모드 읽기 전용 프로퍼티
    /// </summary>
    public KioskMode CurrentMode => _currentMode;

    /// <summary>
    /// 현재 손님의 결제 완료 여부 (승인 시 true, Ready 화면으로 돌아가면 false)
    /// </summary>
    public bool IsPaid { get; private set; }

    /// <summary>
    /// 현재 손님의 결제 ID (인쇄 실패 안내/로그 대조용)
    /// </summary>
    public string PaidId { get; private set; } = string.Empty;

    /// <summary>
    /// 결제 승인 직후 호출
    /// </summary>
    public void MarkPaid(string paymentId)
    {
        IsPaid = true;
        PaidId = paymentId;
    }

    /// <summary>
    /// 모드 변경 시 호출되는 이벤트
    /// </summary>
    public static event System.Action<KioskMode> OnModeChanged;

#pragma warning disable CS0414
    [Range(1f, 30f)]
    [Header("TimeScale Value")]
    [Tooltip("기본 : 1, 최대 : 10 (테스트용 타임스케일 조절)")]
    [SerializeField] private float _timeScale = 1.0f;
#pragma warning restore CS0414

    [Header("Timer Settings")]
    [Tooltip("촬영 완료 → 포토 셀렉트 전환 타이머 (초)")]
    public int _filmingToPhotoSelectTimer = 60;

    [Tooltip("포토 셀렉트 → 프린트 전환 타이머 (초)")]
    public int _photoSelectToPrintTimer = 60;

    [Tooltip("프린트 → Ready 초기화 타이머 (초)")]
    public int _printToSuccessTimer = 10;

    private void Awake()
    {
        // 싱글톤 보장: 이미 다른 인스턴스가 있으면 자신을 파괴
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 여러 씬을 쓴다면 주석 해제해서 유지할 수도 있음
        // DontDestroyOnLoad(gameObject); 

        // ─────────────────────────────────────────────────────────
        // 테스트용: 게임 전체 타임스케일 초기화
        Time.timeScale = _timeScale;
        // Debug.Log($"TimeScale {Time.timeScale}");
        // ─────────────────────────────────────────────────────────
    }

    /// <summary>
    /// 키오스크 상태 변경
    /// - 내부 상태를 갱신하고, 디버그 로그로 상태 전환을 출력
    /// </summary>
    /// <param name="newState">변경할 상태</param>
    public void SetState(KioskState newState)
    {
        _currentState = newState;
        if (newState == KioskState.Ready)
        {
            IsPaid = false;
            PaidId = string.Empty;
        }
        // Debug.Log($"[KIOSK] State -> {newState}");

        if (newState == KioskState.Ready)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowReady);
        }
        else if (newState == KioskState.Mode)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowModeSound);
        }
        else if (newState == KioskState.Select)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowSelectSound);
        }
        else if (newState == KioskState.Chroma)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowChromaSound);
        }
        else if (newState == KioskState.Quantity)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowQuantitySound);
        }
        else if (newState == KioskState.Payment)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowPayment);
        }
        else if (newState == KioskState.Filming)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowCameraStartSound);
        }
        else if (newState == KioskState.CutWindow)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowPhotoSelectSound);
        }
        else if (newState == KioskState.Sticker)
        {
            // TODO: 스티커 사운드 추가 필요 시
            // SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowStickerSound);
        }
        else if (newState == KioskState.Printing)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowPrintSound);
        }
    }
    public void SetMode(KioskMode newMode)
    {
        _currentMode = newMode;
        OnModeChanged?.Invoke(newMode);
        // Debug.Log($"[KIOSK] Mode -> {newMode}");
    }

    /// <summary>
    /// 현재 상태가 특정 상태인지 확인하는 헬퍼
    /// </summary>
    /// <param name="state">비교할 상태</param>
    /// <returns>현재 상태가 인자로 넘긴 상태와 같으면 true</returns>
    public bool Is(KioskState state) => _currentState == state;

    /// <summary>
    /// 얘는 Mode임
    /// </summary>
    /// <param name="mode"></param>
    /// <returns></returns>
    public bool Is(KioskMode mode) => _currentMode == mode;
}
