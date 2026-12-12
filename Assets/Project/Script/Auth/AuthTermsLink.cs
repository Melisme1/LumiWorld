using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Bấm vào dòng chữ đồng ý điều khoản ở màn Đăng ký (AuthScreen):
/// trúng một &lt;link="..."&gt; thì mở trang tương ứng trên server, trúng chỗ khác thì tích / bỏ tích ô đồng ý.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public sealed class AuthTermsLink : MonoBehaviour, IPointerClickHandler
{
    private TMP_Text text;
    private Action<string> openLink;
    private Action toggle;

    public void Init(TMP_Text label, Action<string> onLink, Action onToggle)
    {
        text = label;
        openLink = onLink;
        toggle = onToggle;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (text == null) return;

        // Canvas của màn Login là Screen Space - Overlay: không cần camera
        Canvas canvas = text.canvas;
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? eventData.pressEventCamera
            : null;

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(text, eventData.position, eventCamera);
        if (linkIndex >= 0)
        {
            openLink?.Invoke(text.textInfo.linkInfo[linkIndex].GetLinkID());
            return;
        }
        toggle?.Invoke();
    }
}
