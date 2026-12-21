using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인쇄 상태 전환 컨트롤러
/// - "인쇄중" 화면 → "인쇄 완료" 화면으로 전환
/// - 되돌릴 때 다시 "인쇄중" 상태로 복구
/// </summary>
public class OutputSuccessCtrl : MonoBehaviour
{
    [Header("Component")]
    [SerializeField] private InitCtrl _initCtrl;
    // 인쇄 완료 후 다시 초기 화면(Ready 등)으로 돌아갈 때 사용할 초기화 컨트롤러

    [Header("Object Settings")]
    [SerializeField] private GameObject _outputtingObjParent;
    // "인쇄중" 상태를 보여주는 부모 오브젝트(로딩 애니메이션, 텍스트 등 포함)

    [SerializeField] private GameObject _outputSuccessObjParent;
    // "인쇄 완료" 상태를 보여주는 부모 오브젝트(완료 메시지, 아이콘 등 포함)

    [SerializeField] private GameObject _backButtonObject;
    // 인쇄 완료 후 다시 처음 화면으로 돌아가는 버튼 오브젝트

    [Header("Print Fail")]
    [SerializeField] private GameObject _outputFailObject;
    // 인쇄 실패 안내 화면 (전체 화면 덮개)

    [SerializeField] private TextMeshProUGUI _outputFailInfoText;
    // 직원이 결제 건을 찾을 수 있도록 시각/결제번호 표시

    [SerializeField] private Button _outputFailHomeButton;

    private void Awake()
    {
        if (_outputFailHomeButton != null)
            _outputFailHomeButton.onClick.AddListener(OnClickFailHome);
    }

    private void OnDestroy()
    {
        if (_outputFailHomeButton != null)
            _outputFailHomeButton.onClick.RemoveListener(OnClickFailHome);
    }

    /// <summary>
    /// 인쇄 실패 시 호출. 안내를 띄우고, 완료 때와 같은 타이머로 처음 화면에 복귀
    /// </summary>
    public void OutputFailObjChange()
    {
        OutputSuccessObjChange();

        if (_outputFailInfoText != null)
        {
            string paidId = GameManager.Instance.PaidId;
            _outputFailInfoText.text = $"시각: {DateTime.Now:yyyy-MM-dd HH:mm}" +
                                       (string.IsNullOrEmpty(paidId) ? "" : $"\n결제번호: {paidId}");
        }

        if (_outputFailObject != null) _outputFailObject.SetActive(true);
        else Debug.LogWarning("[Print] _outputFailObject reference is missing");
    }

    // 기존 '처음으로' 버튼과 같은 초기화 경로를 사용
    private void OnClickFailHome()
    {
        if (_backButtonObject.TryGetComponent(out Button backButton)) backButton.onClick.Invoke();
    }

    /// <summary>
    /// 인쇄 완료 시 호출
    /// - "인쇄중" 오브젝트 비활성화
    /// - "인쇄 완료" 오브젝트 활성화
    /// - 뒤로가기 버튼 활성화
    /// - InitCtrl 의 ResetCallBack 호출 (다음 흐름 준비)
    /// </summary>
    public void OutputSuccessObjChange()
    {
        // 인쇄중 화면 숨기기
        _outputtingObjParent.SetActive(false);

        // 인쇄 완료 화면 보여주기
        _outputSuccessObjParent.SetActive(true);

        // 되돌아가기 버튼 활성화
        _backButtonObject.SetActive(true);

        // 초기화/되돌리기 로직 호출
        _initCtrl.ResetCallBack();
    }

    /// <summary>
    /// 인쇄 상태를 다시 "인쇄중" 상태로 되돌릴 때 사용
    /// - 인쇄중 오브젝트 활성화
    /// - 인쇄 완료 오브젝트 비활성화
    /// - 뒤로가기 버튼 비활성화
    /// </summary>
    public void ObjectChangeReset()
    {
        // 인쇄중 화면 다시 보이게
        _outputtingObjParent.SetActive(true);

        // 인쇄 완료 화면 숨기기
        _outputSuccessObjParent.SetActive(false);

        // 되돌아가기 버튼 숨기기
        _backButtonObject.SetActive(false);

        if (_outputFailObject != null) _outputFailObject.SetActive(false);
    }
}
