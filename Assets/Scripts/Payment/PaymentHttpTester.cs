using System;
using System.IO;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Events;

/// <summary>
/// 1차: tPayDaemon HTTP (K1) 승인 요청/응답
/// 2차: 받은 K1 응답 JSON을 우리 서버로 그대로 POST 전송
/// ⚠ _ignoreCertificateError = true 일 때 HTTPS 인증서 검증 우회 (테스트용)
/// </summary>
public class PaymentHttpTester : MonoBehaviour
{
    [Header("K1 (tPayDaemon) HTTP 설정")]
    [Tooltip("tPayDaemon Auth URL (예: http://127.0.0.1:6444/tPayDaemon/Auth)")]
    [SerializeField] private string _k1Url = "http://127.0.0.1:6444/tPayDaemon/Auth";

    [Header("우리 서버(백엔드) URL")]
    [Tooltip("K1 응답을 그대로 보낼 서버 URL")]
    [SerializeField] private string _backendUrl = "https://6c038f8e8a65.ngrok-free.app/complete";

    [Header("결제/가맹점 설정")]
    [SerializeField] private string _tid = "1004930001";               // TEST용 TID
    [SerializeField] private string _posSerialNo = "JTPOSDM16011E278"; // 단말 시리얼
    public int _amount = 100;                        // 결제 금액(원)
    [SerializeField] private int _tax = 0;                             // 세금(원)

    [Header("UI (옵션)")]
    [SerializeField] private TextMeshProUGUI _statusText;

    [Header("모든 처리 완료 시 호출되는 이벤트")]
    [SerializeField] private UnityEvent _onAllCompleted;

    [Header("승인 성공 + 서버 연동 실패 시 자동 취소 시도 여부 (미구현 훅)")]
    [SerializeField] private bool _tryAutoCancelOnBackendFail = false;

    [Header("⚠ HTTPS 인증서 검증 무시 (테스트용)")]
    [SerializeField] private bool _ignoreCertificateError = false;

    [Header("로컬 백업 설정")]
    [Tooltip("K1 승인 성공 시 백엔드 실패해도 다음 화면으로 진행")]
    [SerializeField] private bool _proceedOnK1ApprovalOnly = true;

    [Tooltip("백엔드 전송 실패 시 즉시 재시도 횟수")]
    [SerializeField] private int _immediateRetryCount = 3;

    [Tooltip("재시도 간격 (초)")]
    [SerializeField] private float _retryInterval = 2f;

    [Header("타임아웃 (초)")]
    [Tooltip("카드 단말 응답 최대 대기 시간. 손님이 카드를 넣는 시간보다 충분히 길어야 함")]
    [SerializeField, Min(30)] private int _k1TimeoutSeconds = 180;

    [Tooltip("백엔드 응답 최대 대기 시간")]
    [SerializeField, Min(1)] private int _backendTimeoutSeconds = 15;

    [Tooltip("미전송 결제 재전송 주기")]
    [SerializeField, Min(30f)] private float _resendIntervalSeconds = 600f;

    /// <summary>카드 승인 응답을 기다리는 중인지 (백엔드 전송은 포함하지 않음)</summary>
    public static bool IsCardRequesting { get; private set; }

    // 전송 중인 결제 ID (주기적 재전송과 겹쳐 두 번 보내는 것 방지)
    private readonly HashSet<string> _sendingIds = new HashSet<string>();

    private long _msgNoCounter = 1;

    // 결과 텍스트 자동 초기화용 코루틴 핸들
    private Coroutine _clearStatusCoroutine;

    [SerializeField] private float _messageTextTimer = 5f;

    // 로컬 백업 파일 경로
    private string BackupFolderPath => Path.Combine(Application.dataPath, "..", "PaymentBackup");
    private string BackupFilePath => Path.Combine(BackupFolderPath, "failed_payments.json");
    /// <summary>
    /// HTTPS 인증서 검증 우회용 핸들러 (테스트 환경 전용)
    /// </summary>
    private class BypassCertificateHandler : CertificateHandler
    {
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            // 무조건 신뢰 (매우 위험, 테스트/내부망에서만!)
            return true;
        }
    }

    private void Start()
    {
        // Debug.Log("[PAY-HTTP] PaymentHttpTester Start() 호출됨");
        // Debug.Log("[PAY-HTTP] _k1Url = " + _k1Url);
        // Debug.Log("[PAY-HTTP] _backendUrl = " + _backendUrl);

        // 시작 시에도 한 번 초기화
        ClearStatusTextImmediate();

        // 앱 시작 시 미전송 결제 데이터 재전송 시도
        StartCoroutine(ResendLoopCoroutine());
    }

    private void OnDisable()
    {
        // 패널 비활성화될 때도 텍스트는 항상 비워두기
        ClearStatusTextImmediate();

        if (IsCardRequesting)
        {
            KioskTrace.Write("PAY", "승인 응답 대기 중 프로그램 종료/재시작 - 실제 승인 여부 확인 필요");
            IsCardRequesting = false;
        }
    }

    /// <summary>
    /// "결제 시작" 버튼 OnClick 에 연결
    /// </summary>
    public void OnClickStartPayment()
    {
        // Debug.Log("[PAY-HTTP] >>> OnClickStartPayment() 호출됨");

        if (IsCardRequesting)
        {
            // Debug.Log("[PAY-HTTP] 이미 요청 중입니다.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_k1Url))
        {
            Debug.LogError("[PAY-HTTP] K1 URL 이 비어있습니다. 인스펙터에서 _k1Url 설정 필요");
            SetStatus("K1 URL 미설정");
            return;
        }

        // Debug.Log("========== [PAY-HTTP] 결제 요청 시작 (K1) ==========");
        StartCoroutine(SendPaymentRequestToK1Coroutine());
    }

    /// <summary>
    /// 카드 승인 + K1 응답 수신 + 우리 서버 저장까지
    /// 전부 성공했을 때 한 번만 호출되는 콜백
    /// </summary>
    private void OnAllProcessCompleted()
    {
        // Debug.Log("[PAY-HTTP] ### 모든 결제/서버 저장 프로세스 완료 ###");
        // Debug.Log("[PAY-HTTP] ### 여기서 외부 스크립트 실행하면 됩니다. ###");

        // 인스펙터에서 연결해둔 외부 함수들 호출
        _onAllCompleted?.Invoke();
    }

    // ─────────────────────────────────────────────
    // 1단계: K1(tPayDaemon)으로 승인 요청
    // ─────────────────────────────────────────────

    private IEnumerator SendPaymentRequestToK1Coroutine()
    {
        IsCardRequesting = true;
        SetStatus("카드 결제 요청 중... (K1)");

        // 결제 1건을 로그에서 끝까지 추적하기 위한 ID
        string paymentId = DateTime.Now.ToString("yyyyMMddHHmmss") + "_" + UnityEngine.Random.Range(1000, 9999);
        int amount = _amount;
        string approvedResponse = null;
        KioskTrace.Write("PAY", $"요청 id={paymentId} 금액={amount} TID={_tid} MSGNO={_msgNoCounter:D12}");

        // 1) 요청 JSON 구성
        string requestJson = BuildRequestJson();
        // Debug.Log("[PAY-HTTP] K1 Request JSON = " + requestJson);

        // 요청 JSON도 필드별로 보고 싶으면:
        // LogAllJsonFields(requestJson, "[PAY-HTTP] K1 REQUEST FIELD");

        // 2) HTTP POST 전송 (K1)
        byte[] bodyRaw = Encoding.UTF8.GetBytes(requestJson);
        using (UnityWebRequest request = new UnityWebRequest(_k1Url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            // HTTPS 이고, 우회 옵션이 켜져 있으면 인증서 무시
            if (_ignoreCertificateError &&
                _k1Url.StartsWith("https", StringComparison.OrdinalIgnoreCase))
            {
                request.certificateHandler = new BypassCertificateHandler();
                request.disposeCertificateHandlerOnDispose = true;
                Debug.LogWarning("[PAY-HTTP] ⚠ K1 HTTPS 인증서 검증을 무시하고 요청합니다. (테스트 전용)");
            }

            request.timeout = _k1TimeoutSeconds;

            yield return request.SendWebRequest();

#if UNITY_2020_1_OR_NEWER
            if (request.result != UnityWebRequest.Result.Success)
#else
            if (request.isNetworkError || request.isHttpError)
#endif
            {
                Debug.LogError($"[PAY-HTTP] K1 요청 실패: {request.error}");

                // ☆ 1) 연결 자체가 안 됐으면 재시도해도 안전하지만,
                //      그 외(응답 시간 초과 등)는 이미 승인됐을 수 있어 재시도를 권하지 않는다
                bool isNotSent = request.result == UnityWebRequest.Result.ConnectionError &&
                                 (request.error ?? "").IndexOf("cannot connect", StringComparison.OrdinalIgnoreCase) >= 0;
                KioskTrace.Write("PAY", $"{(isNotSent ? "단말 연결 실패" : "승인 여부 불명")} id={paymentId} http={request.responseCode} error={request.error}");
                ShowResultMessageTemporary(
                    isNotSent
                        ? "카드 단말기에 연결하지 못했습니다.\n잠시 후 다시 시도해주세요."
                        : "결제 결과를 확인하지 못했습니다.\n다시 결제하지 마시고 직원에게 문의해주세요.",
                    isNotSent ? _messageTextTimer : _messageTextTimer * 4f
                );

                IsCardRequesting = false;
                yield break;
            }

            string k1Response = request.downloadHandler.text;

            // Debug.Log("========== [PAY-HTTP] K1 응답 수신 ==========");
            // Debug.Log("[PAY-HTTP] K1 RAW RESPONSE = " + k1Response);

            // string pretty = PrettyPrintJson(k1Response);
            // Debug.Log("[PAY-HTTP] K1 PRETTY JSON:\n" + pretty);

            // 응답 필드 모두 출력
            // LogAllJsonFields(k1Response, "[PAY-HTTP] K1 RESPONSE FIELD");

            // 에러 체크 필드들
            string errorCheckResult = ExtractJsonStringField(k1Response, "ERROR_CHECK_RESULT");
            string errorCheckCode = ExtractJsonStringField(k1Response, "ERROR_CHECK_CODE");
            string errorCheckMessage = ExtractJsonStringField(k1Response, "ERROR_CHECK_MESSAGE");
            string replyCode = ExtractJsonStringField(k1Response, "REPLY");

            // ☆ 2) K1에서 자체 에러 리턴 (환경/설정 문제 등)
            if (!string.IsNullOrEmpty(errorCheckResult) && errorCheckResult != "S")
            {
                string msg = $"카드 승인 중 오류가 발생했습니다.\n" +
                             $"[코드 {errorCheckCode}] {errorCheckMessage}";
                ShowResultMessageTemporary(msg, _messageTextTimer);
                KioskTrace.Write("PAY", $"단말 오류 id={paymentId} code={errorCheckCode} msg={errorCheckMessage}");

                IsCardRequesting = false;
                yield break;
            }

            // ☆ 3) 응답은 왔지만 결과 코드가 없음 → 승인으로 단정하지 않는다
            if (string.IsNullOrEmpty(replyCode))
            {
                Debug.LogError("[PAY-HTTP] K1 응답에 REPLY 코드가 없습니다.");
                KioskTrace.Write("PAY", $"승인 여부 불명(REPLY 없음) id={paymentId} 응답길이={k1Response?.Length ?? 0}");
                ShowResultMessageTemporary("결제 결과를 확인하지 못했습니다.\n다시 결제하지 마시고 직원에게 문의해주세요.", _messageTextTimer * 4f);

                IsCardRequesting = false;
                yield break;
            }

            // ☆ 4) 카드사 측 승인 실패 (REPLY != 0000)
            if (replyCode != "0000")
            {
                string msg = $"결제가 승인되지 않았습니다.\n응답 코드: {replyCode}";
                ShowResultMessageTemporary(msg, _messageTextTimer);
                KioskTrace.Write("PAY", $"승인 거절 id={paymentId} REPLY={replyCode}");

                IsCardRequesting = false;
                yield break;
            }

            // 여기까지 왔으면 카드 승인 성공
            // Debug.Log("[PAY-HTTP] K1 REPLY 코드 = " + replyCode);
            // 임시 표시: 지우지 않으면 다음 손님 화면에 "승인 완료"가 남는다
            ShowResultMessageTemporary("카드 승인 완료", _messageTextTimer);
            GameManager.Instance.MarkPaid(paymentId);
            KioskTrace.Write("PAY", $"승인 성공 id={paymentId} 금액={amount}");

            // ★ 안전 모드: K1 승인 성공 즉시 로컬에 백업 저장 (데이터 유실 방지)
            approvedResponse = k1Response;
            _sendingIds.Add(paymentId);
            SavePaymentToLocalBackup(k1Response, paymentId, amount);

            // ★ K1 승인만 성공하면 바로 다음 화면으로 전환 (사용자 경험 우선)
            if (_proceedOnK1ApprovalOnly)
            {
                Debug.Log("[PAY-HTTP] K1 승인 성공 → 바로 다음 화면 전환");
                // 서버 전송이 느려도 다음 손님의 결제 버튼이 막히지 않게 여기서 해제
                IsCardRequesting = false;
                OnAllProcessCompleted();
            }
        }

        // 2단계: 받은 JSON 그대로 우리 서버로 전송 (백그라운드, 재시도 포함)
        yield return StartCoroutine(ForwardK1ResponseToBackendWithRetryCoroutine(approvedResponse, "0000", paymentId));
        _sendingIds.Remove(paymentId);

        if (!_proceedOnK1ApprovalOnly) IsCardRequesting = false;
    }

    // ─────────────────────────────────────────────
    // 2단계: 받은 K1 응답을 서버로 그대로 POST (재시도 포함)
    // ─────────────────────────────────────────────

    private IEnumerator ForwardK1ResponseToBackendWithRetryCoroutine(string k1Json, string replyCode, string paymentId)
    {
        bool k1Approved = replyCode == "0000";

        if (string.IsNullOrWhiteSpace(_backendUrl))
        {
            Debug.LogError("[PAY-HTTP] Backend URL 이 비어있습니다. 인스펙터에서 _backendUrl 설정 필요");
            if (!_proceedOnK1ApprovalOnly)
            {
                ShowResultMessageTemporary("서버 URL 설정이 되어 있지 않습니다.\n관리자에게 문의해주세요.", _messageTextTimer);
            }
            yield break;
        }

        // 즉시 재시도 포함해서 전송 시도
        bool success = false;
        int totalAttempts = _immediateRetryCount + 1; // 최초 1회 + 재시도 횟수

        for (int attempt = 1; attempt <= totalAttempts; attempt++)
        {
            Debug.Log($"[PAY-HTTP] 백엔드 전송 시도 {attempt}/{totalAttempts}");

            yield return StartCoroutine(SendToBackendOnceCoroutine(k1Json, (result) => success = result));

            if (success)
            {
                Debug.Log($"[PAY-HTTP] 백엔드 전송 성공 (시도 {attempt}회)");

                // ★ 성공하면 로컬 백업에서 삭제
                RemovePaymentFromLocalBackup(paymentId);
                KioskTrace.Write("PAY", $"서버 저장 성공 id={paymentId} 시도={attempt}");

                // _proceedOnK1ApprovalOnly가 false일 때만 여기서 콜백
                if (!_proceedOnK1ApprovalOnly)
                {
                    ShowResultMessageTemporary("결제가 정상적으로 완료되었습니다.", _messageTextTimer);
                    OnAllProcessCompleted();
                }

                yield break; // 성공했으므로 종료
            }

            // 실패했으면 재시도 전 대기
            if (attempt < totalAttempts)
            {
                Debug.Log($"[PAY-HTTP] 백엔드 전송 실패, {_retryInterval}초 후 재시도...");
                yield return new WaitForSeconds(_retryInterval);
            }
        }

        // 모든 시도 실패
        Debug.LogError($"[PAY-HTTP] 백엔드 전송 최종 실패 ({totalAttempts}회 시도)");
        KioskTrace.Write("PAY", $"서버 저장 실패 id={paymentId} - 로컬 백업 유지, 주기적으로 재전송");

        // _proceedOnK1ApprovalOnly가 true면 이미 화면 전환됨, 메시지 표시 안 함
        if (!_proceedOnK1ApprovalOnly && k1Approved)
        {
            ShowResultMessageTemporary("결제는 승인되었으나 서버와 통신에 실패했습니다.\n관리자에게 문의해주세요.", _messageTextTimer);
        }

        // (선택) 서버 연동 실패 + 승인됨 → 추후 자동 취소 구현 위치
        if (_tryAutoCancelOnBackendFail && k1Approved)
        {
            TryAutoCancelPayment(paymentId);
        }
    }

    /// <summary>
    /// 백엔드로 1회 전송 시도 (재시도 없음)
    /// </summary>
    private IEnumerator SendToBackendOnceCoroutine(string k1Json, Action<bool> onComplete)
    {
        byte[] bodyRaw = Encoding.UTF8.GetBytes(k1Json);

        using (UnityWebRequest request = new UnityWebRequest(_backendUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = _backendTimeoutSeconds;

            if (_ignoreCertificateError &&
                _backendUrl.StartsWith("https", StringComparison.OrdinalIgnoreCase))
            {
                request.certificateHandler = new BypassCertificateHandler();
                request.disposeCertificateHandlerOnDispose = true;
            }

            yield return request.SendWebRequest();

            long statusCode = request.responseCode;
#if UNITY_2020_1_OR_NEWER
            bool netOk = (request.result == UnityWebRequest.Result.Success);
#else
            bool netOk = !(request.isNetworkError || request.isHttpError);
#endif

            if (!netOk || statusCode == 0)
            {
                Debug.LogError($"[PAY-HTTP] Backend 요청 실패: http={statusCode} {request.error}");
                onComplete?.Invoke(false);
                yield break;
            }

            string backendResp = request.downloadHandler.text;
            bool isSuccess = (statusCode == 200);
            bool? bodySuccess = ExtractJsonBoolField(backendResp, "success");
            if (bodySuccess.HasValue)
                isSuccess = isSuccess && bodySuccess.Value;

            onComplete?.Invoke(isSuccess);
        }
    }

    // ─────────────────────────────────────────────
    // K1 요청 JSON 생성
    // ─────────────────────────────────────────────

    private string BuildRequestJson()
    {
        string transTime = DateTime.Now.ToString("yyMMddHHmmss");   // TRANSTIME
        string amountStr = Mathf.Max(0, _amount).ToString("D9");    // AMOUNT (9자리)
        string taxStr = Mathf.Max(0, _tax).ToString("D9");       // TAX (9자리)
        string msgNoStr = (_msgNoCounter++).ToString("D12");       // MSGNO (12자리)

        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append("\"TIMEOUT\":\"02\",");          // 고정
        sb.Append("\"MSGTYPE\":\"1010\",");        // 고정
        sb.AppendFormat("\"TID\":\"{0}\",", _tid);
        sb.AppendFormat("\"MSGNO\":\"{0}\",", msgNoStr);
        sb.AppendFormat("\"TRANSTIME\":\"{0}\",", transTime);
        sb.Append("\"INSTALLMENT\":\"00\",");      // 고정 (일시불)
        sb.AppendFormat("\"AMOUNT\":\"{0}\",", amountStr);
        sb.AppendFormat("\"TAX\":\"{0}\",", taxStr);
        sb.Append("\"SERVICE\":\"000000000\",");   // 고정
        sb.Append("\"CURRENCY\":\"KRW\",");        // 고정
        sb.Append("\"NOTAX\":\"000000000\",");     // 고정
        sb.AppendFormat("\"POSSERIALNO\":\"{0}\",", _posSerialNo);
        sb.Append("\"SIGNKBN\":\" \",");           // 고정
        sb.Append("\"CR\":\" \"");                 // 고정
        sb.Append('}');

        return sb.ToString();
    }

    // ─────────────────────────────────────────────
    // 결과 텍스트를 잠깐 보여주고 자동 초기화하는 유틸
    // ─────────────────────────────────────────────

    private void ShowResultMessageTemporary(string msg, float duration)
    {
        if (_statusText != null)
            _statusText.text = msg;

        // Debug.Log("[PAY-HTTP][UI] RESULT: " + msg);

        if (_clearStatusCoroutine != null)
        {
            StopCoroutine(_clearStatusCoroutine);
            _clearStatusCoroutine = null;
        }

        _clearStatusCoroutine = StartCoroutine(ClearStatusAfterDelay(duration));
    }

    private IEnumerator ClearStatusAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        ClearStatusTextImmediate();
        _clearStatusCoroutine = null;
    }

    private void ClearStatusTextImmediate()
    {
        if (_statusText != null)
            _statusText.text = string.Empty;
    }

    // ─────────────────────────────────────────────
    // 로컬 백업 저장/로드/재전송
    // ─────────────────────────────────────────────

    /// <summary>
    /// K1 승인 즉시 로컬에 백업 저장 (ID 포함)
    /// </summary>
    private void SavePaymentToLocalBackup(string k1Json, string paymentId, int amount)
    {
        try
        {
            // 폴더 생성
            if (!Directory.Exists(BackupFolderPath))
            {
                Directory.CreateDirectory(BackupFolderPath);
            }

            // 기존 데이터 로드
            List<FailedPaymentData> failedList = LoadFailedPayments();

            // 새 데이터 추가
            var newData = new FailedPaymentData
            {
                paymentId = paymentId,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                amount = amount,
                k1Response = k1Json
            };
            failedList.Add(newData);

            // JSON으로 저장
            WriteBackupFile(failedList);

            Debug.Log($"[PAY-HTTP] 로컬 백업 저장 완료: {BackupFilePath} (총 {failedList.Count}건)");
        }
        catch (Exception ex)
        {
            KioskTrace.Write("PAY", $"로컬 백업 저장 실패 id={paymentId}: {ex.Message}");
        }
    }

    /// <summary>
    /// 백엔드 전송 성공 시 로컬 백업에서 해당 건 삭제
    /// </summary>
    private void RemovePaymentFromLocalBackup(string paymentId)
    {
        try
        {
            List<FailedPaymentData> failedList = LoadFailedPayments();

            int removedCount = failedList.RemoveAll(x => x.paymentId == paymentId);

            if (removedCount > 0)
            {
                if (failedList.Count > 0)
                {
                    WriteBackupFile(failedList);
                }
                else
                {
                    // 모두 삭제되면 파일도 삭제
                    if (File.Exists(BackupFilePath))
                    {
                        File.Delete(BackupFilePath);
                    }
                }
                Debug.Log($"[PAY-HTTP] 로컬 백업에서 삭제 완료 (ID: {paymentId})");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[PAY-HTTP] 로컬 백업 삭제 실패: {ex.Message}");
        }
    }

    /// <summary>
    /// 로컬에 저장된 실패 결제 데이터 로드
    /// </summary>
    private List<FailedPaymentData> LoadFailedPayments()
    {
        var result = new List<FailedPaymentData>();

        if (!File.Exists(BackupFilePath))
            return result;

        try
        {
            string json = File.ReadAllText(BackupFilePath, Encoding.UTF8);
            // 파일은 배열 형식이라 JsonUtility 로 읽기 위해 객체로 감싼다
            result = JsonUtility.FromJson<FailedPaymentList>("{\"items\":" + json + "}").items;
        }
        catch (Exception ex)
        {
            // 덮어쓰면 결제 기록이 사라지므로 손상된 파일은 따로 보관
            string corruptPath = BackupFilePath + ".corrupt_" + DateTime.Now.ToString("yyyyMMddHHmmss");
            KioskTrace.Write("PAY", $"로컬 백업 손상 - {corruptPath} 로 보관: {ex.Message}");
            File.Move(BackupFilePath, corruptPath);
        }

        return result;
    }

    /// <summary>
    /// 백업 파일 저장. 쓰는 도중 전원이 꺼져도 기존 파일이 깨지지 않게 임시 파일을 거친다
    /// </summary>
    private void WriteBackupFile(List<FailedPaymentData> list)
    {
        string wrapped = JsonUtility.ToJson(new FailedPaymentList { items = list });
        string json = wrapped.Substring(wrapped.IndexOf('['), wrapped.LastIndexOf(']') - wrapped.IndexOf('[') + 1);

        string tempPath = BackupFilePath + ".tmp";
        File.WriteAllText(tempPath, json, Encoding.UTF8);

        if (File.Exists(BackupFilePath)) File.Replace(tempPath, BackupFilePath, null);
        else File.Move(tempPath, BackupFilePath);
    }

    /// <summary>
    /// 앱 시작 5초 후, 이후 주기적으로 미전송 결제를 재전송
    /// (키오스크는 며칠씩 켜 두므로 재시작 때만 보내면 서버 누락이 오래 남는다)
    /// </summary>
    private IEnumerator ResendLoopCoroutine()
    {
        yield return new WaitForSeconds(5f);

        while (true)
        {
            yield return StartCoroutine(ResendFailedPaymentsCoroutine());
            yield return new WaitForSeconds(_resendIntervalSeconds);
        }
    }

    private IEnumerator ResendFailedPaymentsCoroutine()
    {
        foreach (FailedPaymentData data in LoadFailedPayments())
        {
            if (!_sendingIds.Add(data.paymentId)) continue;

            bool isSuccess = false;
            yield return StartCoroutine(SendToBackendOnceCoroutine(data.k1Response, result => isSuccess = result));

            if (isSuccess) RemovePaymentFromLocalBackup(data.paymentId);
            KioskTrace.Write("PAY", $"미전송 결제 재전송 {(isSuccess ? "성공" : "실패")} id={data.paymentId} 결제시각={data.savedAt}");

            _sendingIds.Remove(data.paymentId);
        }
    }

    // ─────────────────────────────────────────────
    // 로컬 백업용 데이터 클래스 & JSON 헬퍼
    // ─────────────────────────────────────────────

    [Serializable]
    private class FailedPaymentData
    {
        public string paymentId;
        public string savedAt;
        public int amount;
        public string k1Response;
    }

    [Serializable]
    private class FailedPaymentList
    {
        public List<FailedPaymentData> items = new List<FailedPaymentData>();
    }

    // ─────────────────────────────────────────────
    // (미구현) 승인 취소 훅
    // ─────────────────────────────────────────────

    /// <summary>
    /// TODO: K1 / VAN "승인 취소" 프로토콜 연결 시 여기서 호출.
    /// 지금은 단순히 로그만 찍고 아무 것도 하지 않는다.
    /// </summary>
    private void TryAutoCancelPayment(string paymentId)
    {
        Debug.LogWarning(
            "[PAY-HTTP] 자동 승인취소 시도를 해야 하는 상황입니다. " +
            "실제 취소는 VAN / tPayDaemon 승인취소 API 스펙에 맞춰 별도 구현이 필요합니다.\n" +
            $"결제 ID: {paymentId}"
        );
    }

    // ─────────────────────────────────────────────
    // JSON Helper
    // ─────────────────────────────────────────────

    private string ExtractJsonStringField(string json, string fieldName)
    {
        if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(fieldName))
            return null;

        string pattern = "\"" + fieldName + "\"";
        int idx = json.IndexOf(pattern, StringComparison.Ordinal);
        if (idx < 0) return null;

        idx = json.IndexOf(':', idx);
        if (idx < 0) return null;

        int firstQuote = json.IndexOf('\"', idx);
        if (firstQuote < 0) return null;
        int secondQuote = json.IndexOf('\"', firstQuote + 1);
        if (secondQuote < 0) return null;

        return json.Substring(firstQuote + 1, secondQuote - firstQuote - 1);
    }

    private bool? ExtractJsonBoolField(string json, string fieldName)
    {
        if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(fieldName))
            return null;

        string pattern = "\"" + fieldName + "\"";
        int idx = json.IndexOf(pattern, StringComparison.Ordinal);
        if (idx < 0) return null;

        idx = json.IndexOf(':', idx);
        if (idx < 0) return null;

        // ':' 다음 true/false 찾기 (따옴표 유무 상관없이)
        int i = idx + 1;
        while (i < json.Length && char.IsWhiteSpace(json[i])) i++;

        if (i >= json.Length) return null;

        // 따옴표로 둘러쌀 수도 있으니 한 번 건너뛰기
        if (json[i] == '\"')
            i++;

        if (json.Substring(i).StartsWith("true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (json.Substring(i).StartsWith("false", StringComparison.OrdinalIgnoreCase))
            return false;

        return null;
    }

    private void SetStatus(string msg)
    {
        // 이전 메시지의 자동 삭제 타이머가 새 메시지를 지우지 않게 정리
        if (_clearStatusCoroutine != null)
        {
            StopCoroutine(_clearStatusCoroutine);
            _clearStatusCoroutine = null;
        }

        if (_statusText != null)
            _statusText.text = msg;

        // Debug.Log("[PAY-HTTP] " + msg);
    }
}
