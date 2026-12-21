using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// - 카메라 윈도우의 "다음" 버튼 클릭 시:
///   - 현재 패널 닫고, 다음 패널 열기
///   - StepCountdownUI가 찍어둔 사진을 8개 버튼의 Image에 1:1 매핑
/// - 각 버튼을 클릭하면:
///   - 버튼 하위의 선택 마커(SelectedMark) ON/OFF
///   - 선택된 사진을 메인 4칸에 "고정 슬롯 방식"으로 배치
///   - 선택 개수 텍스트: 0/4, 1/4 ... 업데이트
///   - 현재 프레임 색에 해당하는 Print 슬롯 배열에 최종 4장 복사
///   - KioskMode.Hight / KioskMode.Width 에 따라 다른 프레임 세트(red/blue/black vs redWidth/blueWidth/blackWidth) + 버튼 세트 사용
/// </summary>
public class CapturedPhotoPanelCtrl : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────

    [Header("Setting Component")]
    [SerializeField] private CountdownTimer _countdownTimer;
    [SerializeField] private FadeAnimationCtrl _fadeAnimationCtrl;
    [SerializeField] private PhotoFrameSelectCtrl _photoFrameSelectCtrl;
    // ──────────────────────────────────────────────────────────────────────

    [Header("Panels")]
    [Tooltip("현재 열려있는 패널(닫힐 패널)")]
    [SerializeField] private GameObject _currentPanel;

    [Tooltip("새로 열릴 패널(8개 버튼이 있는 패널)")]
    [SerializeField] private GameObject _nextPanel;

    [Header("Reference")]
    [Tooltip("촬영 & 캡처를 담당하는 StepCountdownUI")]
    [SerializeField] private StepCountdownUI _stepCountdownUI;

    // ──────────────────────────────────────────────────────────────────────
    // 버튼 세트: Hight / Width 별로 분리
    // ──────────────────────────────────────────────────────────────────────
    [Header("Target Buttons (Hight Mode)")]
    [Tooltip("세로(Hight) 모드에서 사용하는 사진 선택 버튼들")]
    [SerializeField] private Button[] _photoButtonsHight; // 8개 예상

    [Header("Target Buttons (Width Mode)")]
    [Tooltip("가로(Width) 모드에서 사용하는 사진 선택 버튼들")]
    [SerializeField] private Button[] _photoButtonsWidth; // 8개 예상

    [Header("Selection Marker Settings")]
    [Tooltip("버튼 하위에서 선택 마커로 사용할 자식 오브젝트 이름")]
    [SerializeField] private string _selectionChildName = "SelectedMark";

    // ──────────────────────────────────────────────────────────────────────
    // 세로(Hight) 모드용 프레임/메인 이미지/인쇄용 이미지
    // ──────────────────────────────────────────────────────────────────────
    [Header("Main Preview Images (Hight Mode)")]
    [Tooltip("세로(Hight) - 빨강 프레임 그룹")]
    [SerializeField] private GameObject _redGameObject;
    [SerializeField] private Image[] _mainImagesRed = new Image[4];
    [SerializeField] private Image[] _mainImagesRedPrint = new Image[4];

    [Tooltip("세로(Hight) - 파랑 프레임 그룹")]
    [SerializeField] private GameObject _blueGameObject;
    [SerializeField] private Image[] _mainImagesBlue = new Image[4];
    [SerializeField] private Image[] _mainImagesBluePrint = new Image[4];

    [Tooltip("세로(Hight) - 검정 프레임 그룹")]
    [SerializeField] private GameObject _blackGameObject;
    [SerializeField] private Image[] _mainImagesBlack = new Image[4];
    [SerializeField] private Image[] _mainImagesBlackPrint = new Image[4];

    // ──────────────────────────────────────────────────────────────────────
    // 가로(Width) 모드용 프레임/메인 이미지/인쇄용 이미지
    // ──────────────────────────────────────────────────────────────────────
    [Header("Main Preview Images (Width Mode)")]
    [Tooltip("가로(Width) - 빨강 프레임 그룹")]
    [SerializeField] private GameObject _redGameObjectWidth;
    [SerializeField] private Image[] _mainImagesRedWidth = new Image[4];
    [SerializeField] private Image[] _mainImagesRedPrintWidth = new Image[4];

    [Tooltip("가로(Width) - 파랑 프레임 그룹")]
    [SerializeField] private GameObject _blueGameObjectWidth;
    [SerializeField] private Image[] _mainImagesBlueWidth = new Image[4];
    [SerializeField] private Image[] _mainImagesBluePrintWidth = new Image[4];

    [Tooltip("가로(Width) - 검정 프레임 그룹")]
    [SerializeField] private GameObject _blackGameObjectWidth;
    [SerializeField] private Image[] _mainImagesBlackWidth = new Image[4];
    [SerializeField] private Image[] _mainImagesBlackPrintWidth = new Image[4];

    // 현재 선택된 프레임에 해당하는 메인 이미지 배열 (빨/파/검 중 하나, Hight/Width 공용)
    private Image[] _currentMainImages;

    [Header("Main Image Scale By Frame (XYZ 개별 설정)")]
    [Tooltip("프레임 인덱스 0(빨강)일 때 메인 이미지 스케일")]
    [SerializeField] private Vector3 _redScale = new Vector3(1f, 1f, 1f);

    [Tooltip("프레임 인덱스 1(파랑)일 때 메인 이미지 스케일")]
    [SerializeField] private Vector3 _blueScale = new Vector3(1f, 1.05f, 1f);

    [Tooltip("프레임 인덱스 2(검정)일 때 메인 이미지 스케일")]
    [SerializeField] private Vector3 _blackScale = new Vector3(1f, 1.1f, 1f);

    [SerializeField] private Vector3 _redScaleWidth = new Vector3(1f, 1f, 1f);

    [Tooltip("프레임 인덱스 1(파랑)일 때 메인 이미지 스케일")]
    [SerializeField] private Vector3 _blueScaleWidth = new Vector3(1f, 1.05f, 1f);

    [Tooltip("프레임 인덱스 2(검정)일 때 메인 이미지 스케일")]
    [SerializeField] private Vector3 _blackScaleWidth = new Vector3(1f, 1.1f, 1f);

    // 현재 선택된 프레임의 스케일 (Vector3)
    private Vector3 _currentMainScale = Vector3.one;

    [Header("Selection Settings")]
    [Tooltip("최대 선택 가능한 개수 (보통 4)")]
    [SerializeField] private int _maxSelection = 4;

    [Tooltip("캡처가 안 된 슬롯은 버튼을 비활성화할지 여부")]
    [SerializeField] private bool _disableButtonIfNoSprite = true;

    [Header("UI Text")]
    [Tooltip("현재 선택 개수 표시 텍스트 (예: 0/4, 1/4 ...)")]
    [SerializeField] private TextMeshProUGUI _selectedCountText;

    [Header("Camera Window")]
    [Tooltip("카메라윈도우 패널의 '다음' 버튼")]
    [SerializeField] private Button _cameraWindowNextButton;

    [Header("Open Panel")]
    [SerializeField] private GameObject _frameHight;
    [SerializeField] private GameObject _frameWidth;

    [Header("Photo Select Next Button")]
    [Tooltip("포토 셀렉트 패널의 '다음' 버튼")]
    [SerializeField] private Button _photoSelectNextButton;

    [Tooltip("스티커 패널 (다음 버튼 클릭 시 열림)")]
    [SerializeField] private GameObject _stickerPanel;

    [Tooltip("스티커 패널 컨트롤러 (프레임 참조 전달용)")]
    [SerializeField] private StickerPanelCtrl _stickerPanelCtrl;

    // === 내부 상태 ===
    private bool[] _isSelected;             // 각 버튼 선택 여부
    private GameObject[] _selectionMarkers; // 버튼 하위에서 찾은 선택 마커
    private int _currentSelectedCount = 0;

    // 슬롯별로 어떤 버튼이 들어있나? (-1 == 비어있음)
    private int[] _slotOwners;              // 길이 = 현재 사용하는 메인 슬롯 개수

    // 각 버튼이 어느 슬롯을 쓰고 있나? (-1 == 아직 안 들어감)
    private int[] _buttonAssignedSlot;      // 길이 = 현재 사용하는 버튼 배열 길이

    // 빈 슬롯 깜빡임 코루틴
    private Coroutine _blinkCoroutine;

    [Header("Empty Slot Blink Settings")]
    [Tooltip("빈 슬롯 깜빡임 색상")]
    [SerializeField] private Color _blinkColor = Color.red;

    [Tooltip("깜빡임 간격 (초)")]
    [SerializeField] private float _blinkInterval = 0.2f;

    [Tooltip("깜빡임 반복 횟수")]
    [SerializeField] private int _blinkCount = 4;

    // ──────────────────────────────────────────────────────────────────────
    // 모드/현재 버튼 헬퍼
    // ──────────────────────────────────────────────────────────────────────
    private bool IsHightMode
    {
        get
        {
            if (GameManager.Instance == null) return true;
            return GameManager.Instance.CurrentMode == KioskMode.Hight;
        }
    }

    private Button[] GetCurrentPhotoButtons()
    {
        return IsHightMode ? _photoButtonsHight : _photoButtonsWidth;
    }

    /// <summary>
    /// 현재 모드에 맞는 프레임 인덱스 (0: 빨강, 1: 파랑, 2: 검정)
    /// Hight 모드 → _selectIndexHight
    /// Width 모드 → _selectIndexWidth
    /// </summary>
    private int CurrentFrameIndex
    {
        get
        {
            if (_photoFrameSelectCtrl == null) return 0;

            if (IsHightMode)
                return Mathf.Clamp(_photoFrameSelectCtrl._selectIndexHight, 0, 2);
            else
                return Mathf.Clamp(_photoFrameSelectCtrl._selectIndexWidth, 0, 2);
        }
    }

    private void Awake()
    {
        // "다음" 버튼 → 사진 매핑 + 패널 전환
        if (_cameraWindowNextButton != null)
        {
            _cameraWindowNextButton.onClick.AddListener(OpenNextPanelAndApplyPhotos);
        }

        // 포토 셀렉트 "다음" 버튼 → 스티커 패널 전환
        if (_photoSelectNextButton != null)
        {
            _photoSelectNextButton.onClick.AddListener(OnPhotoSelectNextButtonClicked);
        }

        // Hight/Width 버튼 둘 다 리스너 연결
        AttachClickListeners(_photoButtonsHight);
        AttachClickListeners(_photoButtonsWidth);

        // 시작 상태 전체 리셋 (프레임/슬롯/텍스트/마커)
        ResetCapturedPhotoPanel();
    }

    /// <summary>
    /// 버튼 배열에 OnClick 리스너 연결 (Hight/Width 공용)
    /// </summary>
    private void AttachClickListeners(Button[] buttons)
    {
        if (buttons == null) return;

        for (int i = 0; i < buttons.Length; i++)
        {
            int idx = i; // 클로저 방지
            if (buttons[i] != null)
            {
                buttons[i].onClick.AddListener(() => OnPhotoButtonClicked(idx));
            }
        }
    }

    /// <summary>
    /// _photoFrameSelectCtrl 의 현재 선택값을 보고
    /// - 0: 빨강 프레임 사용
    /// - 1: 파랑 프레임 사용
    /// - 2: 검정 프레임 사용
    /// 그리고 GameManager.Instance.CurrentMode 에 따라
    /// - Hight 모드: red/blue/black 세트
    /// - Width 모드: redWidth/blueWidth/blackWidth 세트
    /// 를 활성/비활성 및 _currentMainImages, 스케일 지정
    /// </summary>
    private void ApplyFrameSelection()
    {
        int index = CurrentFrameIndex;
        bool isHightMode = IsHightMode;

        // 모드별 프레임 전체 ON/OFF (세로/가로 루트)
        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.CurrentMode == KioskMode.Hight)
            {
                if (_frameHight) _frameHight.SetActive(true);
                if (_frameWidth) _frameWidth.SetActive(false);
            }
            else if (GameManager.Instance.CurrentMode == KioskMode.Width)
            {
                if (_frameHight) _frameHight.SetActive(false);
                if (_frameWidth) _frameWidth.SetActive(true);
            }
        }

        // 모든 프레임 비활성 (Hight + Width 둘 다)
        if (_redGameObject) _redGameObject.SetActive(false);
        if (_blueGameObject) _blueGameObject.SetActive(false);
        if (_blackGameObject) _blackGameObject.SetActive(false);

        if (_redGameObjectWidth) _redGameObjectWidth.SetActive(false);
        if (_blueGameObjectWidth) _blueGameObjectWidth.SetActive(false);
        if (_blackGameObjectWidth) _blackGameObjectWidth.SetActive(false);

        _currentMainImages = null;
        _currentMainScale = Vector3.one; // 기본값

        switch (index)
        {
            case 0: // 빨강
                if (isHightMode)
                {
                    if (_redGameObject) _redGameObject.SetActive(true);
                    _currentMainImages = _mainImagesRed;
                }
                else
                {
                    if (_redGameObjectWidth) _redGameObjectWidth.SetActive(true);
                    _currentMainImages = _mainImagesRedWidth;
                }
                if (GameManager.Instance.CurrentMode == KioskMode.Hight)
                {
                    _currentMainScale = _redScale;
                }
                else
                {
                    _currentMainScale = _redScaleWidth;
                }
                break;

            case 1: // 파랑
                if (isHightMode)
                {
                    if (_blueGameObject) _blueGameObject.SetActive(true);
                    _currentMainImages = _mainImagesBlue;
                }
                else
                {
                    if (_blueGameObjectWidth) _blueGameObjectWidth.SetActive(true);
                    _currentMainImages = _mainImagesBlueWidth;
                }
                if (GameManager.Instance.CurrentMode == KioskMode.Hight)
                {
                    _currentMainScale = _blueScale;
                }
                else
                {
                    _currentMainScale = _blueScaleWidth;
                }
                break;

            case 2: // 검정
                if (isHightMode)
                {
                    if (_blackGameObject) _blackGameObject.SetActive(true);
                    _currentMainImages = _mainImagesBlack;
                }
                else
                {
                    if (_blackGameObjectWidth) _blackGameObjectWidth.SetActive(true);
                    _currentMainImages = _mainImagesBlackWidth;
                }
                if (GameManager.Instance.CurrentMode == KioskMode.Hight)
                {
                    _currentMainScale = _blackScale;
                }
                else
                {
                    _currentMainScale = _blackScaleWidth;
                }
                break;
        }

        if (_currentMainImages == null || _currentMainImages.Length == 0)
        {
            Debug.LogWarning($"[CapturedPhotoPanelCtrl] 현재 프레임의 메인 이미지 배열이 비어있습니다. index={index}, mode={(isHightMode ? "Hight" : "Width")}");
        }
        else
        {
            // Debug.Log($"[CapturedPhotoPanelCtrl] ApplyFrameSelection index={index}, mode={(isHightMode ? "Hight" : "Width")}, mainCount={_currentMainImages.Length}");
        }
    }

    /// <summary>
    /// "다음" 버튼에서 호출.
    /// 사진 매핑 + 패널 전환.
    /// </summary>
    public void OpenNextPanelAndApplyPhotos()
    {
        // Filming Start → Captured Photo(포토 선택) 화면 전환
        if (!_fadeAnimationCtrl.TryStartFade(FadeState.FilmingStartToPhotoSelect)) return;
    }

    /// <summary>
    /// 페이드 Start 끝났을때 호출될 함수
    /// </summary>
    public void FadeEndCallBack()
    {
        GameManager.Instance.SetState(KioskState.CutWindow);

        // 타이머 시작 (GameManager 설정값 사용)
        if (_countdownTimer != null)
        {
            // 타이머 콜백 구독
            _countdownTimer.OnTimeout -= OnTimerTimeout; // 중복 방지
            _countdownTimer.OnTimeout += OnTimerTimeout;

            // GameManager의 촬영→포토셀렉트 타이머 값 사용
            _countdownTimer.StartTimer(GameManager.Instance._filmingToPhotoSelectTimer);
        }

        if (_stepCountdownUI == null)
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] StepCountdownUI reference is missing");
            return;
        }

        var buttons = GetCurrentPhotoButtons();
        if (buttons == null || buttons.Length == 0)
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] 현재 모드의 photoButtons 가 비어있습니다.");
            return;
        }

        // 새 패널 진입 시 전체 상태 리셋 (프레임/슬롯/텍스트/마커)
        ResetCapturedPhotoPanel();

        // StepCountdownUI에서 캡처된 스프라이트를 버튼들에 매핑
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;

            Image targetImg = btn.image;
            if (targetImg == null) continue;

            Sprite captured = _stepCountdownUI.GetCapturedSprite(i);

            if (captured == null)
            {
                targetImg.sprite = null;

                var c = targetImg.color;
                c.a = 0.3f; // 흐리게
                targetImg.color = c;

                if (_disableButtonIfNoSprite)
                    btn.interactable = false;
            }
            else
            {
                targetImg.sprite = captured;
                targetImg.preserveAspect = true;

                var c = targetImg.color;
                c.a = 1f;
                targetImg.color = c;

                btn.interactable = true;
            }

            // 선택 마커 OFF (리셋 시점에서 이미 꺼지지만 안전하게 한 번 더)
            if (_selectionMarkers != null &&
                i < _selectionMarkers.Length &&
                _selectionMarkers[i] != null)
            {
                _selectionMarkers[i].SetActive(false);
            }
        }

        // 패널 전환
        if (_currentPanel != null)
            _currentPanel.SetActive(false);

        if (_nextPanel != null)
            _nextPanel.SetActive(true);
    }

    /// <summary>
    /// 개별 사진 버튼 클릭 시 호출 (Awake에서 리스너 연결됨)
    /// </summary>
    private void OnPhotoButtonClicked(int index)
    {
        if (_stepCountdownUI == null) return;

        Sprite captured = _stepCountdownUI.GetCapturedSprite(index);
        if (captured == null)
        {
            Debug.LogWarning($"[CapturedPhotoPanelCtrl] No sprite at index {index}");
            return;
        }

        EnsureArrays();

        if (_currentMainImages == null || _currentMainImages.Length == 0)
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] 현재 메인 이미지 배열이 설정되지 않았습니다.");
            return;
        }

        // 아직 선택 안 된 상태 → 선택 시도
        if (!_isSelected[index])
        {
            // 이미 4/4면 선택 불가, 로그만
            if (_currentSelectedCount >= _maxSelection)
            {
                SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._failSound);
                // Debug.Log("[CapturedPhotoPanelCtrl] 이미 최대 선택 개수에 도달했습니다.");
                return;
            }

            // 비어 있는 슬롯(0→3 순서)에서 첫 슬롯 찾기
            int freeSlot = -1;
            for (int s = 0; s < _slotOwners.Length; s++)
            {
                if (_slotOwners[s] == -1)
                {
                    freeSlot = s;
                    break;
                }
            }

            if (freeSlot == -1)
            {
                Debug.LogWarning("[CapturedPhotoPanelCtrl] 빈 슬롯이 없습니다.");
                return;
            }

            // 상태 반영
            _isSelected[index] = true;
            _slotOwners[freeSlot] = index;
            _buttonAssignedSlot[index] = freeSlot;
            _currentSelectedCount++;

            // 하위 선택 마커 ON
            if (_selectionMarkers != null &&
                index < _selectionMarkers.Length &&
                _selectionMarkers[index] != null)
            {
                _selectionMarkers[index].SetActive(true);
            }
        }
        // 이미 선택된 상태 → 선택 해제
        else
        {
            _isSelected[index] = false;
            _currentSelectedCount = Mathf.Max(0, _currentSelectedCount - 1);

            // 이 버튼이 쓰고 있는 슬롯 찾아서 비우기
            int slot = _buttonAssignedSlot[index];
            if (slot >= 0 && slot < _slotOwners.Length)
            {
                _slotOwners[slot] = -1;
            }
            _buttonAssignedSlot[index] = -1;

            // 하위 선택 마커 OFF
            if (_selectionMarkers != null &&
                index < _selectionMarkers.Length &&
                _selectionMarkers[index] != null)
            {
                _selectionMarkers[index].SetActive(false);
            }
        }

        // 메인 이미지 + 텍스트 갱신
        UpdateMainImages();
        UpdateSelectionCountText();

        // 현재 프레임(_photoFrameSelectCtrl 의 선택값)에 맞는 Print 슬롯 배열에
        //    최신 메인 4칸 내용을 복사
        CopyFinalSelectionToPrintSlots();
    }

    // ================== Helpers ==================

    /// <summary>
    /// 내부 배열들(_isSelected, _slotOwners, _buttonAssignedSlot) 크기 맞추기
    /// </summary>
    private void EnsureArrays()
    {
        // 버튼 관련 배열 (현재 모드 기준)
        var buttons = GetCurrentPhotoButtons();
        if (buttons != null)
        {
            int len = buttons.Length;

            if (_isSelected == null || _isSelected.Length != len)
                _isSelected = new bool[len];

            if (_buttonAssignedSlot == null || _buttonAssignedSlot.Length != len)
            {
                _buttonAssignedSlot = new int[len];
                for (int i = 0; i < len; i++)
                    _buttonAssignedSlot[i] = -1;
            }
        }

        // 슬롯 오너 (현재 사용하는 메인 이미지 배열 기준)
        int slotLen = (_currentMainImages != null) ? _currentMainImages.Length : 0;

        if (slotLen > 0)
        {
            if (_slotOwners == null || _slotOwners.Length != slotLen)
            {
                _slotOwners = new int[slotLen];
                for (int i = 0; i < slotLen; i++)
                    _slotOwners[i] = -1;
            }
        }
    }

    /// <summary>
    /// 각 버튼 하위에서 선택 마커(SelectedMark)를 자동으로 찾아서 저장
    /// (현재 모드의 버튼 세트 기준)
    /// </summary>
    private void FindSelectionMarkersFromButtons()
    {
        var buttons = GetCurrentPhotoButtons();

        if (buttons == null || buttons.Length == 0)
        {
            _selectionMarkers = null;
            return;
        }

        _selectionMarkers = new GameObject[buttons.Length];

        for (int i = 0; i < buttons.Length; i++)
        {
            var btn = buttons[i];
            if (btn == null)
                continue;

            Transform child = btn.transform.Find(_selectionChildName);
            if (child != null)
            {
                _selectionMarkers[i] = child.gameObject;
                _selectionMarkers[i].SetActive(false); // 기본 꺼둠
            }
            else
            {
                Debug.LogWarning($"[CapturedPhotoPanelCtrl] 버튼 {btn.name} 하위에 '{_selectionChildName}' 오브젝트를 찾지 못했습니다.");
            }
        }
    }

    /// <summary>
    /// 선택 상태/마커/슬롯 초기화 (메인 슬롯은 "자리"만 유지, sprite만 비움)
    /// </summary>
    private void ResetSelectionOnly()
    {
        EnsureArrays();

        _currentSelectedCount = 0;

        // 버튼 선택 정보 리셋
        if (_isSelected != null)
        {
            for (int i = 0; i < _isSelected.Length; i++)
                _isSelected[i] = false;
        }

        if (_buttonAssignedSlot != null)
        {
            for (int i = 0; i < _buttonAssignedSlot.Length; i++)
                _buttonAssignedSlot[i] = -1;
        }

        // 슬롯 오너 초기화
        if (_slotOwners != null)
        {
            for (int i = 0; i < _slotOwners.Length; i++)
                _slotOwners[i] = -1;
        }

        // 선택 마커 OFF
        if (_selectionMarkers != null)
        {
            for (int i = 0; i < _selectionMarkers.Length; i++)
            {
                if (_selectionMarkers[i] != null)
                    _selectionMarkers[i].SetActive(false);
            }
        }

        // 메인 4칸: 세로(Hight) 색상 모두 sprite 정리 (프레임 테두리는 유지)
        if (_mainImagesRed != null)
        {
            for (int i = 0; i < _mainImagesRed.Length; i++)
            {
                if (_mainImagesRed[i] != null)
                    _mainImagesRed[i].sprite = null;
            }
        }

        if (_mainImagesBlue != null)
        {
            for (int i = 0; i < _mainImagesBlue.Length; i++)
            {
                if (_mainImagesBlue[i] != null)
                    _mainImagesBlue[i].sprite = null;
            }
        }

        if (_mainImagesBlack != null)
        {
            for (int i = 0; i < _mainImagesBlack.Length; i++)
            {
                if (_mainImagesBlack[i] != null)
                    _mainImagesBlack[i].sprite = null;
            }
        }

        // 메인 4칸: 가로(Width) 색상 모두 sprite 정리
        if (_mainImagesRedWidth != null)
        {
            for (int i = 0; i < _mainImagesRedWidth.Length; i++)
            {
                if (_mainImagesRedWidth[i] != null)
                    _mainImagesRedWidth[i].sprite = null;
            }
        }

        if (_mainImagesBlueWidth != null)
        {
            for (int i = 0; i < _mainImagesBlueWidth.Length; i++)
            {
                if (_mainImagesBlueWidth[i] != null)
                    _mainImagesBlueWidth[i].sprite = null;
            }
        }

        if (_mainImagesBlackWidth != null)
        {
            for (int i = 0; i < _mainImagesBlackWidth.Length; i++)
            {
                if (_mainImagesBlackWidth[i] != null)
                    _mainImagesBlackWidth[i].sprite = null;
            }
        }

        // 리셋 시에도 현재 프레임 스케일 유지
        ApplyScaleToCurrentMainImages();
    }

    /// <summary>
    /// 슬롯 오너 정보(_slotOwners)에 따라 현재 선택된 프레임의 메인 4칸 sprite 갱신
    /// </summary>
    private void UpdateMainImages()
    {
        if (_currentMainImages == null || _currentMainImages.Length == 0) return;
        if (_stepCountdownUI == null) return;
        if (_slotOwners == null) return;

        for (int slot = 0; slot < _currentMainImages.Length; slot++)
        {
            Image img = _currentMainImages[slot];
            if (img == null) continue;

            int ownerButtonIndex = (slot < _slotOwners.Length)
                ? _slotOwners[slot]
                : -1;

            if (ownerButtonIndex == -1)
            {
                // 빈 슬롯 → sprite만 비움 (프레임은 그대로)
                img.sprite = null;
            }
            else
            {
                Sprite s = _stepCountdownUI.GetCapturedSprite(ownerButtonIndex);
                img.sprite = s;
                img.preserveAspect = true;
            }
        }

        // 선택된 프레임에 맞게 메인 이미지 스케일 보정
        ApplyScaleToCurrentMainImages();
    }

    /// <summary>
    /// 현재 선택된 프레임의 메인 이미지들에 스케일 적용 (Vector3로 X/Y/Z 각각)
    /// </summary>
    private void ApplyScaleToCurrentMainImages()
    {
        if (_currentMainImages == null) return;

        for (int i = 0; i < _currentMainImages.Length; i++)
        {
            var img = _currentMainImages[i];
            if (img == null) continue;

            img.rectTransform.localScale = _currentMainScale;
        }
    }

    /// <summary>
    /// 선택 개수 텍스트 갱신 (예: 1/4)
    /// </summary>
    private void UpdateSelectionCountText()
    {
        if (_selectedCountText == null) return;

        _selectedCountText.text = $"{_currentSelectedCount} / {_maxSelection}";
    }

    // ================== 인쇄용 슬롯 복사 관련 ==================

    /// <summary>
    /// src 이미지 배열의 sprite를 dst 배열로 복사
    /// </summary>
    private void CopySpriteArray(Image[] src, Image[] dst)
    {
        if (src == null || dst == null) return;

        int len = Mathf.Min(src.Length, dst.Length);
        for (int i = 0; i < len; i++)
        {
            if (src[i] == null || dst[i] == null) continue;

            dst[i].sprite = src[i].sprite;
            dst[i].preserveAspect = true;

            var c = dst[i].color;
            if (dst[i].sprite != null)
            {
                c.a = 1f;
                dst[i].color = c;
            }
        }
    }

    /// <summary>
    /// 현재 선택된 프레임 색(빨/파/검)에 따라
    /// 메인 미리보기 4칸의 최종 이미지를
    /// 해당 프레임의 인쇄용 슬롯(_mainImagesXXXPrint 또는 _mainImagesXXXPrintWidth)으로 복사
    /// </summary>
    public void CopyFinalSelectionToPrintSlots()
    {
        if (_currentMainImages == null || _currentMainImages.Length == 0)
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] _currentMainImages 비어있음 - 최종 선택 이미지가 없습니다.");
            return;
        }

        int index = CurrentFrameIndex;
        bool isHightMode = IsHightMode;

        switch (index)
        {
            case 0: // 빨강
                if (isHightMode)
                    CopySpriteArray(_currentMainImages, _mainImagesRedPrint);
                else
                    CopySpriteArray(_currentMainImages, _mainImagesRedPrintWidth);
                break;

            case 1: // 파랑
                if (isHightMode)
                    CopySpriteArray(_currentMainImages, _mainImagesBluePrint);
                else
                    CopySpriteArray(_currentMainImages, _mainImagesBluePrintWidth);
                break;

            case 2: // 검정
                if (isHightMode)
                    CopySpriteArray(_currentMainImages, _mainImagesBlackPrint);
                else
                    CopySpriteArray(_currentMainImages, _mainImagesBlackPrintWidth);
                break;
        }

        // Debug.Log("[CapturedPhotoPanelCtrl] 최종 선택 4장을 인쇄용 슬롯으로 복사 완료 (index=" + index + ", mode=" +
        //           (isHightMode ? "Hight" : "Width") + ")");
        SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._buttonClickSound);
    }

    // ==================  포토 셀렉트 → 스티커 패널 전환 ==================

    /// <summary>
    /// 현재 활성화된 프레임 오브젝트를 반환
    /// - Hight/Width 모드와 프레임 색상(빨강/파랑/검정)에 따라 반환
    /// </summary>
    public GameObject GetActiveFrame()
    {
        int index = CurrentFrameIndex;
        bool isHightMode = IsHightMode;

        switch (index)
        {
            case 0: // 빨강
                return isHightMode ? _redGameObject : _redGameObjectWidth;

            case 1: // 파랑
                return isHightMode ? _blueGameObject : _blueGameObjectWidth;

            case 2: // 검정
                return isHightMode ? _blackGameObject : _blackGameObjectWidth;

            default:
                Debug.LogWarning($"[CapturedPhotoPanelCtrl] 잘못된 프레임 인덱스: {index}");
                return null;
        }
    }

    /// <summary>
    /// 타이머 타임아웃 시 호출 (CountdownTimer.OnTimeout 이벤트)
    /// - 4장 선택 여부 상관없이 무조건 다음으로 진행
    /// </summary>
    private void OnTimerTimeout()
    {
        // Debug.Log("[CapturedPhotoPanelCtrl] 타이머 타임아웃 - 강제로 다음 단계 진행");

        // 선택 개수 확인 후 로그만 출력
        if (_currentSelectedCount < _maxSelection)
        {
            Debug.LogWarning($"[CapturedPhotoPanelCtrl] 제한 시간 초과 - 선택된 사진: {_currentSelectedCount}/{_maxSelection}");
            FillEmptySlots();
        }

        // 4장 선택 여부와 상관없이 스티커 패널로 전환
        MoveToStickerPanel();
    }

    /// <summary>
    /// 빈 칸이 인쇄되지 않도록 선택하지 않은 사진을 앞에서부터 채운다
    /// </summary>
    private void FillEmptySlots()
    {
        if (_isSelected == null) return;

        for (int i = 0; i < _isSelected.Length && _currentSelectedCount < _maxSelection; i++)
        {
            if (!_isSelected[i] && _stepCountdownUI.GetCapturedSprite(i) != null)
                OnPhotoButtonClicked(i);
        }
    }

    /// <summary>
    /// 포토 셀렉트 패널의 "다음" 버튼 클릭 시 호출
    /// - 4장이 모두 선택되었는지 확인
    /// - 선택 완료 시 스티커 패널로 전환
    /// </summary>
    private void OnPhotoSelectNextButtonClicked()
    {
        // 4장이 모두 선택되었는지 확인
        if (_currentSelectedCount < _maxSelection)
        {
            Debug.LogWarning($"[CapturedPhotoPanelCtrl] {_maxSelection}장을 모두 선택해주세요. (현재: {_currentSelectedCount}/{_maxSelection})");

            // 경고 사운드 재생
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._failSound);
            }

            // 빈 슬롯 깜빡임 시작
            StartBlinkEmptySlots();

            return;
        }

        // 스티커 패널로 전환
        MoveToStickerPanel();
    }

    /// <summary>
    /// 스티커 패널로 전환하는 공통 로직 (페이드 애니메이션 사용)
    /// </summary>
    private void MoveToStickerPanel()
    {
        // 페이드 애니메이션 시작
        if (_fadeAnimationCtrl != null)
        {
            if (!_fadeAnimationCtrl.TryStartFade(FadeState.PhotoSelectToSticker)) return;
        }
        else
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] FadeAnimationCtrl이 없습니다. 직접 전환합니다.");
            MoveToStickerPanelDirect();
        }
    }

    /// <summary>
    /// 페이드 애니메이션 완료 후 호출되는 콜백 (FadeAnimationCtrl에서 호출)
    /// PhotoSelectToSticker 상태에서 실제 패널 전환 수행
    /// </summary>
    public void FadeEndCallBackToSticker()
    {
        MoveToStickerPanelDirect();
    }

    /// <summary>
    /// 직접 스티커 패널로 전환 (페이드 없이)
    /// </summary>
    private void MoveToStickerPanelDirect()
    {
        // 타이머 정지 (중요!)
        if (_countdownTimer != null)
        {
            _countdownTimer.StopTimer();
            // Debug.Log("[CapturedPhotoPanelCtrl] 타이머 정지됨");
        }

        // 스티커 패널 진입 TTS 재생
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._windowStickerSound);
        }

        // 포토 셀렉트 패널 비활성화
        if (_nextPanel != null)
        {
            _nextPanel.SetActive(false);
        }

        // 스티커 패널 활성화
        if (_stickerPanel != null)
        {
            _stickerPanel.SetActive(true);
        }

        // StickerPanelCtrl에서 프레임 로드
        if (_stickerPanelCtrl != null)
        {
            _stickerPanelCtrl.LoadFrame();
        }
        else
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] StickerPanelCtrl 참조가 없습니다. Inspector에서 연결하세요.");
        }

        // GameManager 상태 변경
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetState(KioskState.Sticker);
        }

        // Debug.Log("[CapturedPhotoPanelCtrl] 포토 셀렉트 → 스티커 패널 전환 완료");
    }

    // ==================  생명주기 ==================

    private void OnDestroy()
    {
        // 타이머 콜백 구독 해제
        if (_countdownTimer != null)
        {
            _countdownTimer.OnTimeout -= OnTimerTimeout;
        }
    }

    // ==================  외부 접근용 Getter ==================

    /// <summary>
    /// Hight 프레임 오브젝트 반환 (StickerPanelCtrl에서 사용)
    /// Inspector에서 설정 안 되어 있으면 자동으로 찾기
    /// </summary>
    public GameObject GetFrameHight()
    {
        // Inspector에서 설정 안 되어 있으면 찾기
        if (_frameHight == null)
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] _frameHight가 null입니다. 자동으로 찾는 중...");
            _frameHight = GameObject.Find("Hight");

            if (_frameHight == null)
            {
                Debug.LogError("[CapturedPhotoPanelCtrl] 'Hight' 오브젝트를 찾을 수 없습니다! Hierarchy에서 이름을 확인하거나 Inspector에서 수동으로 연결하세요.");
            }
        }

        // Debug.Log($"[CapturedPhotoPanelCtrl] GetFrameHight() 호출 - 반환값: {(_frameHight != null ? _frameHight.name : "NULL")}");
        return _frameHight;
    }

    /// <summary>
    /// Width 프레임 오브젝트 반환 (StickerPanelCtrl에서 사용)
    /// Inspector에서 설정 안 되어 있으면 자동으로 찾기
    /// </summary>
    public GameObject GetFrameWidth()
    {
        // Inspector에서 설정 안 되어 있으면 찾기
        if (_frameWidth == null)
        {
            Debug.LogWarning("[CapturedPhotoPanelCtrl] _frameWidth가 null입니다. 자동으로 찾는 중...");
            _frameWidth = GameObject.Find("Width");

            if (_frameWidth == null)
            {
                Debug.LogError("[CapturedPhotoPanelCtrl] 'Width' 오브젝트를 찾을 수 없습니다! Hierarchy에서 이름을 확인하거나 Inspector에서 수동으로 연결하세요.");
            }
        }

        // Debug.Log($"[CapturedPhotoPanelCtrl] GetFrameWidth() 호출 - 반환값: {(_frameWidth != null ? _frameWidth.name : "NULL")}");
        return _frameWidth;
    }

    // ==================  외부에서 호출할 리셋 함수 ==================

    /// <summary>
    /// 외부에서 호출 가능한 전체 리셋 함수
    /// - 현재 프레임 index에 맞춰 프레임 활성/비활성
    /// - _currentMainImages / _currentMainScale 설정
    /// - _maxSelection 보정
    /// - 내부 배열 생성/초기화
    /// - 선택 상태/슬롯/마커/메인 이미지/텍스트까지 한 번에 리셋
    /// </summary>
    public void ResetCapturedPhotoPanel()
    {
        // 프레임 선택값 반영 (빨/파/검 + 스케일 설정 + Hight/Width 분기)
        ApplyFrameSelection();

        // 현재 모드의 버튼 기준으로 마커 다시 스캔
        FindSelectionMarkersFromButtons();

        // 최대 선택 수는 메인 슬롯 개수 이상이 될 수 없음
        if (_currentMainImages != null && _currentMainImages.Length > 0)
        {
            _maxSelection = Mathf.Min(_maxSelection, _currentMainImages.Length);
        }

        // 배열/슬롯/선택 정보 준비
        EnsureArrays();

        // 선택 상태/마커/슬롯/메인 이미지 정리
        ResetSelectionOnly();

        // 선택 개수 텍스트 & 메인 이미지 표시 갱신
        UpdateSelectionCountText();
        UpdateMainImages();

        // 필요하면 여기서 Print 슬롯도 초기화하고 싶으면, 아래 주석 풀어서 사용
        // CopyFinalSelectionToPrintSlots();
    }

    // ==================  빈 슬롯 깜빡임 ==================

    /// <summary>
    /// 빈 슬롯(선택되지 않은 메인 이미지)을 빨강 → 흰색 → 빨강 → 흰색 깜빡임
    /// </summary>
    private void StartBlinkEmptySlots()
    {
        // 이미 깜빡이는 중이면 무시
        if (_blinkCoroutine != null)
        {
            return;
        }

        _blinkCoroutine = StartCoroutine(BlinkEmptySlotsCoroutine());
    }

    /// <summary>
    /// 깜빡임 정지
    /// </summary>
    private void StopBlinkEmptySlots()
    {
        if (_blinkCoroutine != null)
        {
            StopCoroutine(_blinkCoroutine);
            _blinkCoroutine = null;

            // 원래 색상(흰색)으로 복원
            RestoreEmptySlotsColor();
        }
    }

    /// <summary>
    /// 빈 슬롯 깜빡임 코루틴
    /// 빨강 → 흰색 반복
    /// </summary>
    private IEnumerator BlinkEmptySlotsCoroutine()
    {
        if (_currentMainImages == null || _slotOwners == null)
        {
            _blinkCoroutine = null;
            yield break;
        }

        // 빈 슬롯 찾기
        List<Image> emptySlotImages = new List<Image>();
        for (int i = 0; i < _slotOwners.Length && i < _currentMainImages.Length; i++)
        {
            if (_slotOwners[i] == -1 && _currentMainImages[i] != null)
            {
                emptySlotImages.Add(_currentMainImages[i]);
            }
        }

        if (emptySlotImages.Count == 0)
        {
            _blinkCoroutine = null;
            yield break;
        }

        // Debug.Log($"[CapturedPhotoPanelCtrl] 빈 슬롯 {emptySlotImages.Count}개 깜빡임 시작");

        // 깜빡임 반복 (빨강 → 흰색 → 빨강 → 흰색)
        for (int i = 0; i < _blinkCount; i++)
        {
            // 빨강으로 변경
            foreach (var img in emptySlotImages)
            {
                if (img != null)
                {
                    img.color = _blinkColor;
                }
            }

            yield return new WaitForSeconds(_blinkInterval);

            // 흰색으로 변경
            foreach (var img in emptySlotImages)
            {
                if (img != null)
                {
                    img.color = Color.white;
                }
            }

            yield return new WaitForSeconds(_blinkInterval);
        }

        _blinkCoroutine = null;
        // Debug.Log("[CapturedPhotoPanelCtrl] 빈 슬롯 깜빡임 종료");
    }

    /// <summary>
    /// 빈 슬롯 색상을 흰색으로 복원
    /// </summary>
    private void RestoreEmptySlotsColor()
    {
        if (_currentMainImages == null || _slotOwners == null) return;

        for (int i = 0; i < _slotOwners.Length && i < _currentMainImages.Length; i++)
        {
            if (_slotOwners[i] == -1 && _currentMainImages[i] != null)
            {
                _currentMainImages[i].color = Color.white;
            }
        }
    }
}
