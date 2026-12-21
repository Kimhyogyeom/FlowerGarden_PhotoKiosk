using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 홈 버튼 클릭시 제어할 스크립트
/// </summary>
public class HomAndBackButtonCtrl : MonoBehaviour
{
    [Header("Component")]
    [SerializeField] private FadeAnimationCtrl _fadeAnimationCtrl;  // 페이드ㅡ 애니메이션 컨트롤러


    [Header("Object Settings commonness")]
    [SerializeField] private GameObject[] _currentPanel;  // 숨길 패널들

    [Header("Object Settings - Mode")]
    [SerializeField] private Button _modBackButton;    // 뒤로가기 버튼
    [SerializeField] private Button _modHomeButton;    // 홈 버튼
    [SerializeField] private GameObject _modChangePanel;     // 오픈할 패널 


    [Header("Object Settings - Select")]
    [SerializeField] private Button _selBackButton;    // 뒤로가기 버튼
    [SerializeField] private Button _selHomeButton;    // 홈 버튼
    [SerializeField] private GameObject _selChangePanel;     // 오픈할 패널 


    // ──────────────────────────────────────────────────────────────────────────추가
    [Header("Object Settings - Chroma Key")]
    [SerializeField] private Button _chrBackButton;    // 뒤로가기 버튼
    [SerializeField] private Button _chrHomeButton;    // 홈 버튼
    [SerializeField] private GameObject _chrChangePanel;     // 오픈할 패널 
    // ──────────────────────────────────────────────────────────────────────────추가

    [Header("Object Settings - Filming")]
    [SerializeField] private Button _filBackButton;    // 뒤로가기 버튼
    [SerializeField] private Button _filHomeButton;    // 홈 버튼
    [SerializeField] private GameObject _filChangePanel;     // 오픈할 패널 (Select 패널)

    [Header("Object Settings - Quantity")]
    [SerializeField] private Button _quaBackButton;
    [SerializeField] private Button _quaHomeButton;    // 홈 버튼
    [SerializeField] private GameObject _quaChangePanel;     // 오픈할 패널

    [Header("Object Settings - Payment}")]
    [SerializeField] private Button _payBackButton;
    [SerializeField] private Button _payHomeButton;    // 홈 버튼
    [SerializeField] private GameObject _payChangePanel;     // 오픈할 패널

    [Header("Reset Controller")]
    [SerializeField] private FilmingPanelCtrl _filmingPanelCtrl;  // 촬영 패널 리셋용

    /// <summary>
    /// 카드 승인 응답 대기 중이거나 이미 결제된 상태면 화면을 벗어나지 못하게 막는다
    /// (승인만 되고 촬영을 못 하거나, 결제 화면이 다시 뜨는 문제 방지)
    /// </summary>
    private static bool IsLeaveBlocked(string buttonName)
    {
        if (!PaymentHttpTester.IsCardRequesting && !GameManager.Instance.IsPaid) return false;

        KioskTrace.Write("NAV", $"{buttonName} 무시 (승인대기={PaymentHttpTester.IsCardRequesting}, 결제완료={GameManager.Instance.IsPaid})");
        return true;
    }

    /// <summary>
    /// 촬영 화면 홈 버튼 표시 여부 (결제 후 촬영 중에는 숨김)
    /// </summary>
    public void SetFilmingHomeVisible(bool visible)
    {
        if (_filHomeButton != null) _filHomeButton.gameObject.SetActive(visible);
    }

    void Awake()
    {
        // [Mode]
        if (_modHomeButton != null) _modHomeButton.onClick.AddListener(OnHomeButtonClickMod);
        if (_modBackButton != null) _modBackButton.onClick.AddListener(OnBackButtonClickMod);

        // [Select]
        if (_selHomeButton != null) _selHomeButton.onClick.AddListener(OnHomeButtonClickSel);
        if (_selBackButton != null) _selBackButton.onClick.AddListener(OnBackButtonClickSel);

        // [Filming]
        if (_filHomeButton != null) _filHomeButton.onClick.AddListener(OnHomeButtonClickFil);
        if (_filBackButton != null) _filBackButton.onClick.AddListener(OnBackButtonClickFil);

        // [Quantity]
        if (_quaHomeButton != null) _quaHomeButton.onClick.AddListener(OnHomeButtonClickQUan);
        if (_quaBackButton != null) _quaBackButton.onClick.AddListener(OnBackButtonClickQUan);

        // [ChromaKey]
        if (_chrHomeButton != null) _chrHomeButton.onClick.AddListener(OnHomeButtonClickChr);
        if (_chrBackButton != null) _chrBackButton.onClick.AddListener(OnBackButtonClickQChr);

        // [payment]
        if (_payHomeButton != null) _payHomeButton.onClick.AddListener(OnHomeButtonClickPay);
        if (_payBackButton != null) _payBackButton.onClick.AddListener(OnBackButtonClickQPay);
    }
    /// <summary>
    /// 외부에서 호출할 오브젝트 활성 및 비활성화 함수 홈으로가긔
    /// </summary>
    public void ObjectsActiveCtrlReset()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _modChangePanel.SetActive(true);
        GameManager.Instance.SetState(KioskState.Ready);

        // 촬영 버튼 상태 리셋 (결제 화면에서 홈으로 갈 때 버튼 비활성화 문제 해결)
        if (_filmingPanelCtrl != null)
            _filmingPanelCtrl.ResetFilming();
    }

    // ========================================Mode
    /// <summary>
    /// Mode 홈 버튼 누르면 실행될 함수
    /// </summary>
    private void OnHomeButtonClickMod()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.HomeFromMode)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    /// <summary>
    /// Mode 백 버튼 누르면 실행될 함수
    /// </summary>
    private void OnBackButtonClickMod()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.BackFromMode)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    public void ObjectsActiveCtrlMod()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _modChangePanel.SetActive(true);
        GameManager.Instance.SetState(KioskState.Ready);
    }
    // ========================================Mode


    // ========================================Select
    /// <summary>
    /// Select 홈 버튼 누르면 실행될 함수
    /// </summary>
    private void OnHomeButtonClickSel()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.HomeFromSelect)) return;
        GameManager.Instance.SetState(KioskState.Ready);
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    /// <summary>
    /// Select 백 버튼 누르면 실행될 함수
    /// </summary>
    private void OnBackButtonClickSel()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.BackFromSelect)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    public void ObjectsActiveCtrlSel()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _selChangePanel.SetActive(true);
        GameManager.Instance.SetState(KioskState.Mode);
    }
    // ========================================Select


    // ========================================Filming
    /// <summary>
    /// Filming 홈 버튼 누르면 실행될 함수
    /// </summary>
    private void OnHomeButtonClickFil()
    {
        if (IsLeaveBlocked("촬영 홈")) return;
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.HomeFromSelect)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    /// <summary>
    /// Filming 백 버튼 누르면 실행될 함수
    /// </summary>
    private void OnBackButtonClickFil()
    {
        if (IsLeaveBlocked("촬영 뒤로가기")) return;
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.BackFromFilming)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    public void ObjectsActiveCtrlFil()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _filChangePanel.SetActive(true);
        GameManager.Instance.SetState(KioskState.Select);
    }
    // ========================================Filming


    // ========================================Quantity
    /// <summary>
    /// Quantity 홈 버튼 누르면 실행될 함수
    /// </summary>
    private void OnHomeButtonClickQUan()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.HomeFromQuantity)) return;
        GameManager.Instance.SetState(KioskState.Ready);
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    /// <summary>
    /// Quantity 백 버튼 누르면 실행될 함수
    /// </summary>
    private void OnBackButtonClickQUan()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.BackFromQuantity)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    public void ObjectsActiveCtrlQua()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _quaChangePanel.SetActive(true);
        // [크로마키 임시 비활성화] Select로 변경
        GameManager.Instance.SetState(KioskState.Select);
    }
    // ========================================Quantity


    // ========================================Payment
    /// <summary>
    /// Payment 홈 버튼 누르면 실행될 함수
    /// </summary>
    private void OnHomeButtonClickPay()
    {
        if (IsLeaveBlocked("결제 홈")) return;
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.HomeFromPayment)) return;
        GameManager.Instance.SetState(KioskState.Ready);
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    /// <summary>
    /// Payment 백 버튼 누르면 실행될 함수
    /// </summary>
    private void OnBackButtonClickQPay()
    {
        if (IsLeaveBlocked("결제 뒤로가기")) return;
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.BackFromPayment)) return;
    }
    public void ObjectsActiveCtrlPay()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _payChangePanel.SetActive(true);
        // Payment → Filming(촬영 버튼 대기) 복귀
        GameManager.Instance.SetState(KioskState.Filming);
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    // ========================================Payment


    // ========================================Chroma Key
    /// <summary>
    /// Chroma Key 홈 버튼 누르면 실행될 함수
    /// </summary>
    private void OnHomeButtonClickChr()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.HomeFromChromaKey)) return;
        GameManager.Instance.SetState(KioskState.Ready);
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    /// <summary>
    /// Chroma Key 백 버튼 누르면 실행될 함수
    /// </summary>
    private void OnBackButtonClickQChr()
    {
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.BackFromChromaKey)) return;
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }
    public void ObjectsActiveCtrlChr()
    {
        foreach (var item in _currentPanel)
        {
            item.gameObject.SetActive(false);
        }
        _chrChangePanel.SetActive(true);
        GameManager.Instance.SetState(KioskState.Select);
    }
    // ========================================Chroma Key
}
