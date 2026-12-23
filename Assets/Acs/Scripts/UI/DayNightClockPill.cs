using System;
using LumiWorld.Acs.TimeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumiWorld.Acs
{
    public sealed class DayNightClockPill : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform root, hud;
        private Image icon, fill;
        private TextMeshProUGUI countdown, tooltip;
        private GlobalDayNightRuntime cycle;
        private bool visiting, night, paused;
        private int displayedSeconds = -1;
        private int displayedInstability = -1;
        private double nextRefresh;

        public static void Create(RectTransform parent, bool visiting)
        {
            var rect = EconomyHUD.CreateRect("DayNightClock", parent);
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.sizeDelta = new Vector2(116f, 44f);
            var background = rect.gameObject.AddComponent<RoundedCapsuleGraphic>();
            background.ConfigurePill(LumiWorldUITheme.Slot, LumiWorldUITheme.Edge);
            background.raycastTarget = true;
            var pill = rect.gameObject.AddComponent<DayNightClockPill>();
            pill.root = rect;
            pill.visiting = visiting;
            pill.hud = visiting ? parent : (RectTransform)parent.parent;
            pill.Build();
        }

        private void Build()
        {
            cycle = GlobalDayNightRuntime.Instance;
            icon = ImageAt("PhaseIcon", root, -33, 0, 34, 34);
            icon.preserveAspect = true;
            countdown = EconomyHUD.CreateText("Remaining", root, 19, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            Place(countdown.rectTransform, 16, 3, 62, 26);
            countdown.textWrappingMode = TextWrappingModes.NoWrap;
            countdown.enableAutoSizing = true;
            countdown.fontSizeMin = 12;
            countdown.fontSizeMax = 19;
            var track = ImageAt("ProgressTrack", root, 16, -11, 54, 3);
            track.color = LumiWorldUITheme.Edge;
            fill = ImageAt("Progress", track.rectTransform, 0, 0, 54, 3);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = new Vector2(-27, 0);

            var tip = ImageAt("PhaseTooltip", root, 0, -45, 290, 30);
            tip.sprite = LumiWorldUITheme.PillSprite;
            tip.type = Image.Type.Sliced;
            tip.color = LumiWorldUITheme.Surface;
            tooltip = EconomyHUD.CreateText("Label", tip.rectTransform, 13, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            tooltip.enableAutoSizing = true;
            tooltip.fontSizeMin = 10.5f;
            tooltip.fontSizeMax = 13f;
            LumiWorldUITheme.Stretch(tooltip.rectTransform, 8f);
            tip.gameObject.SetActive(false);
            Refresh();
        }

        private static Image ImageAt(string name, RectTransform parent, float x, float y, float w, float h)
        {
            var rect = EconomyHUD.CreateRect(name, parent);
            Place(rect, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }

        private void Update()
        {
            if (Time.unscaledTimeAsDouble >= nextRefresh) Refresh();
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTimeAsDouble + 0.25;
            // Reserve the center island switcher's full width. Wrap under the coin on narrow HUDs.
            root.anchoredPosition = visiting ? new Vector2(-226, -44)
                : hud.rect.width >= 1620f ? new Vector2(-582, -24) : new Vector2(-185, -80);
            fill.rectTransform.localScale = new Vector3(cycle.PhaseProgress01, 1, 1);
            int seconds = (int)Math.Ceiling(cycle.RemainingSeconds);
            int instability = (!visiting && DisasterRuntimeManager.Instance != null)
                ? DisasterRuntimeManager.Instance.GetSolumbraInstabilityCount()
                : 0;
            int threshold = (!visiting && DisasterRuntimeManager.Instance != null && DisasterRuntimeManager.Instance.Balance != null)
                ? Mathf.Max(2, DisasterRuntimeManager.Instance.Balance.solumbraOverflipThreshold)
                : 3;

            if (seconds == displayedSeconds && night == cycle.IsNight && paused == cycle.IsPaused && instability == displayedInstability) return;
            if (displayedSeconds < 0 || night != cycle.IsNight || instability != displayedInstability)
            {
                night = cycle.IsNight;
                icon.sprite = LumiWorldUITheme.PhaseFlipIcon(night);
                if (instability >= threshold - 1)
                    fill.color = new Color32(232, 108, 72, 255);
                else
                    fill.color = night ? new Color32(128, 132, 226, 255) : new Color32(238, 169, 55, 255);
            }

            displayedSeconds = seconds;
            displayedInstability = instability;
            paused = cycle.IsPaused;
            countdown.text = $"{seconds / 60:00}:{seconds % 60:00}";
            string riskSuffix = instability > 0 ? $" · Shift Risk {instability}/{threshold}" : string.Empty;
            tooltip.text = $"{(night ? "Night" : "Day")} · {countdown.text} until {(night ? "Day" : "Night")}"
                + (paused ? " · Paused" : "")
                + riskSuffix;
        }

        public void OnPointerEnter(PointerEventData eventData) => tooltip.transform.parent.gameObject.SetActive(true);
        public void OnPointerExit(PointerEventData eventData) => tooltip.transform.parent.gameObject.SetActive(false);
    }
}
