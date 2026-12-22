using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 촬영 단계(컷) 카운트다운과 캡처, 미션, 인쇄까지 전체 시퀀스를 관리하는 컨트롤러
/// - 각 스텝마다 카운트다운(텍스트: 5,4,3,2,1) 표시
/// - 지정된 영역을 캡처하여 이미지 슬롯에 표시 및 파일 저장
/// - 모든 촬영 후 인쇄(선택) 및 대기화면으로 복귀
/// </summary>
public class StepCountdownUI : MonoBehaviour
{
    private const float MAX_CAPTURE_SIZE = 2000f; // 사진 긴 변 최대 픽셀 (4K 카메라일 때 메모리 보호)

    [Header("Setting Component")]
    [SerializeField] private FilmingEndCtrl _filmingEndCtrl;
    [SerializeField] private PrintController _printController;
    [SerializeField] private SwingRotateHandle _swingRotateHandle;

    [Header("Text References")]
    [SerializeField] private TextMeshProUGUI _stepText;
    [SerializeField] private GameObject _countdownTextParent;
    [SerializeField] private TextMeshProUGUI _countdownText;

    [Header("Settings")]
    [SerializeField] private int _totalSteps = 4;
    [SerializeField] private int _countdownSeconds = 5;

    [Header("Step Visuals")]
    [SerializeField] private Image[] _stepImages = new Image[4];

    [Header("Captured Output Slots (Optional Preview)")]
    [SerializeField] private Image[] _captureSlots = new Image[4];
    // 이건 UI 미리보기용. 실제 데이터는 _capturedSprites에 저장.

    [Header("On Complete")]
    [SerializeField] private GameObject _messageObject;

    [Header("Capture Target")]
    [Tooltip("캡처 기준이 되는 RawImage (이 RectTransform 영역을 캡처)")]
    [SerializeField] private RawImage _targetRawImage;

    [Tooltip("최종 인쇄에 사용할 RawImage (옵션). 비우면 인쇄 스킵.")]
    [SerializeField] private RawImage _photoImageForPrint;

    [Tooltip("true: 카메라 원본 해상도로 사진 생성 / false: 화면에 보이는 크기로 캡처 (저화질)")]
    [SerializeField] private bool _captureFromCameraSource = true;

    [Header("Virtual Capture Rect")]
    [Tooltip("true면, RawImage 실제 사이즈와 관계없이 이 가상 크기만큼만 중앙에서 캡처")]
    [SerializeField] private bool _useVirtualCaptureRect = false;

    [Tooltip("UI 기준 가상 캡처 너비 (예전 width 값, 예: 470)")]
    [SerializeField] private float _virtualCaptureWidth = 470f;

    [Tooltip("UI 기준 가상 캡처 높이 (예전 height 값, 예: 640)")]
    [SerializeField] private float _virtualCaptureHeight = 640f;

    [Header("Upscale Settings")]
    [Tooltip("캡처 후 업스케일 배율 (1 = 원본, 2 = 2배 해상도)")]
    [SerializeField, Range(1f, 4f)] private float _upscaleMultiplier = 1f;

    [Header("Progress Slider (Optional)")]
    [Tooltip("각 촬영 단계 진행도를 표시할 슬라이더 (0~1). 비우면 무시.")]
    [SerializeField] private Slider _stepProgressSlider;

    private Coroutine _routine;
    private bool _isRunning;

    /// <summary>촬영 시퀀스 진행 여부</summary>
    public bool IsRunning => _isRunning;

    [Space(10)]
    [Header("Timing")]
    [SerializeField] private float _delayAfterShot = 2f;
    [SerializeField] private Animator _filmingAnimator;

    [Header("Capture Ignore Objects")]
    [Tooltip("캡처에는 안 찍히게 하고 싶은 UI 오브젝트들")]
    [SerializeField] private Image[] _ignoreForCapture;

    [Header("Mission")]
    [SerializeField] private MissionApplicationCtrl _missionCtrl;
    [SerializeField] private MissionTextAnimatorSlide _missionAnimator;
    [SerializeField] private TextMeshProUGUI _missionText;

    public int _missionCount = 0;

    // === 내부에 실제 캡처 이미지를 들고 있을 배열 ===
    private Sprite[] _capturedSprites;

    private void Awake()
    {
        EnsureCapturedArray();
    }

    private void EnsureCapturedArray()
    {
        int steps = Mathf.Max(1, _totalSteps);

        // 이미 있고 길이가 같으면 패스
        if (_capturedSprites != null && _capturedSprites.Length == steps)
            return;

        // 기존 것 정리
        if (_capturedSprites != null)
        {
            for (int i = 0; i < _capturedSprites.Length; i++)
            {
                if (_capturedSprites[i] != null)
                {
                    var tex = _capturedSprites[i].texture;
                    Destroy(_capturedSprites[i]);
                    if (tex != null) Destroy(tex);
                }
            }
        }

        _capturedSprites = new Sprite[steps];
    }

    // ================== Public API ==================

    public void StartSequence()
    {
        if (_isRunning)
            return;

        ResetSequence(false);
        EnsureCapturedArray();

        _routine = StartCoroutine(RunSequence());
    }

    public void ResetSequence(bool deleteSavedPhotos = true)
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }

        _isRunning = false;

        // 스텝 텍스트 초기화
        if (_stepText)
        {
            _stepText.text = string.Empty;
            _stepText.gameObject.SetActive(false);
        }

        // 카운트다운 텍스트 초기화
        if (_countdownText)
        {
            _countdownText.text = string.Empty;
            _countdownText.gameObject.SetActive(false);
        }
        if (_countdownTextParent)
        {
            _countdownTextParent.gameObject.SetActive(false);
        }

        // 슬라이더 초기화
        if (_stepProgressSlider)
        {
            _stepProgressSlider.minValue = 0f;
            _stepProgressSlider.maxValue = 1f;
            _stepProgressSlider.value = 0f;
        }

        // 캡처 슬롯/내부 스프라이트 정리
        ClearCapturedSlots();
        ClearCapturedSprites();

        // 스텝 인디케이터 초기화
        SetAllStepImageAlpha(0f);

        // 파일 삭제 (옵션)
        if (deleteSavedPhotos)
        {
            try
            {
                string dir = Application.persistentDataPath;
                if (Directory.Exists(dir))
                {
                    var files = Directory.GetFiles(dir, "photo_raw_*.jpg");
                    foreach (var f in files)
                    {
                        try { File.Delete(f); }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"[StepReset] delete failed: {f} - {e.Message}");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[StepReset] delete photos error: {e.Message}");
            }
        }

        // Debug.Log("[StepReset] StepCountdownUI 초기화 완료");
    }

    // ================== Sequence ==================

    private IEnumerator RunSequence()
    {
        if (!_targetRawImage)
        {
            Debug.LogError("[StepCountdown] _targetRawImage not assigned");
            yield break;
        }

        EnsureCapturedArray();

        if (_stepText) _stepText.gameObject.SetActive(true);
        else Debug.LogWarning("_stepText reference is missing");

        if (_countdownText) _countdownText.gameObject.SetActive(true);
        else Debug.LogWarning("_countdownText reference is missing");

        if (_countdownTextParent) _countdownTextParent.gameObject.SetActive(true);

        _isRunning = true;

        int steps = Mathf.Max(1, _totalSteps);
        int countdownStart = Mathf.Max(1, _countdownSeconds);

        if (_stepProgressSlider)
        {
            _stepProgressSlider.minValue = 0f;
            _stepProgressSlider.maxValue = 1f;
            _stepProgressSlider.value = 0f;
        }

        for (int step = 1; step <= steps; step++)
        {
            if (_stepText)
                _stepText.text = $"<color=#FF0000>{step}</color> / {steps}";

            // 미션
            ++_missionCount;
            if (_missionCtrl != null)
            {
                int missionIndex = Mathf.Clamp(_missionCount - 1, 0, 7);
                string msg = _missionCtrl.GetRandomMissionMessage(missionIndex);

                // Mission Text 실행시키는곳 임시 주석
                // if (_missionAnimator != null)
                //     _missionAnimator.SetTextAndSlideIn(msg);
                // else if (_missionText != null)
                //     _missionText.text = msg;
            }

            UpdateStepImageAlpha(step - 1);

            float startFill = (step - 1) / (float)steps;
            float endFill = step / (float)steps;

            // 카운트다운
            int current = countdownStart;
            while (current > 0)
            {
                if (_countdownText)
                    _countdownText.text = current.ToString();

                // if (current == 3)
                //     SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._numberSfx3);
                // else if (current == 2)
                //     SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._numberSfx2);
                // else if (current == 1)
                //     SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._numberSfx1);

                if (_stepProgressSlider)
                {
                    float normalized = (countdownStart - current + 1) / (float)countdownStart;
                    _stepProgressSlider.value = Mathf.Lerp(startFill, endFill, normalized);
                }

                yield return new WaitForSeconds(1f);
                current--;
            }

            if (_countdownText)
                _countdownText.text = string.Empty;

            if (_stepProgressSlider)
                _stepProgressSlider.value = endFill;

            // 실제 캡처
            yield return StartCoroutine(CaptureRawImage(_targetRawImage.rectTransform, step - 1));
            // Debug.Log($"[StepCountdown] 찰칵! stepIndex={step - 1}");
            SoundManager.Instance.PlaySFX(SoundManager.Instance._soundDatabase._shutterSound);
            // 촬영 연출
            if (_filmingAnimator != null)
                _filmingAnimator.SetTrigger("Filming");

            if (_swingRotateHandle != null)
                _swingRotateHandle._animIsStopFlag = true;

            if (_delayAfterShot > 0f)
            {
                yield return new WaitForSeconds(_delayAfterShot);
                if (_swingRotateHandle != null)
                    _swingRotateHandle._animIsStopFlag = false;
            }
        }

        // 완료 UI 처리
        if (_countdownText)
        {
            _countdownText.text = string.Empty;
            _countdownText.gameObject.SetActive(false);
        }
        if (_countdownTextParent)
            _countdownTextParent.gameObject.SetActive(false);

        if (_stepText)
            _stepText.gameObject.SetActive(false);

        SetAllStepImageAlpha(0f);

        _isRunning = false;
        _routine = null;

        if (_stepProgressSlider)
            _stepProgressSlider.value = 1f;

        // 인쇄까지
        if (_printController != null && _photoImageForPrint != null)
        {
            // print("_printController or _photoImageForPrint Missing(null)");
            // _printController.PrintRawImage(
            //     _photoImageForPrint,
            //     OnPrintCompleted,
            //     _stepText ? _stepText.gameObject : null,
            //     _messageObject
            // );
        }
        else
        {
            OnSequenceCompleted();
        }
    }

    private void OnPrintCompleted()
    {
        OnSequenceCompleted();
    }

    private void OnSequenceCompleted()
    {
        if (_filmingEndCtrl != null)
            _filmingEndCtrl.StartReturn();
        else
            Debug.LogWarning("[StepCountdown] _filmingEndCtrl is not assigned");
    }

    // ================== Capture ==================

    private IEnumerator CaptureRawImage(RectTransform target, int stepIndex)
    {
        EnsureCapturedArray();

        // 캡처 제외 UI 투명
        if (_ignoreForCapture != null)
        {
            foreach (var item in _ignoreForCapture)
                if (item != null) item.color = Color.clear;
        }

        // 텍스트 숨김
        if (_stepText) _stepText.gameObject.SetActive(false);
        if (_countdownText) _countdownText.gameObject.SetActive(false);
        if (_countdownTextParent) _countdownTextParent.gameObject.SetActive(false);

        // 렌더 끝날 때까지 대기
        yield return new WaitForEndOfFrame();

        var canvas = target.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.worldCamera;

        // 1) 전체 RectTransform의 화면 영역 먼저 구하기
        Vector3[] wc = new Vector3[4];
        target.GetWorldCorners(wc);  // 0: 좌하, 2: 우상 기준

        Vector2 s0 = RectTransformUtility.WorldToScreenPoint(cam, wc[0]);
        Vector2 s2 = RectTransformUtility.WorldToScreenPoint(cam, wc[2]);

        float fullX = Mathf.Min(s0.x, s2.x);
        float fullY = Mathf.Min(s0.y, s2.y);
        float fullW = Mathf.Abs(s2.x - s0.x);
        float fullH = Mathf.Abs(s2.y - s0.y);

        // 최종 캡처할 화면 영역(기본은 전체)
        float capX = fullX;
        float capY = fullY;
        float capW = fullW;
        float capH = fullH;

        // 2) 가상 캡처 크기를 사용할 경우 → 가운데만 잘라서 쓰기
        if (_useVirtualCaptureRect)
        {
            // target.rect : UI 로컬 좌표 기준 (CanvasScaler 스케일 전)
            Rect localRect = target.rect;

            // 로컬 기준 실제 너비/높이 (예: 900 x 640)
            float localW = localRect.width;
            float localH = localRect.height;

            // 안전장치
            if (localW < 1f) localW = 1f;
            if (localH < 1f) localH = 1f;

            // 전체 화면 영역과 로컬 폭/높이의 스케일 비율
            // (CanvasScaler, 해상도 상관없이 비율로 맞춰줌)
            float scaleX = fullW / localW;
            float scaleY = fullH / localH;


            if (GameManager.Instance.CurrentMode == KioskMode.Hight)
            {
                // localW/localH 제한 없이 가상 캡처 크기 그대로 사용
                float desiredLocalW = _virtualCaptureWidth;
                float desiredLocalH = _virtualCaptureHeight;

                // 그걸 화면 공간으로 환산
                float desiredScreenW = desiredLocalW * scaleX;
                float desiredScreenH = desiredLocalH * scaleY;

                // 혹시라도 전체보다 더 크게 계산되면 안전하게 잘라줌
                capW = Mathf.Min(fullW, desiredScreenW);
                capH = Mathf.Min(fullH, desiredScreenH);

                // 전체 rect 중앙에서 원하는 크기만큼 가운데로 잘라내기
                capX = fullX + (fullW - capW) * 0.5f;
                capY = fullY + (fullH - capH) * 0.5f;
            }
            else if (GameManager.Instance.CurrentMode == KioskMode.Width)
            {
                // localW/localH 제한 없이 가상 캡처 크기 그대로 사용
                float desiredLocalW = _virtualCaptureHeight * 1.4f;
                float desiredLocalH = _virtualCaptureWidth * 1.3f;

                // 그걸 화면 공간으로 환산
                float desiredScreenW = desiredLocalW * scaleX;
                float desiredScreenH = desiredLocalH * scaleY;

                // 혹시라도 전체보다 더 크게 계산되면 안전하게 잘라줌
                capW = Mathf.Min(fullW, desiredScreenW);
                capH = Mathf.Min(fullH, desiredScreenH);

                // 전체 rect 중앙에서 원하는 크기만큼 가운데로 잘라내기
                capX = fullX + (fullW - capW) * 0.5f;
                capY = fullY + (fullH - capH) * 0.5f;
            }

            // 디버그용
            // Debug.Log($"[Capture] VirtualRect 사용: full=({fullW}x{fullH}), local=({localW}x{localH}), " +
            //           $"virtLocal=({_virtualCaptureWidth}x{_virtualCaptureHeight}), " +
            //           $"capScreen=({capW}x{capH}) at ({capX},{capY})");
        }

        // 화면 표시 영역 안에서의 캡처 위치 (0~1)
        Rect captureArea = new Rect(
            (capX - fullX) / Mathf.Max(1f, fullW),
            (capY - fullY) / Mathf.Max(1f, fullH),
            capW / Mathf.Max(1f, fullW),
            capH / Mathf.Max(1f, fullH));

        // 3) 화면 범위로 클램프
        capX = Mathf.Clamp(capX, 0, Screen.width);
        capY = Mathf.Clamp(capY, 0, Screen.height);
        capW = Mathf.Clamp(capW, 0, Screen.width - capX);
        capH = Mathf.Clamp(capH, 0, Screen.height - capY);

        int iw = Mathf.Max(1, Mathf.RoundToInt(capW));
        int ih = Mathf.Max(1, Mathf.RoundToInt(capH));
        int ix = Mathf.RoundToInt(capX);
        int iy = Mathf.RoundToInt(capY);

        // 카메라 원본에서 바로 생성하고, 불가능하면 기존처럼 화면을 캡처
        Texture2D tex = _captureFromCameraSource ? CaptureFromCameraSource(captureArea, capW / Mathf.Max(1f, capH)) : null;
        if (tex == null)
        {
            tex = new Texture2D(iw, ih, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(ix, iy, iw, ih), 0, 0);
            tex.Apply();
        }
        KioskTrace.Write("SHOT", $"{stepIndex + 1}번째 사진 {tex.width}x{tex.height}");

        // === 업스케일 처리 ===
        Texture2D finalTex = tex;
        if (_upscaleMultiplier > 1f)
        {
            int upW = Mathf.RoundToInt(iw * _upscaleMultiplier);
            int upH = Mathf.RoundToInt(ih * _upscaleMultiplier);
            finalTex = UpscaleTexture(tex, upW, upH);
            Destroy(tex); // 원본 텍스처 해제
            // Debug.Log($"[Capture] 업스케일 완료: {iw}x{ih} → {upW}x{upH} (x{_upscaleMultiplier})");
        }

        // 인쇄는 메모리의 스프라이트를 쓰므로, 디스크 저장 실패로 촬영이 멈추지 않게 한다
        try
        {
            string folderPath = Application.persistentDataPath;
            Directory.CreateDirectory(folderPath);
            string filename = $"photo_raw_{stepIndex + 1}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            File.WriteAllBytes(Path.Combine(folderPath, filename), finalTex.EncodeToPNG());
        }
        catch (Exception e)
        {
            Debug.LogError($"[Capture] 원본 저장 실패 (촬영은 계속): {e.Message}");
        }
        // Debug.Log($"[찰칵] 저장 완료: {savePath} ({finalTex.width}x{finalTex.height} from {ix},{iy})");

        // === 내부 배열에 항상 저장 ===
        if (stepIndex >= 0 && stepIndex < _capturedSprites.Length)
        {
            // 기존 것 있으면 정리
            if (_capturedSprites[stepIndex] != null)
            {
                var oldTex = _capturedSprites[stepIndex].texture;
                Destroy(_capturedSprites[stepIndex]);
                if (oldTex != null) Destroy(oldTex);
            }

            // pixelsPerUnit을 1로 설정하면 1:1 픽셀 매핑으로 최대 선명도 유지
            var spr = Sprite.Create(finalTex,
                new Rect(0, 0, finalTex.width, finalTex.height),
                new Vector2(0.5f, 0.5f),
                1f);

            spr.name = $"Captured_{stepIndex + 1}_{DateTime.Now:HHmmssfff}";
            _capturedSprites[stepIndex] = spr;

            // 미리보기 슬롯이 있으면 거기에도 표시
            if (_captureSlots != null &&
                stepIndex < _captureSlots.Length &&
                _captureSlots[stepIndex] != null)
            {
                var img = _captureSlots[stepIndex];
                img.sprite = spr;
                img.preserveAspect = true;

                var c = img.color;
                c.a = 1f;
                img.color = c;
            }
        }
        else
        {
            Debug.LogWarning($"[Capture] stepIndex {stepIndex} out of range for _capturedSprites");
            // 이 경우 텍스처를 더 이상 쓸 곳이 없으니 정리
            Destroy(finalTex);
        }

        // 숨겨놨던 UI 복원
        if (_stepText) _stepText.gameObject.SetActive(true);
        if (_countdownText) _countdownText.gameObject.SetActive(true);
        if (_countdownTextParent) _countdownTextParent.gameObject.SetActive(true);

        if (_ignoreForCapture != null)
        {
            foreach (var item in _ignoreForCapture)
                if (item != null) item.color = Color.white;
        }
    }

    /// <summary>
    /// 화면을 거치지 않고 카메라 원본 텍스처에서 사진 생성
    /// - 화면에 보이는 구도/좌우반전/비율은 그대로 유지하고 해상도만 원본 수준으로 높인다
    /// - 사용할 수 없는 상태면 null 반환
    /// </summary>
    private Texture2D CaptureFromCameraSource(Rect area, float aspect)
    {
        var source = _targetRawImage.texture as WebCamTexture;
        if (source == null || !source.isPlaying || source.width < 100 || source.videoRotationAngle != 0)
            return null;

        return RenderSourceArea(source, _targetRawImage.uvRect, area, aspect);
    }

    private static Texture2D RenderSourceArea(Texture source, Rect uv, Rect area, float aspect)
    {
        var scale = new Vector2(uv.width * area.width, uv.height * area.height);
        var offset = new Vector2(uv.x + uv.width * area.x, uv.y + uv.height * area.y);

        // 화면 비율을 지키면서 가로/세로 모두 원본 픽셀 수 이상이 되는 크기
        float outH = Mathf.Max(source.height * Mathf.Abs(scale.y), source.width * Mathf.Abs(scale.x) / aspect);
        float limit = Mathf.Min(1f, MAX_CAPTURE_SIZE / Mathf.Max(outH, outH * aspect));
        int h = Mathf.RoundToInt(outH * limit);
        int w = Mathf.RoundToInt(outH * aspect * limit);

        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        Graphics.Blit(source, rt, scale, offset);

        RenderTexture.active = rt;
        var result = new Texture2D(w, h, TextureFormat.RGBA32, false);
        result.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        result.Apply();

        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return result;
    }

    // ================== Util ==================

    private void ClearCapturedSlots()
    {
        if (_captureSlots == null) return;

        for (int i = 0; i < _captureSlots.Length; i++)
        {
            var img = _captureSlots[i];
            if (!img) continue;

            if (img.sprite != null)
            {
                img.sprite = null;
            }

            var c = img.color;
            c.a = 0f;
            img.color = c;
        }
    }

    private void ClearCapturedSprites()
    {
        if (_capturedSprites == null) return;

        for (int i = 0; i < _capturedSprites.Length; i++)
        {
            if (_capturedSprites[i] != null)
            {
                var tex = _capturedSprites[i].texture;
                Destroy(_capturedSprites[i]);
                if (tex != null) Destroy(tex);
            }
            _capturedSprites[i] = null;
        }
    }

    private void SetAllStepImageAlpha(float alpha)
    {
        if (_stepImages == null) return;

        foreach (var img in _stepImages)
        {
            if (!img) continue;
            var c = img.color;
            c.a = alpha;
            img.color = c;
        }
    }

    private void UpdateStepImageAlpha(int activeIndex)
    {
        if (_stepImages == null || _stepImages.Length == 0) return;

        for (int i = 0; i < _stepImages.Length; i++)
        {
            var img = _stepImages[i];
            if (!img) continue;

            var c = img.color;
            c.a = (i == activeIndex) ? 1f : 0f;
            img.color = c;
        }
    }

    // ================== Public Accessors ==================

    public int GetCaptureCount()
    {
        return _capturedSprites != null ? _capturedSprites.Length : 0;
    }

    public Sprite GetCapturedSprite(int index)
    {
        if (_capturedSprites == null) return null;
        if (index < 0 || index >= _capturedSprites.Length) return null;
        return _capturedSprites[index];
    }

    // ================== Upscale Helper ==================

    /// <summary>
    /// Bilinear 보간으로 텍스처를 업스케일
    /// GPU RenderTexture를 사용하여 고품질 스케일링
    /// </summary>
    private Texture2D UpscaleTexture(Texture2D source, int targetWidth, int targetHeight)
    {
        // RenderTexture로 GPU 기반 스케일링
        RenderTexture rt = RenderTexture.GetTemporary(targetWidth, targetHeight, 0, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Bilinear;

        RenderTexture.active = rt;
        Graphics.Blit(source, rt);

        // 결과를 새 Texture2D로 복사
        Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, false);
        result.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
        result.Apply();

        // 정리
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);

        return result;
    }
}
