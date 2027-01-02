using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LumiWorld.Acs;
using LumiWorld.Guardians.Core;

namespace LumiWorld.Guardians
{
    /// <summary>
    /// Visual & aerial patrol controller for any Island Guardian spawned on an Island.
    /// Scales the Guardian to ~1 full hex tile (~2.15m), flies freely around the whole island
    /// (unrestricted by biome) when Awake, and hovers gently on its golden cloud with Zzz when Sleeping.
    /// </summary>
    public sealed class IslandGuardianFlightController : MonoBehaviour
    {
        private IslandGuardianConfig config;
        private Transform visualRoot;
        private Animator animator;
        private Animation legacyAnim;
        private TextMeshPro sleepZzzText;

        private Vector3 islandCenter = Vector3.zero;
        private float orbitRadiusX = 5.5f;
        private float orbitRadiusZ = 5.0f;
        private float patrolHeight = 2.25f;
        private float orbitAngle;
        private bool isSleeping;

        // 36-sector smoothed polar perimeter radius around islandCenter (auto-expands as player adds land!)
        private const int PerimeterSectors = 36;
        private readonly float[] smoothSectorRadii = new float[PerimeterSectors];
        private bool hasPerimeterCurve;
        private Vector3 smoothVelocity = Vector3.forward;

        public void SetHomeIslandTiles(System.Collections.Generic.List<Vector3> tiles)
        {
            hasPerimeterCurve = false;
            if (tiles == null || tiles.Count < 3) return;

            float[] rawMax = new float[PerimeterSectors];
            for (int i = 0; i < tiles.Count; i++)
            {
                float dx = tiles[i].x - islandCenter.x;
                float dz = tiles[i].z - islandCenter.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float ang = Mathf.Atan2(dz, dx);
                if (ang < 0f) ang += Mathf.PI * 2f;
                int sector = Mathf.FloorToInt((ang / (Mathf.PI * 2f)) * PerimeterSectors) % PerimeterSectors;
                if (dist > rawMax[sector]) rawMax[sector] = dist;
            }

            // Fill any empty angular gaps by interpolating between neighboring sectors
            float fallbackR = Mathf.Max(2.5f, (orbitRadiusX + orbitRadiusZ) * 0.5f);
            for (int s = 0; s < PerimeterSectors; s++)
            {
                if (rawMax[s] > 0.1f) continue;
                float left = fallbackR, right = fallbackR;
                for (int step = 1; step < PerimeterSectors; step++)
                {
                    int idx = (s - step + PerimeterSectors) % PerimeterSectors;
                    if (rawMax[idx] > 0.1f) { left = rawMax[idx]; break; }
                }
                for (int step = 1; step < PerimeterSectors; step++)
                {
                    int idx = (s + step) % PerimeterSectors;
                    if (rawMax[idx] > 0.1f) { right = rawMax[idx]; break; }
                }
                rawMax[s] = (left + right) * 0.5f;
            }

            // 3 passes of circular smoothing so corners become buttery-smooth curves along the island rim!
            float[] bufA = new float[PerimeterSectors];
            float[] bufB = new float[PerimeterSectors];
            for (int s = 0; s < PerimeterSectors; s++) bufA[s] = rawMax[s] * 0.90f; // fly right along 90% of island rim!
            for (int pass = 0; pass < 3; pass++)
            {
                for (int s = 0; s < PerimeterSectors; s++)
                {
                    int prev = (s - 1 + PerimeterSectors) % PerimeterSectors;
                    int next = (s + 1) % PerimeterSectors;
                    bufB[s] = bufA[prev] * 0.25f + bufA[s] * 0.50f + bufA[next] * 0.25f;
                }
                for (int s = 0; s < PerimeterSectors; s++) bufA[s] = bufB[s];
            }

            for (int s = 0; s < PerimeterSectors; s++)
                smoothSectorRadii[s] = Mathf.Max(2.2f, bufA[s]);
            hasPerimeterCurve = true;
        }

        private float SampleSmoothPerimeterRadius(float angleRad)
        {
            if (!hasPerimeterCurve) return Mathf.Max(orbitRadiusX, orbitRadiusZ);
            float norm = angleRad % (Mathf.PI * 2f);
            if (norm < 0f) norm += Mathf.PI * 2f;
            float fIdx = (norm / (Mathf.PI * 2f)) * PerimeterSectors;
            int i0 = Mathf.FloorToInt(fIdx) % PerimeterSectors;
            int i1 = (i0 + 1) % PerimeterSectors;
            float frac = fIdx - Mathf.Floor(fIdx);
            // Smoothstep interpolation between adjacent sectors -> zero jerk!
            float u = frac * frac * (3f - 2f * frac);
            return Mathf.Lerp(smoothSectorRadii[i0], smoothSectorRadii[i1], u);
        }

        // Active disaster cleansing sequence: fly to disaster -> radiant golden spin cast -> clear -> return & sleep
        private enum CleansePhase { None, FlyingToTarget, CastingCleanse }
        private CleansePhase cleansePhase = CleansePhase.None;
        private Vector3 cleanseTargetPos;
        private float cleanseTimer;
        private System.Action onCleanseComplete;
        private Light auraLight;
        private GameObject cleanseRingFx;
        private SphereCollider clickCollider;
        private GameObject sleepTooltipObj;
        private RectTransform sleepTooltipRect;
        private TextMeshProUGUI sleepTooltipText;
        private float tooltipHideTimer;

        public bool IsBusyCleansing => cleansePhase != CleansePhase.None;

        public void CommandCleanseDisaster(Vector3 disasterWorldPos, System.Action onComplete)
        {
            if (cleansePhase != CleansePhase.None) return;
            isSleeping = false;
            if (sleepZzzText != null) sleepZzzText.gameObject.SetActive(false);
            PlayClip("FlyPatrol");

            cleanseTargetPos = new Vector3(disasterWorldPos.x, patrolHeight + 0.35f, disasterWorldPos.z);
            cleansePhase = CleansePhase.FlyingToTarget;
            cleanseTimer = 0f;
            onCleanseComplete = onComplete;
        }

        public void Initialize(IslandGuardianConfig guardianConfig, Vector3 center, float radiusX, float radiusZ)
        {
            config = guardianConfig;
            islandCenter = center;
            orbitRadiusX = Mathf.Max(2.8f, radiusX);
            orbitRadiusZ = Mathf.Max(2.6f, radiusZ);
            patrolHeight = 2.25f;

            // Place immediately right above the island center so player sees Goat the instant it is deployed!
            transform.position = islandCenter + new Vector3(0f, patrolHeight, 0f);

            SpawnVisual();
            BuildSleepBadge();
            EnsureClickCollider();
            SetSleeping(false);
            GameAudioManager.Instance?.PlayGoatBleat(0.75f);
        }

        private void EnsureClickCollider()
        {
            clickCollider = gameObject.GetComponent<SphereCollider>();
            if (clickCollider == null) clickCollider = gameObject.AddComponent<SphereCollider>();
            clickCollider.radius = 1.65f;
            clickCollider.center = new Vector3(0f, 0.4f, 0f);
            clickCollider.isTrigger = true;
        }

        private void OnDisable()
        {
            if (sleepTooltipObj != null) sleepTooltipObj.SetActive(false);
        }

        private void OnDestroy()
        {
            if (sleepTooltipObj != null) Destroy(sleepTooltipObj);
            DestroyRuntimeMaterials();
        }

        // Material HideAndDontSave không tự hủy theo GameObject
        private readonly System.Collections.Generic.List<Material> runtimeMaterials = new System.Collections.Generic.List<Material>();

        private void DestroyRuntimeMaterials()
        {
            foreach (var m in runtimeMaterials) if (m != null) Destroy(m);
            runtimeMaterials.Clear();
        }

        public void UpdateIslandBounds(Vector3 center, float radiusX, float radiusZ)
        {
            islandCenter = center;
            orbitRadiusX = Mathf.Max(2.8f, radiusX);
            orbitRadiusZ = Mathf.Max(2.6f, radiusZ);
        }

        public void SetSleeping(bool sleeping)
        {
            isSleeping = sleeping;
            if (sleepZzzText != null)
                sleepZzzText.gameObject.SetActive(sleeping);

            PlayClip(sleeping ? "Sleep" : "FlyPatrol");
        }

        private void SpawnVisual()
        {
            if (visualRoot != null) Destroy(visualRoot.gameObject);
            DestroyRuntimeMaterials();

            GameObject prefab = !string.IsNullOrEmpty(config.ModelResourcePath)
                ? Resources.Load<GameObject>(config.ModelResourcePath)
                : null;

            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, transform);
                instance.name = $"{config.DisplayName}_Visual";
            }
            else
            {
                instance = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                instance.name = $"{config.DisplayName}_Fallback";
                instance.transform.SetParent(transform, false);
                var col = instance.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }

            visualRoot = instance.transform;
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;

            // Normalize & scale up so Guardian is majestically ~1 full hex tile diameter (~2.15m)
            NormalizeScaleToHexDiameter(instance, Mathf.Max(1.8f, config.WorldDiameter));

            // Apply URP-compatible materials & extracted diffuse texture so FBX is never flat white in URP
            ApplyUrpGuardianMaterials(instance);

            // Add subtle warm celestial fill light so Goat glows gently even at night
            var lightGo = new GameObject("GuardianAuraLight");
            lightGo.transform.SetParent(visualRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var pointLight = lightGo.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = new Color(1f, 0.90f, 0.62f, 1f);
            pointLight.intensity = 1.6f;
            pointLight.range = 6.5f;
            auraLight = pointLight;

            // Golden celestial cleansing pulse sphere (hidden except during disaster cleansing cast!)
            cleanseRingFx = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cleanseRingFx.name = "CleansePulseFx";
            cleanseRingFx.transform.SetParent(transform, false);
            cleanseRingFx.transform.localPosition = Vector3.zero;
            cleanseRingFx.transform.localScale = Vector3.one * 0.2f;
            var fxCol = cleanseRingFx.GetComponent<Collider>();
            if (fxCol != null) Destroy(fxCol);
            var fxRenderer = cleanseRingFx.GetComponent<Renderer>();
            if (fxRenderer != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (sh != null)
                {
                    var fxMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    runtimeMaterials.Add(fxMat);
                    if (fxMat.HasProperty("_BaseColor")) fxMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.45f, 0.38f));
                    if (fxMat.HasProperty("_Color")) fxMat.SetColor("_Color", new Color(1f, 0.92f, 0.45f, 0.38f));
                    fxRenderer.sharedMaterial = fxMat;
                }
            }
            cleanseRingFx.SetActive(false);

            animator = instance.GetComponentInChildren<Animator>(true);
            legacyAnim = instance.GetComponentInChildren<Animation>(true);

            // Configure legacy Animation clips if Unity imported FBX clips as Legacy, or try Animator
            if (legacyAnim != null)
            {
                legacyAnim.wrapMode = WrapMode.Loop;
            }
        }

        private void ApplyUrpGuardianMaterials(GameObject root)
        {
            Texture2D goatTex = Resources.Load<Texture2D>("Guardians/Goat_Diffuse");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Standard");
            if (urpLit == null) return;

            Material goatMat = new Material(urpLit) { name = "Mat_Goat_URP_Runtime", hideFlags = HideFlags.HideAndDontSave };
            if (goatTex != null)
            {
                if (goatMat.HasProperty("_BaseMap")) goatMat.SetTexture("_BaseMap", goatTex);
                if (goatMat.HasProperty("_MainTex")) goatMat.SetTexture("_MainTex", goatTex);
            }
            if (goatMat.HasProperty("_BaseColor")) goatMat.SetColor("_BaseColor", Color.white);
            if (goatMat.HasProperty("_Smoothness")) goatMat.SetFloat("_Smoothness", 0.28f);

            Material cloudMat = new Material(urpLit) { name = "Mat_GoatCloud_URP_Runtime", hideFlags = HideFlags.HideAndDontSave };
            if (cloudMat.HasProperty("_BaseColor")) cloudMat.SetColor("_BaseColor", new Color(1f, 0.89f, 0.56f, 1f));
            if (cloudMat.HasProperty("_Color")) cloudMat.SetColor("_Color", new Color(1f, 0.89f, 0.56f, 1f));
            if (cloudMat.HasProperty("_Smoothness")) cloudMat.SetFloat("_Smoothness", 0.15f);
            if (cloudMat.HasProperty("_EmissionColor"))
            {
                cloudMat.EnableKeyword("_EMISSION");
                cloudMat.SetColor("_EmissionColor", new Color(0.28f, 0.22f, 0.08f, 1f));
            }

            runtimeMaterials.Add(goatMat);
            runtimeMaterials.Add(cloudMat);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool isCloud = r.gameObject.name.IndexOf("Cloud", System.StringComparison.OrdinalIgnoreCase) >= 0;
                r.sharedMaterial = isCloud ? cloudMat : goatMat;
            }
        }

        private static void NormalizeScaleToHexDiameter(GameObject go, float targetDiameter)
        {
            // Measure cleanly from mesh bounds (safe even on Frame 0 before SkinnedMeshRenderer updates)
            float maxExtent = 0f;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                Vector3 sz = Vector3.Scale(smr.sharedMesh.bounds.size, smr.transform.lossyScale);
                maxExtent = Mathf.Max(maxExtent, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Vector3 sz = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                maxExtent = Mathf.Max(maxExtent, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
            }

            if (maxExtent > 0.01f)
            {
                float factor = Mathf.Clamp(targetDiameter / maxExtent, 0.02f, 25f);
                go.transform.localScale = Vector3.one * factor;
            }
            else
            {
                go.transform.localScale = Vector3.one * targetDiameter;
            }
        }

        private void BuildSleepBadge()
        {
            var go = new GameObject("SleepZzzLabel");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            sleepZzzText = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null)
                sleepZzzText.font = TMP_Settings.defaultFontAsset;
            sleepZzzText.text = "Zzz...";
            sleepZzzText.fontSize = 6.5f;
            sleepZzzText.alignment = TextAlignmentOptions.Center;
            sleepZzzText.color = new Color(1f, 0.94f, 0.48f, 1f);
            sleepZzzText.fontStyle = FontStyles.Bold;
            go.SetActive(false);
        }

        private void HandleGuardianClickAndTooltip()
        {
            // Detect click on GOAT using Unity Input System (ignore clicks over UI)
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                var cam = Camera.main;
                if (cam != null && clickCollider != null)
                {
                    Vector2 mousePos = mouse.position.ReadValue();
                    Ray ray = cam.ScreenPointToRay(new Vector3(mousePos.x, mousePos.y, 0f));
                    if (clickCollider.Raycast(ray, out _, 120f))
                    {
                        GameAudioManager.Instance?.PlayGoatBleat();
                        ShowStatusTooltipNextToGoat();
                    }
                    else if (sleepTooltipObj != null && sleepTooltipObj.activeSelf)
                    {
                        sleepTooltipObj.SetActive(false);
                    }
                }
            }

            // Live update tooltip position & remaining sleep cooldown next to GOAT!
            if (sleepTooltipObj != null && sleepTooltipObj.activeSelf)
            {
                tooltipHideTimer -= Time.unscaledDeltaTime;
                if (tooltipHideTimer <= 0f)
                {
                    sleepTooltipObj.SetActive(false);
                    return;
                }

                UpdateTooltipPositionAndText();
            }
        }

        private void ShowStatusTooltipNextToGoat()
        {
            var ecoHud = UnityEngine.Object.FindFirstObjectByType<EconomyHUD>();
            if (ecoHud == null) return;

            if (sleepTooltipObj == null)
            {
                var rect = EconomyHUD.CreateRect("GoatSleepTooltip", ecoHud.transform);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(230f, 64f);
                var bg = rect.gameObject.AddComponent<Image>();
                bg.sprite = EconomyHUD.RoundedSprite;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.99f, 0.96f, 0.89f, 0.96f);
                LumiWorldUITheme.AddSoftElevation(rect.gameObject, 4f, 0.22f);

                sleepTooltipText = EconomyHUD.CreateText("Txt", rect, 12f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                EconomyHUD.Stretch(sleepTooltipText.rectTransform);
                sleepTooltipRect = rect;
                sleepTooltipObj = rect.gameObject;
            }

            sleepTooltipObj.SetActive(true);
            sleepTooltipObj.transform.SetAsLastSibling();
            tooltipHideTimer = 4.5f;
            UpdateTooltipPositionAndText();
        }

        private void UpdateTooltipPositionAndText()
        {
            var cam = Camera.main;
            if (cam != null && sleepTooltipRect != null)
            {
                Vector3 screenPos = cam.WorldToScreenPoint(transform.position + Vector3.up * 0.9f);
                float px = Mathf.Clamp(screenPos.x + 42f, 20f, Screen.width - 250f);
                float py = Mathf.Clamp(screenPos.y, 60f, Screen.height - 80f);
                sleepTooltipRect.position = new Vector3(px, py, 0f);
            }

            if (sleepTooltipText != null)
            {
                var mgr = IslandGuardianManager.Instance;
                var sm = mgr != null && config != null ? mgr.GetGuardianState(config.GuardianId) : null;
                if (sm != null && sm.IsSleeping)
                {
                    var rem = TimeSpan.FromSeconds(sm.GetRemainingSleepSeconds(IslandGuardianManager.NowUtc()));
                    sleepTooltipText.text = $"<b>{config.DisplayName} · Sleeping</b>\n<color=#B85C14>Wakes up in: <b>{rem:hh\\:mm\\:ss}</b></color>";
                }
                else
                {
                    sleepTooltipText.text = $"<b>{(config != null ? config.DisplayName : "GOAT")} · Awake</b>\n<color=#2E7D32>Protecting this island!</color>";
                }
            }
        }

        private void PlayClip(string clipName)
        {
            if (legacyAnim != null && legacyAnim.GetClip(clipName) != null)
            {
                legacyAnim.CrossFade(clipName, 0.35f);
                return;
            }

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                int hash = Animator.StringToHash(clipName);
                if (animator.HasState(0, hash))
                    animator.CrossFade(hash, 0.35f);
            }
        }

        private void Update()
        {
            float t = Time.time;
            HandleGuardianClickAndTooltip();

            // Priority 1: Active Disaster Cleansing Action (Fly to fire/storm -> Spin & Radiant Cast -> Extinguish -> Sleep!)
            if (cleansePhase == CleansePhase.FlyingToTarget)
            {
                Vector3 toTarget = cleanseTargetPos - transform.position;
                float dist = toTarget.magnitude;
                Vector3 moveDir = dist > 0.01f ? toTarget / dist : Vector3.forward;
                transform.position = Vector3.MoveTowards(transform.position, cleanseTargetPos, Time.deltaTime * 7.5f);

                Vector3 flat = new Vector3(moveDir.x, 0f, moveDir.z);
                if (flat.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(10f, 0f, 0f), Time.deltaTime * 8f);

                if (dist < 0.35f)
                {
                    cleansePhase = CleansePhase.CastingCleanse;
                    cleanseTimer = 0f;
                    if (cleanseRingFx != null) cleanseRingFx.SetActive(true);
                    GameAudioManager.Instance?.PlayRainShower();
                }
                return;
            }
            if (cleansePhase == CleansePhase.CastingCleanse)
            {
                cleanseTimer += Time.deltaTime;
                float p = Mathf.Clamp01(cleanseTimer / 1.45f);
                // Joyful celestial spin & bob directly above the disaster!
                transform.position = cleanseTargetPos + new Vector3(0f, Mathf.Sin(p * Mathf.PI) * 0.75f, 0f);
                transform.Rotate(Vector3.up, 520f * Time.deltaTime, Space.World);
                if (auraLight != null) auraLight.intensity = Mathf.Lerp(1.6f, 6.5f, Mathf.Sin(p * Mathf.PI));
                if (cleanseRingFx != null)
                {
                    float s = Mathf.Lerp(0.3f, 3.6f, p);
                    cleanseRingFx.transform.localScale = new Vector3(s, s * 0.32f, s);
                }

                if (cleanseTimer >= 1.45f)
                {
                    cleansePhase = CleansePhase.None;
                    if (auraLight != null) auraLight.intensity = 1.6f;
                    if (cleanseRingFx != null) cleanseRingFx.SetActive(false);
                    var cb = onCleanseComplete;
                    onCleanseComplete = null;
                    cb?.Invoke();
                }
                return;
            }

            if (isSleeping)
            {
                // Dreamy gentle cloud hover above home island center with clear floating Zzz...
                float driftX = Mathf.Cos(t * 0.35f) * 0.75f;
                float driftZ = Mathf.Sin(t * 0.35f) * 0.60f;
                Vector3 sleepPos = islandCenter + new Vector3(driftX, patrolHeight + 0.35f + Mathf.Sin(t * 1.6f) * 0.16f, driftZ);
                transform.position = Vector3.Lerp(transform.position, sleepPos, Time.deltaTime * 2.5f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, 25f + Mathf.Sin(t * 0.4f) * 12f, 0f), Time.deltaTime * 2f);

                if (sleepZzzText != null && Camera.main != null)
                {
                    sleepZzzText.transform.rotation = Camera.main.transform.rotation;
                    sleepZzzText.transform.localPosition = new Vector3(0f, 2.55f + Mathf.Sin(t * 2.2f) * 0.18f, 0f);
                }
                return;
            }

            // Awake: buttery-smooth full-island perimeter orbit (auto-expands as player unlocks more land!)
            float dt = Time.deltaTime;
            float curR = SampleSmoothPerimeterRadius(orbitAngle);
            // Constant linear flight speed (~3.4 m/s) regardless of island size -> smooth turns, zero stutter!
            float angularSpeed = 3.4f / Mathf.Max(2.5f, curR);
            orbitAngle += dt * angularSpeed;

            float rNow = SampleSmoothPerimeterRadius(orbitAngle);
            float hopY = patrolHeight + Mathf.Sin(t * 2.6f) * 0.28f;
            Vector3 desired = islandCenter + new Vector3(Mathf.Cos(orbitAngle) * rNow, hopY, Mathf.Sin(orbitAngle) * rNow);

            // Smooth position & forward tangent heading (look ahead slightly on the curve for silky banking!)
            Vector3 prevPos = transform.position;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-3.8f * dt));

            float lookAheadAng = orbitAngle + 0.14f;
            float rAhead = SampleSmoothPerimeterRadius(lookAheadAng);
            Vector3 aheadPos = islandCenter + new Vector3(Mathf.Cos(lookAheadAng) * rAhead, hopY, Mathf.Sin(lookAheadAng) * rAhead);
            Vector3 desiredDir = aheadPos - transform.position;
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude > 0.001f)
            {
                smoothVelocity = Vector3.Slerp(smoothVelocity, desiredDir.normalized, 1f - Mathf.Exp(-4.5f * dt));
                Quaternion targetRot = Quaternion.LookRotation(smoothVelocity, Vector3.up);
                float pitch = Mathf.Cos(t * 2.6f) * -5f;
                targetRot *= Quaternion.Euler(pitch, 0f, 6f); // gentle inward bank along the turn
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-5.5f * dt));
            }
        }
    }
}
