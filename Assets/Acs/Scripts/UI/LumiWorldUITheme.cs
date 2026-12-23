using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Shared presentation tokens, 3D soft-elevation helpers, and asset loaders for the redesigned LumiWorld UI.
    /// </summary>
    public static class LumiWorldUITheme
    {
        // Warm stone window + brighter elevated ivory cards/slots (matching P-00 / P-01 mockups)
        public static readonly Color Window = Hex("EBE6DE");
        public static readonly Color Well = Hex("E3DDD4");
        public static readonly Color Surface = Hex("FAF8F4");
        public static readonly Color Slot = Hex("FCFBF8");
        public static readonly Color Inset = Hex("DFDAD1");
        public static readonly Color Hover = Hex("E6E1D8");
        public static readonly Color Text = Hex("35291F");
        public static readonly Color Muted = Hex("756B60");
        public static readonly Color Primary = Hex("403F3C");
        public static readonly Color Disabled = Hex("B5B0A8");
        public static readonly Color Success = Hex("558B3E");
        public static readonly Color Warning = Hex("D87A22");
        public static readonly Color Error = Hex("B8443A");
        public static readonly Color Edge = Hex("D6CFC5");
        public static readonly Color Backdrop = new Color(0.14f, 0.12f, 0.10f, 0.48f);

        public const string VietnameseChars =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ·—‹›/+:,.()!?-=[]%×−•✓←→↑↓\n" +
            "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝĂĐĨŨƠƯàáâãèéêìíòóôõùúýăđĩũơư" +
            "ẠẢẤẦẨẪẬẮẰẲẴẶẸẺẼẾỀỂỄỆỈỊỌỎỐỒỔỖỘỚỜỞỠỢỤỦỨỪỬỮỰỲỴỶỸ" +
            "ạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ";

        private static TMP_FontAsset body;
        private static TMP_FontAsset heading;
        private static TMP_FontAsset display;
        private static TMP_FontAsset displayRegular;
        private static Sprite surfaceSprite;
        private static Sprite borderSprite;
        private static Sprite bellSprite;
        private static Sprite rightArrowSprite;
        private static Sprite waterDropletSprite;
        private static Sprite litFivePointStarSprite;
        private static Sprite unlitFivePointStarSprite;
        private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        public static TMP_FontAsset Body
        {
            get
            {
                if (body != null) return body;
                body = Resources.Load<TMP_FontAsset>("UI/Production/Nunito-SemiBold SDF");
                if (body == null) body = CreateRuntimeFontAsset("UI/Production/Fonts/Nunito-SemiBold", "Nunito-SemiBold Runtime SDF");
                if (body == null) body = Resources.Load<TMP_FontAsset>("Fonts/LumiWorldVietnameseSDF");
                if (body == null) body = TMP_Settings.defaultFontAsset;
                return body;
            }
        }

        public static TMP_FontAsset Heading
        {
            get
            {
                if (heading != null) return heading;
                heading = Resources.Load<TMP_FontAsset>("UI/Production/Nunito-ExtraBold SDF");
                if (heading == null) heading = CreateRuntimeFontAsset("UI/Production/Fonts/Nunito-ExtraBold", "Nunito-ExtraBold Runtime SDF");
                if (heading == null) heading = Body;
                return heading;
            }
        }

        /// <summary>
        /// Sculpted display font (Philosopher Bold) for hero HUD numerals and Harmony titles.
        /// </summary>
        public static TMP_FontAsset Display
        {
            get
            {
                if (display != null) return display;
                display = Resources.Load<TMP_FontAsset>("UI/Production/Philosopher-Bold SDF");
                if (display == null) display = CreateRuntimeFontAsset("UI/Production/Fonts/Philosopher-Bold", "Philosopher-Bold Runtime SDF");
                if (display == null) display = Heading;
                return display;
            }
        }

        /// <summary>
        /// Sculpted display font regular weight (Philosopher Regular) for understated HUD captions.
        /// </summary>
        public static TMP_FontAsset DisplayRegular
        {
            get
            {
                if (displayRegular != null) return displayRegular;
                displayRegular = Resources.Load<TMP_FontAsset>("UI/Production/Philosopher-Regular SDF");
                if (displayRegular == null) displayRegular = CreateRuntimeFontAsset("UI/Production/Fonts/Philosopher-Regular", "Philosopher-Regular Runtime SDF");
                if (displayRegular == null) displayRegular = Body;
                return displayRegular;
            }
        }

        public static Sprite Art(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return LoadOrWrapSprite("UI/Production/Art/" + id, Vector4.zero, false, false);
        }

        public static Sprite Glyph(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            bool pureWhiteMask = id != "StatusReady" && id != "StatusLow";
            return LoadOrWrapSprite("UI/Production/Glyphs/" + id, Vector4.zero, true, pureWhiteMask);
        }

        public static Sprite StatusReadySprite => Glyph("StatusReady");
        public static Sprite StatusLowSprite => Glyph("StatusLow");

        public static Sprite IslandGlyph(string islandIdOrName)
        {
            string key = IsSolumbraName(islandIdOrName)
                ? "I-05"
                : (IsFrostveilName(islandIdOrName)
                    ? "I-04"
                    : (IsEmberDuneName(islandIdOrName)
                        ? "I-03"
                        : (IsRainyMarshName(islandIdOrName) ? "I-02" : "I-01")));
            return Glyph(key) ?? Art(key);
        }

        public static string GetCardOriginIslandName(CardData card)
        {
            if (card == null) return "Starter plain";
            if (string.Equals(card.islandId, "solumbra", StringComparison.OrdinalIgnoreCase)) return "Solumbra";
            if (string.Equals(card.islandId, "frost", StringComparison.OrdinalIgnoreCase)) return "Frostveil";
            if (string.Equals(card.islandId, "desert", StringComparison.OrdinalIgnoreCase)) return "Ember Dune";
            if (string.Equals(card.islandId, "wet", StringComparison.OrdinalIgnoreCase)) return "Rainy marsh";
            string probe = $"{card.islandId} {card.cardID} {card.cardName} {card.name}";
            if (IsSolumbraName(probe)) return "Solumbra";
            if (IsFrostveilName(probe)) return "Frostveil";
            if (IsEmberDuneName(probe)) return "Ember Dune";
            return IsRainyMarshName(probe) ? "Rainy marsh" : "Starter plain";
        }

        public static bool IsSolumbraName(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string lower = value.ToLowerInvariant();
            return lower.Contains("solumbra") || lower.Contains("eden") || lower.Contains("mothhaven")
                || lower.Contains("starwell") || lower.Contains("solumbrashift") || lower.Contains("i-05");
        }

        public static bool IsFrostveilName(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string lower = value.ToLowerInvariant();
            return lower.Contains("frost") || lower.Contains("crystalglade") || lower.Contains("frostspire")
                || lower.Contains("driftfloe") || lower.Contains("aurorafield") || lower.Contains("thermalwarmth")
                || lower.Contains("thermal warmth") || lower.Contains("i-04");
        }

        public static bool IsEmberDuneName(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string lower = value.ToLowerInvariant();
            return lower.Contains("desert") || lower.Contains("ember dune") || lower.Contains("emberdune")
                || lower.Contains("arid") || lower.Contains("sundunes") || lower.Contains("savannah")
                || lower.Contains("oasis") || lower.Contains("ember") || lower.Contains("windsweep")
                || lower.Contains("i-03");
        }

        public static bool IsRainyMarshName(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string lower = value.ToLowerInvariant();
            return lower.Contains("rainy") || lower.Contains("marsh") || lower.Contains("wet")
                || lower.Contains("reedmarsh") || lower.Contains("lilywater")
                || lower.Contains("streamstone") || lower.Contains("rainleaf")
                || lower.Contains("sunbreak") || lower.Contains("i-02");
        }

        public static string ResolveOrderNpcPortraitId(string templateId, string customerName)
        {
            string probe = $"{templateId} {customerName}".ToLowerInvariant();
            if (probe.Contains("wood") || probe.Contains("carpenter")) return "N-01";
            if (probe.Contains("baker") || probe.Contains("bread") || probe.Contains("berry")) return "N-03";
            if (probe.Contains("merchant") || probe.Contains("paper")) return "N-05";
            if (probe.Contains("herb") || probe.Contains("healer")) return "N-07";
            if (probe.Contains("flower")) return "N-09";
            if (probe.Contains("tea") || probe.Contains("artisan")) return "N-11";
            if (probe.Contains("fair") || probe.Contains("island")) return "N-06";

            string hashKey = !string.IsNullOrEmpty(templateId) ? templateId : (customerName ?? "order");
            uint h = 2166136261u;
            foreach (char ch in hashKey)
            {
                h ^= ch;
                h *= 16777619u;
            }
            int idx = (int)(h % 12u) + 1;
            return "N-" + idx.ToString("00");
        }

        public static Sprite NpcPortrait(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            return Art(npcId);
        }

        public static Sprite AchievementBadge(string achievementOrMilestoneId)
        {
            if (string.IsNullOrEmpty(achievementOrMilestoneId)) return Art("A-01");
            string key = achievementOrMilestoneId.Trim().ToUpperInvariant();
            if (key.StartsWith("A-", StringComparison.Ordinal))
                return Art(key) ?? Art("A-01");

            switch (key)
            {
                case "M1_FIRST_HABITAT": return Art("A-01");
                case "M2_NEW_SPECIES": return Art("A-02");
                case "M3_RANK_UP": return Art("A-03");
                case "M4_ISLAND_STORY": return Art("A-04");
                case "ACH_FIRST_NATURE": return Art("A-05");
                case "ACH_HABITAT_3": return Art("A-06");
                case "ACH_HABITAT_6": return Art("A-07");
                case "ACH_FIRST_CREATURE": return Art("A-08");
                case "ACH_CONNECTION_DANCE": return Art("A-09");
                case "ACH_FIRST_CARE": return Art("A-10");
                case "ACH_HARVEST_10": return Art("A-11");
                default: return Art("A-01");
            }
        }

        public static Sprite GetBorderedSurfaceSprite(string cacheKey, Color fill, Color border, int radius = 16, float borderThickness = 1.5f)
        {
            string fullKey = "ProcSurf2x_" + cacheKey;
            if (spriteCache.TryGetValue(fullKey, out var cached) && cached != null)
                return cached;

            // Render at 2x texel density (pixelsPerUnit = 200f) so 9-sliced curved corners retain
            // sharp, full-saturation uniform strokes without bilinear thinning or corner washout.
            int r2 = Mathf.Max(radius, 4) * 2;
            float t2 = borderThickness > 0f && border.a > 0.004f ? Mathf.Max(2f, borderThickness * 2f) : 0f;
            int size = Mathf.Max(128, r2 * 2 + 32);
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = fullKey,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] px = new Color[size * size];

            const int ss = 4;
            float invSsSq = 1f / (ss * ss);
            bool transparentInterior = fill.a <= 0.004f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float insideCount = 0f;
                    float borderCount = 0f;

                    for (int sy = 0; sy < ss; sy++)
                    {
                        float py = y + (sy + 0.5f) / ss;
                        float dy = py < r2 ? r2 - py : (py > size - r2 ? py - (size - r2) : 0f);

                        for (int sx = 0; sx < ss; sx++)
                        {
                            float pxX = x + (sx + 0.5f) / ss;
                            float dx = pxX < r2 ? r2 - pxX : (pxX > size - r2 ? pxX - (size - r2) : 0f);

                            float dist = Mathf.Sqrt(dx * dx + dy * dy);
                            if (dist <= r2)
                            {
                                insideCount += 1f;
                                if (t2 > 0f && dist >= r2 - t2)
                                {
                                    borderCount += 1f;
                                }
                            }
                        }
                    }

                    if (insideCount <= 0.001f)
                    {
                        px[y * size + x] = Color.clear;
                    }
                    else if (transparentInterior)
                    {
                        float bAlpha = borderCount * invSsSq;
                        px[y * size + x] = bAlpha <= 0.002f
                            ? Color.clear
                            : new Color(border.r, border.g, border.b, border.a * bAlpha);
                    }
                    else
                    {
                        // Normalize border coverage strictly over covered interior samples so 45-degree
                        // corner texels never bleed interior/clear color into the stroke.
                        float borderFrac = borderCount / insideCount;
                        Color c = Color.Lerp(fill, border, borderFrac);
                        c.a *= (insideCount * invSsSq);
                        px[y * size + x] = c;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sp = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                200f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(r2, r2, r2, r2));
            spriteCache[fullKey] = sp;
            return sp;
        }

        public static float ComputeFitScale(Component anchorComponent, out Vector2 stageSize)
        {
            Canvas rootCanvas = anchorComponent != null ? anchorComponent.GetComponentInParent<Canvas>()?.rootCanvas : null;
            Vector2 pixels = rootCanvas != null && rootCanvas.scaleFactor > 0.01f
                ? ((RectTransform)rootCanvas.transform).rect.size * rootCanvas.scaleFactor
                : new Vector2(Screen.width, Screen.height);
            float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
            if (fit <= 0.01f) fit = 1f;
            stageSize = pixels / fit;

            float parentScale = anchorComponent != null ? anchorComponent.transform.lossyScale.x : 1f;
            if (parentScale <= 0.0001f)
            {
                parentScale = rootCanvas != null && rootCanvas.scaleFactor > 0.01f ? rootCanvas.scaleFactor : 1f;
            }
            return fit / parentScale;
        }

        public static float ComputeResponsiveModalScale(Component anchorComponent, float modalW, float modalH, float marginX = 48f, float marginY = 92f)
        {
            float baseScale = ComputeFitScale(anchorComponent, out Vector2 stageSize);
            float availW = Mathf.Max(320f, stageSize.x - marginX);
            float availH = Mathf.Max(240f, stageSize.y - marginY);
            float clamp = Mathf.Min(1f, availW / Mathf.Max(1f, modalW), availH / Mathf.Max(1f, modalH));
            return baseScale * Mathf.Max(0.45f, clamp);
        }

        // ---------------------------------------------------------
        // Shared UI Builder Helpers (used across Phase 4 & 5 UIs)
        // ---------------------------------------------------------

        public static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void PlaceTopRight(RectTransform rt, float xFromRight, float yFromTop, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-xFromRight, -yFromTop);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void Stretch(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        public static void StretchHorizontal(RectTransform rt, float padX = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(padX, 0f);
            rt.offsetMax = new Vector2(-padX, 0f);
        }

        public static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string text,
            float size,
            Color color,
            bool headingFont = false,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft,
            bool wrap = false)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            tmp.font = headingFont ? (Heading ?? Body) : Body;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            if (!wrap)
            {
                // Keep exact left/right bounds for horizontal Ellipsis while giving symmetric
                // vertical slack so snug heading/pill heights never collapse all glyphs.
                tmp.margin = new Vector4(0f, -3f, 0f, -3f);
            }
            tmp.raycastTarget = false;
            return tmp;
        }

        public static void ApplyButtonDisabledNeutral(Button btn)
        {
            if (btn == null) return;
            ColorBlock cb = btn.colors;
            cb.disabledColor = Color.white;
            btn.colors = cb;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        public static Image CreateRoundedSurface(
            Transform parent,
            string name,
            Color fill,
            Color border,
            int radius = 16,
            float borderThickness = 1.5f,
            float shadowDepth = 3f,
            float shadowAlpha = 0.14f,
            bool raycastTarget = false)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image img = obj.GetComponent<Image>();
            string key = $"{fill.r:F2}_{fill.g:F2}_{fill.b:F2}_{fill.a:F2}_{border.r:F2}_{border.g:F2}_{border.b:F2}_{border.a:F2}_{radius}_{borderThickness:F1}";
            img.sprite = GetBorderedSurfaceSprite(key, fill, border, radius, borderThickness);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = raycastTarget;
            if (shadowDepth > 0f && shadowAlpha > 0f)
                AddSoftElevation(obj, shadowDepth, shadowAlpha);
            return img;
        }

        public static void StyleInputField(
            TMP_InputField input,
            Image bgImg,
            int radius = 10,
            Color? normalFill = null,
            Color? focusBorder = null,
            float textSize = 15f)
        {
            if (input == null || bgImg == null) return;
            Color fill = normalFill ?? Surface;
            Color focus = focusBorder ?? Primary;

            string normalKey = $"InputNorm_{fill.r:F2}_{fill.g:F2}_{fill.b:F2}_{radius}";
            string focusKey = $"InputFocus_{fill.r:F2}_{fill.g:F2}_{fill.b:F2}_{focus.r:F2}_{focus.g:F2}_{focus.b:F2}_{radius}";
            Sprite normalSprite = GetBorderedSurfaceSprite(normalKey, Color.white, Edge, radius, 1.4f);
            Sprite focusSprite = GetBorderedSurfaceSprite(focusKey, Color.white, focus, radius, 1.8f);

            bgImg.sprite = normalSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = fill;
            bgImg.raycastTarget = true;

            input.transition = Selectable.Transition.None;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.selectionColor = new Color(Success.r, Success.g, Success.b, 0.25f);
            input.customCaretColor = true;
            input.caretColor = Primary;
            input.caretWidth = 2;

            if (input.textViewport != null)
            {
                input.textViewport.anchorMin = Vector2.zero;
                input.textViewport.anchorMax = Vector2.one;
                input.textViewport.offsetMin = new Vector2(10f, 2f);
                input.textViewport.offsetMax = new Vector2(-10f, -2f);
            }

            if (input.textComponent != null)
            {
                input.textComponent.fontSize = textSize;
                input.textComponent.margin = Vector4.zero;
                input.textComponent.raycastTarget = false;
            }
            if (input.placeholder is TextMeshProUGUI ph)
            {
                ph.fontSize = Mathf.Max(11f, textSize - 1f);
                ph.margin = Vector4.zero;
                ph.raycastTarget = false;
            }

            input.onSelect.AddListener(_ =>
            {
                if (bgImg != null) bgImg.sprite = focusSprite;
            });
            input.onDeselect.AddListener(_ =>
            {
                if (bgImg != null) bgImg.sprite = normalSprite;
            });
        }

        public static void SetPillButtonColors(
            Button btn,
            Color fill,
            Color border,
            Color foreground,
            int radius = 14)
        {
            if (btn == null) return;
            if (btn.targetGraphic is Image bgImg)
            {
                int r = Mathf.Max(6, radius);
                string key = $"PillCustom_{border.r:F2}_{border.g:F2}_{border.b:F2}_{border.a:F2}_{r}";
                bgImg.sprite = border.a > 0.01f
                    ? GetBorderedSurfaceSprite(key, Color.white, border, r, 1.4f)
                    : GetCapsuleSprite(r * 2);
                bgImg.type = Image.Type.Sliced;
                bgImg.color = fill;
            }
            Transform row = btn.transform.Find("Content");
            if (row != null)
            {
                var ic = row.Find("Icon")?.GetComponent<Image>();
                if (ic != null) ic.color = foreground;
                var lbl = row.Find("Label")?.GetComponent<TextMeshProUGUI>();
                if (lbl != null) lbl.color = foreground;
                if (row is RectTransform rowRt)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);
            }
        }

        public static Button CreatePillButton(
            Transform parent,
            string name,
            string label,
            string glyphId,
            bool primary,
            float fontSize,
            Action onClick,
            out Image bgImg,
            out Image iconImg,
            out TextMeshProUGUI labelTmp,
            int radius = 14)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);

            int r = Mathf.Max(6, radius);
            bgImg = obj.GetComponent<Image>();
            bgImg.sprite = primary
                ? (radius > 0 ? GetCapsuleSprite(radius * 2) : PillSprite)
                : GetBorderedSurfaceSprite($"SecPill_R{r}", Color.white, Edge, r, 1.4f);
            bgImg.type = Image.Type.Sliced;
            bgImg.color = primary ? Primary : Surface;
            bgImg.raycastTarget = true;
            AddSoftElevation(obj, primary ? 3f : 2.5f, primary ? 0.18f : 0.14f);

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ApplyButtonDisabledNeutral(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            Color fg = primary ? Color.white : Text;
            Sprite sp = !string.IsNullOrEmpty(glyphId) ? Glyph(glyphId) : null;
            iconImg = null;

            GameObject row = new GameObject("Content", typeof(RectTransform));
            row.transform.SetParent(obj.transform, false);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = Vector2.zero;
            rowRt.anchorMax = Vector2.one;
            rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.offsetMin = new Vector2(10f, 0f);
            rowRt.offsetMax = new Vector2(-10f, 0f);

            if (sp != null && !string.IsNullOrEmpty(label))
            {
                HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.spacing = 7f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                float iconSize = Mathf.Round(fontSize * 1.25f);
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                icObj.transform.SetParent(row.transform, false);
                icObj.GetComponent<RectTransform>().sizeDelta = new Vector2(iconSize, iconSize);
                LayoutElement icLe = icObj.GetComponent<LayoutElement>();
                icLe.preferredWidth = iconSize;
                icLe.preferredHeight = iconSize;
                iconImg = icObj.GetComponent<Image>();
                iconImg.sprite = sp;
                iconImg.preserveAspect = true;
                iconImg.color = fg;
                iconImg.raycastTarget = false;

                labelTmp = CreateLabel(row.transform, "Label", label, fontSize, fg, true, TextAlignmentOptions.Center);
                labelTmp.overflowMode = TextOverflowModes.Ellipsis;
                labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
                labelTmp.rectTransform.sizeDelta = new Vector2(0f, fontSize * 1.55f);
            }
            else if (sp != null)
            {
                float iconSize = Mathf.Round(fontSize * 1.25f);
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icObj.transform.SetParent(row.transform, false);
                RectTransform icRt = icObj.GetComponent<RectTransform>();
                icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
                icRt.anchoredPosition = Vector2.zero;
                icRt.sizeDelta = new Vector2(iconSize, iconSize);
                iconImg = icObj.GetComponent<Image>();
                iconImg.sprite = sp;
                iconImg.preserveAspect = true;
                iconImg.color = fg;
                iconImg.raycastTarget = false;
                labelTmp = null;
            }
            else
            {
                labelTmp = CreateLabel(row.transform, "Label", label, fontSize, fg, true, TextAlignmentOptions.Center);
                labelTmp.overflowMode = TextOverflowModes.Ellipsis;
                labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
                Stretch(labelTmp.rectTransform);
            }

            return btn;
        }

        public static Button CreateSubTabButton(
            Transform parent,
            string name,
            string label,
            string glyphId,
            float fontSize,
            Action onClick,
            out Image bgImg,
            out Image iconImg,
            out TextMeshProUGUI labelTmp,
            out Shadow shadow)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);

            bgImg = obj.GetComponent<Image>();
            bgImg.sprite = GetCapsuleSprite(34);
            bgImg.type = Image.Type.Sliced;
            bgImg.raycastTarget = true;
            AddSoftElevation(obj, 2f, 0.14f);
            shadow = obj.GetComponent<Shadow>();

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ApplyButtonDisabledNeutral(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            Sprite sp = !string.IsNullOrEmpty(glyphId) ? Glyph(glyphId) : null;
            iconImg = null;
            float iconSize = Mathf.Round(fontSize * 1.25f);
            if (sp != null)
            {
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icObj.transform.SetParent(obj.transform, false);
                RectTransform icRt = icObj.GetComponent<RectTransform>();
                icRt.anchorMin = icRt.anchorMax = new Vector2(0f, 0.5f);
                icRt.pivot = new Vector2(0f, 0.5f);
                icRt.anchoredPosition = new Vector2(12f, 0f);
                icRt.sizeDelta = new Vector2(iconSize, iconSize);
                iconImg = icObj.GetComponent<Image>();
                iconImg.sprite = sp;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            labelTmp = CreateLabel(obj.transform, "Label", label, fontSize, Text, false, sp != null ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
            labelTmp.enableAutoSizing = true;
            labelTmp.fontSizeMin = 9.5f;
            labelTmp.fontSizeMax = fontSize;
            RectTransform lrt = labelTmp.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(sp != null ? (iconSize + 17f) : 8f, 0f);
            lrt.offsetMax = new Vector2(-8f, 0f);
            return btn;
        }

        public static void SetSubTabActive(Image bg, Image icon, TextMeshProUGUI label, Shadow shadow, bool active, bool darkActivePill = false)
        {
            if (bg != null)
            {
                bg.sprite = darkActivePill
                    ? GetCapsuleSprite(34)
                    : GetBorderedSurfaceSprite(
                        active ? "SubTabActive" : "SubTabInactive",
                        active ? Slot : new Color(0.90f, 0.88f, 0.84f, 1f),
                        active ? new Color(0.84f, 0.80f, 0.74f, 1f) : new Color(0.86f, 0.83f, 0.78f, 1f),
                        13,
                        1.2f);
                bg.color = darkActivePill
                    ? (active ? Primary : new Color(0.89f, 0.87f, 0.83f, 1f))
                    : Color.white;
            }
            if (shadow != null) shadow.enabled = active;
            Color fg = darkActivePill
                ? (active ? Color.white : new Color(0.36f, 0.32f, 0.28f, 1f))
                : (active ? Text : new Color(0.41f, 0.36f, 0.31f, 1f));
            if (icon != null) icon.color = fg;
            if (label != null) label.color = fg;
        }

        public static Button CreateCloseButton(Transform parent, float xFromRight, float yFromTop, Action onClick, float size = 34f)
        {
            GameObject obj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            PlaceTopRight(obj.GetComponent<RectTransform>(), xFromRight, yFromTop, size, size);

            Image bg = obj.GetComponent<Image>();
            bg.sprite = GetCapsuleSprite(Mathf.RoundToInt(size));
            bg.type = Image.Type.Sliced;
            bg.color = Inset;
            bg.raycastTarget = true;

            GameObject icObj = new GameObject("X", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(obj.transform, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
            icRt.sizeDelta = new Vector2(size * 0.44f, size * 0.44f);
            Image ic = icObj.GetComponent<Image>();
            ic.sprite = Glyph("Close");
            ic.preserveAspect = true;
            ic.color = Text;
            ic.raycastTarget = false;

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = bg;
            ApplyButtonDisabledNeutral(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static RectTransform CreateCoinChip(Transform parent, float xFromRight, float yFromTop, out TextMeshProUGUI valueText, Sprite coinSprite, float width = 122f, float height = 34f)
        {
            GameObject chipObj = new GameObject("CoinBalanceChip", typeof(RectTransform), typeof(Image));
            chipObj.transform.SetParent(parent, false);
            RectTransform rt = chipObj.GetComponent<RectTransform>();
            PlaceTopRight(rt, xFromRight, yFromTop, width, height);

            Image bg = chipObj.GetComponent<Image>();
            bg.sprite = GetCapsuleSprite(Mathf.RoundToInt(height));
            bg.type = Image.Type.Sliced;
            bg.color = Primary;
            bg.raycastTarget = false;
            AddSoftElevation(chipObj, 2f, 0.16f);

            GameObject icObj = new GameObject("Coin", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(rt, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(10f, 0f);
            icRt.sizeDelta = new Vector2(height - 12f, height - 12f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = coinSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            valueText = CreateLabel(rt, "BalanceText", "0", 14.5f, Color.white, true, TextAlignmentOptions.MidlineRight);
            valueText.enableAutoSizing = true;
            valueText.fontSizeMin = 11f;
            valueText.fontSizeMax = 15.5f;
            RectTransform vtRt = valueText.rectTransform;
            vtRt.anchorMin = Vector2.zero;
            vtRt.anchorMax = Vector2.one;
            vtRt.offsetMin = new Vector2(height + 2f, 0f);
            vtRt.offsetMax = new Vector2(-12f, 0f);
            return rt;
        }

        public static Image CreateSelectionBorder(Transform parent, int radius = 22, float thickness = 2.6f)
        {
            GameObject obj = new GameObject("SelectionBorder", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Stretch(obj.GetComponent<RectTransform>());
            Image img = obj.GetComponent<Image>();
            img.sprite = GetBorderedSurfaceSprite($"SelOutline_{radius}_{thickness:F1}", Color.clear, Primary, radius, thickness);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Creates a resolution-independent vector rounded-rect surface (rectangular mesh core +
        /// true circular corner arcs + uniform perimeter border stroke) using RoundedCapsuleGraphic.
        /// Eliminates 9-slice corner fading or scaling blur across any aspect ratio or DPI.
        /// </summary>
        public static RoundedCapsuleGraphic CreateVectorSurface(
            Transform parent,
            string name,
            Color fill,
            Color border,
            float radius = 16f,
            float borderThickness = 1.5f,
            float shadowDepth = 3f,
            float shadowAlpha = 0.14f,
            bool fullCapsule = false,
            bool raycastTarget = false)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic));
            obj.transform.SetParent(parent, false);
            RoundedCapsuleGraphic g = obj.GetComponent<RoundedCapsuleGraphic>();
            g.ConfigurePill(
                fill,
                border,
                radius: radius,
                fullCapsule: fullCapsule,
                borderWidth: borderThickness,
                shadowAlpha: shadowDepth > 0f ? shadowAlpha : 0f,
                shadowDepth: shadowDepth,
                shadowBlur: shadowDepth > 0f ? shadowDepth * 1.8f : 0f);
            g.raycastTarget = raycastTarget;
            return g;
        }

        /// <summary>
        /// Creates a resolution-independent vector selection outline stretched over its parent container.
        /// Toggle via outline.enabled without any 9-slice corner distortion.
        /// </summary>
        public static RoundedCapsuleGraphic CreateVectorOutline(
            Transform parent,
            float radius = 20f,
            float thickness = 2.5f,
            Color? outlineColor = null)
        {
            GameObject obj = new GameObject("SelectionBorder", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
            obj.transform.SetParent(parent, false);
            Stretch(obj.GetComponent<RectTransform>());
            RoundedCapsuleGraphic g = obj.GetComponent<RoundedCapsuleGraphic>();
            g.ConfigurePill(
                Color.clear,
                outlineColor ?? Primary,
                radius: radius,
                fullCapsule: false,
                borderWidth: thickness,
                shadowAlpha: 0f,
                shadowDepth: 0f,
                shadowBlur: 0f);
            g.raycastTarget = false;
            return g;
        }

        public static Button CreateVectorPillButton(
            Transform parent,
            string name,
            string label,
            string glyphId,
            bool primary,
            float fontSize,
            Action onClick,
            out RoundedCapsuleGraphic bgGraphic,
            out Image iconImg,
            out TextMeshProUGUI labelTmp,
            float radius = 14f,
            bool fullCapsule = false)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
            obj.transform.SetParent(parent, false);

            bgGraphic = obj.GetComponent<RoundedCapsuleGraphic>();
            bgGraphic.ConfigurePill(
                primary ? Primary : Surface,
                primary ? Color.clear : Edge,
                radius: radius,
                fullCapsule: fullCapsule,
                borderWidth: primary ? 0f : 1.4f,
                shadowAlpha: primary ? 0.18f : 0.14f,
                shadowDepth: primary ? 3f : 2.5f,
                shadowBlur: primary ? 5.5f : 4.5f);
            bgGraphic.raycastTarget = true;

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = bgGraphic;
            ApplyButtonDisabledNeutral(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            Color fg = primary ? Color.white : Text;
            Sprite sp = !string.IsNullOrEmpty(glyphId) ? Glyph(glyphId) : null;
            iconImg = null;

            GameObject row = new GameObject("Content", typeof(RectTransform));
            row.transform.SetParent(obj.transform, false);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            Stretch(rowRt);
            rowRt.offsetMin = new Vector2(10f, 0f);
            rowRt.offsetMax = new Vector2(-10f, 0f);

            if (sp != null && !string.IsNullOrEmpty(label))
            {
                HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.spacing = 7f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                float iconSize = Mathf.Round(fontSize * 1.25f);
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                icObj.transform.SetParent(row.transform, false);
                icObj.GetComponent<RectTransform>().sizeDelta = new Vector2(iconSize, iconSize);
                LayoutElement icLe = icObj.GetComponent<LayoutElement>();
                icLe.preferredWidth = iconSize;
                icLe.preferredHeight = iconSize;
                iconImg = icObj.GetComponent<Image>();
                iconImg.sprite = sp;
                iconImg.preserveAspect = true;
                iconImg.color = fg;
                iconImg.raycastTarget = false;

                labelTmp = CreateLabel(row.transform, "Label", label, fontSize, fg, true, TextAlignmentOptions.Center);
                labelTmp.overflowMode = TextOverflowModes.Ellipsis;
                labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
                labelTmp.rectTransform.sizeDelta = new Vector2(0f, fontSize * 1.55f);
            }
            else if (sp != null)
            {
                float iconSize = Mathf.Round(fontSize * 1.25f);
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icObj.transform.SetParent(row.transform, false);
                RectTransform icRt = icObj.GetComponent<RectTransform>();
                icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
                icRt.anchoredPosition = Vector2.zero;
                icRt.sizeDelta = new Vector2(iconSize, iconSize);
                iconImg = icObj.GetComponent<Image>();
                iconImg.sprite = sp;
                iconImg.preserveAspect = true;
                iconImg.color = fg;
                iconImg.raycastTarget = false;
                labelTmp = null;
            }
            else
            {
                labelTmp = CreateLabel(row.transform, "Label", label, fontSize, fg, true, TextAlignmentOptions.Center);
                labelTmp.overflowMode = TextOverflowModes.Ellipsis;
                labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
                Stretch(labelTmp.rectTransform);
            }

            return btn;
        }

        public static void SetVectorPillButtonColors(
            Button btn,
            Color fill,
            Color border,
            Color foreground,
            float borderThickness = -1f)
        {
            if (btn == null) return;
            if (btn.targetGraphic is RoundedCapsuleGraphic bg)
            {
                float resolvedBorderW = borderThickness >= 0f ? borderThickness : (border.a > 0.01f ? 1.4f : 0f);
                bg.SetStyleColors(fill, border, resolvedBorderW);
                bg.color = Color.white;
            }
            Transform row = btn.transform.Find("Content");
            if (row != null)
            {
                var ic = row.Find("Icon")?.GetComponent<Image>();
                if (ic != null) ic.color = foreground;
                var lbl = row.Find("Label")?.GetComponent<TextMeshProUGUI>();
                if (lbl != null) lbl.color = foreground;
                if (row is RectTransform rowRt)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);
            }
        }

        public static Sprite GetCircleSprite()
        {
            const string key = "ProcCircleDisc_32";
            if (spriteCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = key,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] px = new Color[size * size];
            const float center = (size - 1) * 0.5f;
            const float radius = 14.2f;
            const int ss = 4;
            float invSsSq = 1f / (ss * ss);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float aSum = 0f;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        float py = y + (sy + 0.5f) / ss - center;
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float pxX = x + (sx + 0.5f) / ss - center;
                            if (Mathf.Sqrt(pxX * pxX + py * py) <= radius)
                                aSum += 1f;
                        }
                    }
                    float a = aSum * invSsSq;
                    px[y * size + x] = a <= 0.002f ? Color.clear : new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            spriteCache[key] = sp;
            return sp;
        }

        public static Sprite GetSliderKnobSprite()
        {
            const string key = "ProcSliderKnob_64";
            if (spriteCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = key,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] px = new Color[size * size];
            const float center = (size - 1) * 0.5f;
            const float outerR = 29f;
            const float ringThickness = 6.5f;
            const int ss = 4;
            float invSsSq = 1f / (ss * ss);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float aSum = 0f;
                    float ringSum = 0f;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        float py = y + (sy + 0.5f) / ss - center;
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float pxX = x + (sx + 0.5f) / ss - center;
                            float d = Mathf.Sqrt(pxX * pxX + py * py);
                            if (d <= outerR)
                            {
                                aSum += 1f;
                                if (d >= outerR - ringThickness)
                                    ringSum += 1f;
                            }
                        }
                    }
                    float a = aSum * invSsSq;
                    if (a <= 0.002f)
                    {
                        px[y * size + x] = Color.clear;
                    }
                    else
                    {
                        float rT = ringSum / Mathf.Max(0.0001f, aSum);
                        Color c = Color.Lerp(Surface, Primary, rT);
                        c.a *= a;
                        px[y * size + x] = c;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            spriteCache[key] = sp;
            return sp;
        }

        public static Slider CreateCleanSlider(Transform parent, string name, float trackHeight = 8f, float knobDiameter = 22f)
        {
            float totalH = Mathf.Max(knobDiameter + 4f, 28f);
            float padX = knobDiameter * 0.5f;

            GameObject sliderObj = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderObj.transform.SetParent(parent, false);
            Slider slider = sliderObj.GetComponent<Slider>();
            slider.wholeNumbers = true;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };

            // Recessed track
            GameObject trackObj = new GameObject("Track", typeof(RectTransform), typeof(Image));
            trackObj.transform.SetParent(sliderObj.transform, false);
            RectTransform trRt = trackObj.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0.5f);
            trRt.anchorMax = new Vector2(1f, 0.5f);
            trRt.pivot = new Vector2(0.5f, 0.5f);
            trRt.offsetMin = new Vector2(padX, -trackHeight * 0.5f);
            trRt.offsetMax = new Vector2(-padX, trackHeight * 0.5f);
            Image trImg = trackObj.GetComponent<Image>();
            trImg.sprite = GetBorderedSurfaceSprite("SliderTrack_R8", Inset, Edge, 8, 1.5f);
            trImg.type = Image.Type.Sliced;
            trImg.pixelsPerUnitMultiplier = 2.5f;
            trImg.color = Color.white;
            trImg.raycastTarget = false;

            // Fill area
            GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.pivot = new Vector2(0.5f, 0.5f);
            faRt.offsetMin = new Vector2(padX, -trackHeight * 0.5f);
            faRt.offsetMax = new Vector2(-padX, trackHeight * 0.5f);

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fillObj.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.sizeDelta = Vector2.zero;
            fRt.anchoredPosition = Vector2.zero;
            Image fImg = fillObj.GetComponent<Image>();
            fImg.sprite = GetBorderedSurfaceSprite("SliderFill_R8", Primary, Color.clear, 8, 0f);
            fImg.type = Image.Type.Sliced;
            fImg.pixelsPerUnitMultiplier = 2.5f;
            fImg.color = Color.white;
            fImg.raycastTarget = false;
            slider.fillRect = fRt;

            // Handle area: explicit height = knobDiameter and handle sizeDelta.y = 0 so Unity's Slider never stretches knob into an oval
            GameObject handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = new Vector2(0f, 0.5f);
            haRt.anchorMax = new Vector2(1f, 0.5f);
            haRt.pivot = new Vector2(0.5f, 0.5f);
            haRt.offsetMin = new Vector2(padX, -knobDiameter * 0.5f);
            haRt.offsetMax = new Vector2(-padX, knobDiameter * 0.5f);

            GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObj.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleObj.GetComponent<RectTransform>();
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.sizeDelta = new Vector2(knobDiameter, 0f);
            Image hImg = handleObj.GetComponent<Image>();
            hImg.sprite = GetSliderKnobSprite();
            hImg.preserveAspect = true;
            hImg.color = Color.white;
            hImg.raycastTarget = true;
            AddSoftElevation(handleObj, 2f, 0.22f);
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;

            sliderObj.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, totalH);
            return slider;
        }

        public static Button CreateIconSquareButton(Transform parent, string name, string glyphName, float w, float h, Action onClick, bool surfaceBg = true)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);

            Image bg = btnObj.GetComponent<Image>();
            bg.sprite = GetBorderedSurfaceSprite(
                surfaceBg ? "SqBtnSurf_R10" : "SqBtnInset_R10",
                surfaceBg ? Surface : Inset,
                Edge,
                10,
                1.2f);
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            bg.raycastTarget = true;
            AddSoftElevation(btnObj, 2f, 0.14f);

            GameObject icObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(rt, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
            float icSize = Mathf.Min(w, h) * 0.48f;
            icRt.sizeDelta = new Vector2(icSize, icSize);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = Glyph(glyphName);
            icImg.preserveAspect = true;
            icImg.color = Text;
            icImg.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = bg;
            ApplyButtonDisabledNeutral(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static Sprite CreaturePortrait(string canonicalName)
        {
            if (string.IsNullOrEmpty(canonicalName)) return null;
            return LoadOrWrapSprite("UI/Production/Creatures/Portraits/" + canonicalName, Vector4.zero, false, false)
                ?? LoadOrWrapSprite("UI/Production/Creatures/" + canonicalName, Vector4.zero, false, false);
        }

        public static Sprite HybridAuraIcon(string speciesId, BiomeAffinity affinity)
        {
            string key = HybridPassiveCatalog.NormalizeKey(speciesId);
            return LoadOrWrapSprite("UI/Production/Creatures/AuraIcons/" + key, Vector4.zero, false, false)
                ?? BiomeEmblem(affinity.ToString());
        }

        public static Sprite CreatureDetailArt(string canonicalName)
        {
            if (string.IsNullOrEmpty(canonicalName)) return null;
            return LoadOrWrapSprite("UI/Production/Creatures/" + canonicalName, Vector4.zero, false, false);
        }

        public static Sprite RankGlyph(int rankOneToThree)
        {
            int r = Mathf.Clamp(rankOneToThree, 1, 3);
            return Glyph("Rank" + r);
        }

        public static Sprite FootprintGlyph(int hexCount)
        {
            if (hexCount >= 10) return Glyph("Footprint10");
            if (hexCount >= 6) return Glyph("Footprint6");
            return Glyph("Footprint3");
        }

        public static Sprite BiomeEmblem(string biomeNameOrAffinity)
        {
            if (string.IsNullOrEmpty(biomeNameOrAffinity)) return Art("B-01");
            string lower = biomeNameOrAffinity.ToLowerInvariant();
            if (lower.Contains("leafwood")) return Art("B-01");
            if (lower.Contains("bloomfield")) return Art("B-02");
            if (lower.Contains("windheath")) return Art("B-03");
            if (lower.Contains("reedmarsh")) return Art("B-04");
            if (lower.Contains("lilywater")) return Art("B-05");
            if (lower.Contains("streamstone")) return Art("B-06");
            if (lower.Contains("rainleaf")) return Art("B-07");
            if (lower.Contains("sundunes")) return Art("B-08");
            if (lower.Contains("savannah")) return Art("B-09");
            if (lower.Contains("oasis")) return Art("B-10");
            if (lower.Contains("ember")) return Art("B-11");
            if (lower.Contains("crystalglade")) return Art("B-12");
            if (lower.Contains("frostspire")) return Art("B-13");
            if (lower.Contains("driftfloe")) return Art("B-14");
            if (lower.Contains("aurorafield")) return Art("B-15");
            if (lower.Contains("eden") && lower.Contains("night")) return Art("B-17");
            if (lower.Contains("eden")) return Art("B-16");
            if (lower.Contains("mothhaven") && lower.Contains("night")) return Art("B-19");
            if (lower.Contains("mothhaven")) return Art("B-18");
            if (lower.Contains("starwell") && lower.Contains("night")) return Art("B-21");
            if (lower.Contains("starwell")) return Art("B-20");
            return Art("B-01");
        }

        public static Sprite PhaseFlipIcon(bool isNight)
        {
            return Art(isNight ? "Icon_PhaseFlip_Night" : "Icon_PhaseFlip_Day");
        }

        public static Sprite SurfaceSprite
        {
            get
            {
                if (surfaceSprite == null)
                    surfaceSprite = LoadOrWrapSprite("UI/Production/Surfaces/Surface", new Vector4(24, 24, 24, 24), false, false) ?? CreateProceduralSurface(false);
                return surfaceSprite;
            }
        }

        // Aliases of the shared rounded surface (tint via Image.color). Pills use a dedicated smooth 28px capsule 9-slice.
        public static Sprite WindowSprite => SurfaceSprite;
        public static Sprite PillSprite => GetBorderedSurfaceSprite("Pill_Capsule_R28", Color.white, Color.clear, 28, 0f);

        public static Sprite GetCapsuleSprite(int height)
        {
            int r = Mathf.Max(6, height / 2);
            return GetBorderedSurfaceSprite("Capsule_H" + height, Color.white, Color.clear, r, 0f);
        }

        public static Sprite ButtonPrimarySprite => GetBorderedSurfaceSprite("BtnPrimary_R28", Color.white, Color.clear, 28, 0f);
        public static Sprite ButtonSecondarySprite => GetBorderedSurfaceSprite("BtnSecondary_R28", Color.white, Color.clear, 28, 0f);

        public static Sprite BorderSprite
        {
            get
            {
                if (borderSprite == null)
                    borderSprite = LoadOrWrapSprite("UI/Production/Surfaces/Border", new Vector4(24, 24, 24, 24), false, false) ?? CreateProceduralSurface(true);
                return borderSprite;
            }
        }

        /// <summary>
        /// Adds a cozy 3D bottom bevel/lip and soft drop shadow to cards, item slots, and pills (matching P-00 / P-01 mockups).
        /// </summary>
        public static void AddSoftElevation(GameObject target, float depth = 3f, float shadowAlpha = 0.14f)
        {
            if (target == null) return;

            var lip = target.AddComponent<Shadow>();
            lip.effectColor = new Color(0.24f, 0.19f, 0.14f, shadowAlpha);
            lip.effectDistance = new Vector2(0f, -depth);
            lip.useGraphicAlpha = true;

            var ambient = target.AddComponent<Shadow>();
            ambient.effectColor = new Color(0.20f, 0.16f, 0.12f, shadowAlpha * 0.55f);
            ambient.effectDistance = new Vector2(0f, -(depth + 2.5f));
            ambient.useGraphicAlpha = true;
        }

        public static void ApplyToSkin(ResourceInventoryUISkin skin)
        {
            if (skin == null) return;
            if (Body != null) skin.font = Body;
            var surf = SurfaceSprite;
            if (surf != null)
            {
                skin.panelHabitat = skin.windowMain = skin.surfaceInset = surf;
                skin.buttonPrimary = skin.buttonSecondary = skin.buttonIcon = surf;
                skin.slotResource = skin.slotLocked = surf;
            }
            if (BorderSprite != null) skin.slotSelected = BorderSprite;
            var g01 = Glyph("G-01"); if (g01 != null) skin.iconWarehouse = g01;
            var close = Glyph("Close"); if (close != null) skin.iconClose = close;
            var lockSp = Glyph("Lock"); if (lockSp != null) skin.iconLock = lockSp;
            skin.ivory = Window;
            skin.forest = Text;
            skin.sage = Success;
            skin.muted = Muted;
            skin.panelPPU = skin.windowPPU = skin.insetPPU = skin.buttonPPU = 1f;
        }

        private static Sprite LoadOrWrapSprite(string resourcePath, Vector4 border, bool isGlyph, bool pureWhiteMask)
        {
            if (spriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;

            var sp = Resources.Load<Sprite>(resourcePath);
            Texture2D rawTex = sp != null ? sp.texture : Resources.Load<Texture2D>(resourcePath);
            if (rawTex == null)
                return null;

            if (isGlyph)
            {
                var smooth = CreateSmoothGlyphSprite(rawTex, border, pureWhiteMask);
                if (smooth != null)
                {
                    spriteCache[resourcePath] = smooth;
                    return smooth;
                }
            }

            if (sp != null)
            {
                spriteCache[resourcePath] = sp;
                return sp;
            }

            rawTex.filterMode = FilterMode.Bilinear;
            sp = Sprite.Create(
                rawTex,
                new Rect(0, 0, rawTex.width, rawTex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border);
            spriteCache[resourcePath] = sp;
            return sp;
        }

        private static Sprite CreateSmoothGlyphSprite(Texture2D sourceTex, Vector4 border, bool pureWhiteMask)
        {
            if (sourceTex == null) return null;
            try
            {
                const int targetSize = 64;
                sourceTex.filterMode = FilterMode.Bilinear;

                // Progressive 2x GPU supersampling down to 64x64 + full CPU mipChain generation
                RenderTexture prevRt = null;
                int curSize = Mathf.Max(targetSize, Mathf.ClosestPowerOfTwo(sourceTex.width) / 2);
                Texture currentSrc = sourceTex;

                while (curSize > targetSize)
                {
                    var nextRt = RenderTexture.GetTemporary(curSize, curSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                    nextRt.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(currentSrc, nextRt);
                    if (prevRt != null) RenderTexture.ReleaseTemporary(prevRt);
                    prevRt = nextRt;
                    currentSrc = prevRt;
                    curSize /= 2;
                }

                var finalRt = RenderTexture.GetTemporary(targetSize, targetSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                finalRt.filterMode = FilterMode.Bilinear;
                Graphics.Blit(currentSrc, finalRt);
                if (prevRt != null) RenderTexture.ReleaseTemporary(prevRt);

                var prevActive = RenderTexture.active;
                RenderTexture.active = finalRt;

                var smoothTex = new Texture2D(targetSize, targetSize, TextureFormat.RGBA32, true)
                {
                    name = sourceTex.name + "_SmoothMip",
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 4
                };
                smoothTex.ReadPixels(new Rect(0, 0, targetSize, targetSize), 0, 0, false);
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(finalRt);

                if (pureWhiteMask)
                {
                    // Ensure 100% pure-white RGB at all alpha values so bilinear/trilinear mip levels never bleed dark halos
                    var cols = smoothTex.GetPixels32();
                    for (int i = 0; i < cols.Length; i++)
                    {
                        byte a = cols[i].a;
                        if (a <= 8) a = 0;
                        cols[i] = new Color32(255, 255, 255, a);
                    }
                    smoothTex.SetPixels32(cols);
                }

                smoothTex.Apply(true, false);

                return Sprite.Create(
                    smoothTex,
                    new Rect(0, 0, targetSize, targetSize),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    border);
            }
            catch
            {
                return null;
            }
        }

        private static TMP_FontAsset CreateRuntimeFontAsset(string resourceFontPath, string assetName)
        {
            var sourceFont = Resources.Load<Font>(resourceFontPath);
            if (sourceFont == null) return null;
            try
            {
                var fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont, 64, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic);
                if (fontAsset != null)
                {
                    fontAsset.name = assetName;
                    fontAsset.TryAddCharacters(VietnameseChars, out _);
                }
                return fontAsset;
            }
            catch
            {
                return null;
            }
        }

        private static float SdfSegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = Vector2.Dot(ab, ab);
            float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + t * ab);
        }

        public static Sprite GetRightArrowSprite()
        {
            if (rightArrowSprite != null) return rightArrowSprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            const float stroke = 5.4f;
            Vector2 tail = new Vector2(12f, 32f);
            Vector2 tip = new Vector2(51f, 32f);
            Vector2 topWing = new Vector2(36f, 46f);
            Vector2 botWing = new Vector2(36f, 18f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float dShaft = SdfSegmentDistance(p, tail, tip);
                    float dTop = SdfSegmentDistance(p, topWing, tip);
                    float dBot = SdfSegmentDistance(p, botWing, tip);
                    float minD = Mathf.Min(dShaft, Mathf.Min(dTop, dBot));
                    float alpha = Mathf.Clamp01(stroke * 0.5f + 0.9f - minD);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            rightArrowSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return rightArrowSprite;
        }

        public static Sprite GetOrCreateLitFivePointStarSprite()
        {
            if (litFivePointStarSprite != null) return litFivePointStarSprite;
            litFivePointStarSprite = BuildFivePointStarSprite(
                "LitFivePointStar_128",
                rimWidth: 0.105f,
                topColor: new Color(1f, 0.88f, 0.28f, 1f),
                bottomColor: new Color(0.94f, 0.58f, 0.04f, 1f),
                rimColor: new Color(0.42f, 0.22f, 0.02f, 1f));
            return litFivePointStarSprite;
        }

        public static Sprite GetOrCreateUnlitFivePointStarSprite()
        {
            if (unlitFivePointStarSprite != null) return unlitFivePointStarSprite;
            unlitFivePointStarSprite = BuildFivePointStarSprite(
                "UnlitFivePointStar_128",
                rimWidth: 0.068f,
                topColor: new Color(0.76f, 0.72f, 0.67f, 1f),
                bottomColor: new Color(0.70f, 0.66f, 0.61f, 1f),
                rimColor: new Color(0.58f, 0.54f, 0.49f, 1f));
            return unlitFivePointStarSprite;
        }

        private static Sprite BuildFivePointStarSprite(
            string spriteName,
            float rimWidth,
            Color topColor,
            Color bottomColor,
            Color rimColor)
        {
            const int sz = 128;
            const int ss = 4;
            const float invSsSq = 1f / (ss * ss);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: true)
            {
                name = spriteName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                mipMapBias = -0.35f,
                hideFlags = HideFlags.HideAndDontSave
            };

            float half = sz * 0.5f;
            const float outerR = 0.92f;
            const float innerR = 0.45f;
            float sector = Mathf.PI * 2f / 5f;
            float halfSector = sector * 0.5f;
            Vector2 A = new Vector2(outerR, 0f);
            Vector2 B = new Vector2(innerR * Mathf.Cos(halfSector), innerR * Mathf.Sin(halfSector));
            Vector2 AB = B - A;
            float abLen = AB.magnitude;

            Color[] pixels = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float covered = 0f;
                    float sumR = 0f;
                    float sumG = 0f;
                    float sumB = 0f;

                    for (int sy = 0; sy < ss; sy++)
                    {
                        float py = y + (sy + 0.5f) / ss;
                        float v = (py - half) / half;
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float px = x + (sx + 0.5f) / ss;
                            float u = (px - half) / half;

                            float ang = Mathf.Atan2(u, v);
                            float modAng = Mathf.Repeat(ang + halfSector, sector) - halfSector;
                            float r = Mathf.Sqrt(u * u + v * v);
                            Vector2 p = new Vector2(r * Mathf.Cos(modAng), Mathf.Abs(r * Mathf.Sin(modAng)));
                            Vector2 ap = p - A;
                            float signedDist = -(ap.x * AB.y - ap.y * AB.x) / abLen;

                            if (signedDist > 0f)
                            {
                                covered += 1f;
                                Color c;
                                if (signedDist < rimWidth)
                                {
                                    c = rimColor;
                                }
                                else
                                {
                                    float gradT = Mathf.Clamp01((v + 0.70f) / 1.40f);
                                    c = Color.Lerp(bottomColor, topColor, gradT);
                                }
                                sumR += c.r;
                                sumG += c.g;
                                sumB += c.b;
                            }
                        }
                    }

                    if (covered <= 0.001f)
                    {
                        pixels[y * sz + x] = Color.clear;
                    }
                    else
                    {
                        float invCov = 1f / covered;
                        pixels[y * sz + x] = new Color(sumR * invCov, sumG * invCov, sumB * invCov, covered * invSsSq);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite GetWaterDropletSprite()
        {
            if (waterDropletSprite != null) return waterDropletSprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float py = (y + 0.5f) / size;

                    // Plump teardrop: circular base around y=0.35 tapering smoothly up to tip at y=0.88
                    float dyBase = py - 0.35f;
                    float halfWidth = py >= 0.35f
                        ? 0.25f * Mathf.Pow(Mathf.Clamp01(1f - (py - 0.35f) / 0.53f), 0.72f)
                        : Mathf.Sqrt(Mathf.Max(0f, 0.25f * 0.25f - dyBase * dyBase));

                    float dist = py > 0.88f
                        ? Vector2.Distance(new Vector2(px, py), new Vector2(0.5f, 0.88f))
                        : (py < 0.10f
                            ? Vector2.Distance(new Vector2(px, py), new Vector2(0.5f, 0.35f)) - 0.25f
                            : Mathf.Abs(px - 0.5f) - halfWidth);

                    if (py < 0.35f)
                        dist = Vector2.Distance(new Vector2(px, py), new Vector2(0.5f, 0.35f)) - 0.25f;

                    float alpha = Mathf.Clamp01(0.028f - dist) / 0.028f;
                    // Subtle glossy highlight arc on upper-left belly
                    float hiDist = Vector2.Distance(new Vector2(px, py), new Vector2(0.41f, 0.38f));
                    bool inHighlight = hiDist > 0.055f && hiDist < 0.085f && px < 0.43f && py < 0.44f;
                    float finalA = inHighlight ? alpha * 0.45f : alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, finalA);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            waterDropletSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return waterDropletSprite;
        }

        public static Sprite GetBellSprite()
        {
            if (bellSprite != null) return bellSprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];

            const float stroke = 2.6f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    // Top finial knob
                    float dFinial = Mathf.Abs(Vector2.Distance(p, new Vector2(32f, 51f)) - 2.4f);
                    // Dome arch (y = 33..48, radius 13)
                    float dArch = float.MaxValue;
                    if (p.y >= 33f)
                        dArch = Mathf.Abs(Vector2.Distance(p, new Vector2(32f, 34f)) - 13.5f);
                    // Bell sides flared slightly downward (y = 20..34)
                    float dLeft = SdfSegmentDistance(p, new Vector2(18.5f, 34f), new Vector2(13.5f, 20f));
                    float dRight = SdfSegmentDistance(p, new Vector2(45.5f, 34f), new Vector2(50.5f, 20f));
                    // Bottom rim bar
                    float dRim = SdfSegmentDistance(p, new Vector2(12f, 20f), new Vector2(52f, 20f));
                    // Clapper arc below rim
                    float dClapper = p.y <= 20f
                        ? Mathf.Abs(Vector2.Distance(p, new Vector2(32f, 18.5f)) - 4.2f)
                        : float.MaxValue;

                    float minD = Mathf.Min(dFinial, Mathf.Min(dArch, Mathf.Min(dLeft, Mathf.Min(dRight, Mathf.Min(dRim, dClapper)))));
                    float alpha = Mathf.Clamp01((stroke * 0.5f + 0.8f - minD));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            bellSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return bellSprite;
        }

        private static Sprite CreateProceduralSurface(bool borderOnly)
        {
            const int size = 192;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - 96f) - 52f, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - 96f) - 52f, 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = Mathf.Clamp01(44f - distance);
                    float inner = borderOnly ? Mathf.Clamp01(distance - 38.5f) : 1f;
                    float alpha = Mathf.Min(outer, inner);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(
                texture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                200f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(48, 48, 48, 48));
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var value);
            return value;
        }
    }
}
