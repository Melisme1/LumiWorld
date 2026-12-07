using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Giao diện UI 2D phong cách Storybook Thiên Nhiên nâng cấp cho Minigame Chạy / Bay (ObstacleRunner):
/// - Parallax đa tầng (Bầu trời chuyển sắc, dãy đồi/rừng xa, đồi gần/biển mây, mặt sàn cỏ/mây cuộn mượt).
/// - Ground Mode: Lối chơi nhảy vượt chướng ngại kiểu khủng long với đa dạng chướng ngại tĩnh & động
///   (đá rêu, cột pha lê, bụi hoa, khúc gỗ, đá lăn, nấm nảy, chim bay tầm thấp/cao, mây sét, cành cây).
/// - Sky Mode: Jetpack Joyride tốc độ & thử thách cao với thiết bị Jetpack gắn lưng, luồng lửa-sao,
///   tia sét xoay/dao động/khe đôi và loạt tên lửa cảnh báo (!).
/// - Pooled Particle System (bụi chạy, lửa jetpack, khói tên lửa, tia lửa va chạm) + rung màn hình.
/// </summary>
public class RunnerMinigameView : MonoBehaviour, IMinigameSession
{
    public MinigameType Type => MinigameType.ObstacleRunner;
    public bool IsActive => isSessionActive;

    private sealed class MissileWarningView
    {
        public GameObject Root;
        public RectTransform BadgeRect;
        public RoundedCapsuleGraphic BadgeSurface;
        public TextMeshProUGUI BangText;
        public RectTransform LineRect;
        public Image LineImg;
    }

    private sealed class ObstacleViewEntry
    {
        public RectTransform Rect;
        public Image MainImg;
        public RectTransform AuraRect;
        public Image AuraImg;
        public RunnerObstacleKind Kind;
    }

    private sealed class PooledParticle
    {
        public GameObject Obj;
        public RectTransform Rect;
        public Image Img;
        public Vector2 Velocity;
        public float Age;
        public float Lifetime;
        public float StartSize;
        public float EndSize;
        public float StartAlpha;
        public float Gravity;
        public float SpinDegPerSec;
    }

    private sealed class WindStreakItem
    {
        public RectTransform Rect;
        public Image Img;
        public float SpeedMult;
    }

    private bool isSessionActive = false;
    private bool isCountingDown = false;
    private bool isFinishing = false;
    private MinigameContext currentContext;
    private Action<MinigameResult> completionCallback;
    private RunnerMinigameEngine engine;

    // UI References
    private RectTransform panelRect;
    private Image progressFillImg;
    private RectTransform progressMarkerRect;
    private TextMeshProUGUI progressText;
    private TextMeshProUGUI timeLeftText;
    private Image hitFlashImg;
    private Image dangerVignetteImg;
    private readonly List<Image> heartIcons = new List<Image>();

    private RectTransform viewportRect;
    private RawImage farParallaxRaw;
    private RawImage midParallaxRaw;
    private RawImage floorParallaxRaw;
    private RectTransform sunHaloRect;

    private RectTransform playerTokenRect;
    private RectTransform playerShadowRect;
    private Image playerShadowImg;
    private CanvasGroup playerCanvasGroup;
    private RectTransform jetpackGearRect;
    private RectTransform rightWingRect;
    private Image jetpackFlameGlowImg;
    private readonly List<RectTransform> playerTrailDots = new List<RectTransform>();
    private readonly List<Image> playerTrailImgs = new List<Image>();
    private readonly Queue<Vector2> trailHistory = new Queue<Vector2>();

    private readonly Dictionary<int, ObstacleViewEntry> obstacleViews = new Dictionary<int, ObstacleViewEntry>();
    private readonly Dictionary<int, MissileWarningView> warningViews = new Dictionary<int, MissileWarningView>();

    // Pooled VFX
    private readonly List<PooledParticle> activeParticles = new List<PooledParticle>();
    private readonly Stack<PooledParticle> particlePool = new Stack<PooledParticle>();
    private Transform particleLayer;

    private readonly List<RectTransform> decorClouds = new List<RectTransform>();
    private readonly List<RectTransform> groundTufts = new List<RectTransform>();
    private readonly List<RectTransform> ambientSparkles = new List<RectTransform>();
    private readonly List<WindStreakItem> windStreaks = new List<WindStreakItem>();

    private TextMeshProUGUI actionHintText;
    private AudioSource audioSource;
    private TMP_FontAsset fontAsset;

    // Animation & juice state
    private float animClock = 0f;
    private Vector3 currentSquashScale = Vector3.one;
    private readonly float groundFloorHeight = 56f;
    private bool pointerHeld = false;
    private float hitFlashAlpha = 0f;
    private float shakeTrauma = 0f;
    private float jetpackPuffCooldown = 0f;
    private float runDustCooldown = 0f;
    private float missileTrailCooldown = 0f;
    private float trailSampleCooldown = 0f;
    private float farUvX = 0f;
    private float midUvX = 0f;
    private float floorUvX = 0f;

    public void StartSession(MinigameContext context, Action<MinigameResult> onComplete)
    {
        currentContext = context ?? new MinigameContext();
        completionCallback = onComplete;
        isSessionActive = true;
        isCountingDown = true;
        isFinishing = false;
        pointerHeld = false;
        animClock = 0f;
        currentSquashScale = Vector3.one;
        hitFlashAlpha = 0f;
        shakeTrauma = 0f;
        jetpackPuffCooldown = 0f;
        runDustCooldown = 0f;
        missileTrailCooldown = 0f;
        trailSampleCooldown = 0f;
        farUvX = 0f;
        midUvX = 0f;
        floorUvX = 0f;
        trailHistory.Clear();

        var skin = Resources.Load<ResourceInventoryUISkin>("UI/ResourceInventoryUISkin");
        fontAsset = skin != null && skin.font != null ? skin.font : LumiWorldUITheme.Heading;

        RhythmProceduralSprites.EnsureLoaded();
        RunnerProceduralSprites.EnsureLoaded();
        audioSource = RhythmProceduralAudio.EnsureAudioSource(gameObject, audioSource);

        RunnerEnvironmentMode mode = ResolveEnvironmentMode(currentContext);
        BuildUI(mode);

        engine = new RunnerMinigameEngine();
        engine.OnPlayerJumped += HandlePlayerJumped;
        engine.OnPlayerLanded += HandlePlayerLanded;
        engine.OnObstacleSpawned += HandleObstacleSpawned;
        engine.OnObstacleDespawned += HandleObstacleDespawned;
        engine.OnMissileWarningSpawned += HandleMissileWarningSpawned;
        engine.OnMissileWarningLocked += HandleMissileWarningLocked;
        engine.OnMissileWarningRemoved += HandleMissileWarningRemoved;
        engine.OnLivesChanged += HandleLivesChanged;
        engine.OnProgressChanged += HandleProgressChanged;
        engine.OnSessionFinished += HandleSessionFinished;

        float sessionDuration = currentContext.TimeLimitSeconds > 1f ? currentContext.TimeLimitSeconds : 24f;
        engine.Initialize(mode, duration: sessionDuration, maxLives: 3, rank: currentContext.Rank);
        StartCoroutine(IntroAndCountdownRoutine(mode));
    }

    public void CancelSession()
    {
        if (!isSessionActive || isFinishing) return;
        isSessionActive = false;
        isCountingDown = false;
        completionCallback?.Invoke(new MinigameResult
        {
            IsSuccess = false,
            Type = MinigameType.ObstacleRunner,
            Message = "Challenge cancelled."
        });
    }

    private void Update()
    {
        if (!isSessionActive || isFinishing || engine == null) return;

        UpdateScreenEffects(Time.unscaledDeltaTime);
        UpdateAmbientSparkles();

        if (isCountingDown)
        {
            UpdateIdleCountdownVisuals(Time.unscaledDeltaTime);
            return;
        }

        bool keyHeld = false;
        bool downHeld = false;
        if (Keyboard.current != null)
        {
            keyHeld = Keyboard.current.spaceKey.isPressed
                   || Keyboard.current.upArrowKey.isPressed
                   || Keyboard.current.wKey.isPressed;
            downHeld = Keyboard.current.downArrowKey.isPressed
                    || Keyboard.current.sKey.isPressed;
        }

        engine.SetThrust(keyHeld || pointerHeld);
        engine.SetFastFall(downHeld);
        engine.Tick(Time.deltaTime);

        UpdatePlayerVisuals(Time.deltaTime);
        UpdatePlayerTrail(Time.deltaTime);
        UpdateGameplayParticles(Time.deltaTime);
        UpdateObstaclesVisuals(Time.deltaTime);
        UpdateMissileWarningsVisuals();
        UpdateParallaxDecor(Time.deltaTime);
    }

    private void UpdateScreenEffects(float udt)
    {
        if (hitFlashAlpha > 0f && hitFlashImg != null)
        {
            hitFlashAlpha = Mathf.Max(0f, hitFlashAlpha - udt * 2.6f);
            hitFlashImg.color = new Color(0.95f, 0.22f, 0.22f, hitFlashAlpha);
        }

        if (dangerVignetteImg != null && engine != null)
        {
            float targetA = engine.Lives == 1
                ? 0.14f + 0.12f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f))
                : 0f;
            Color c = dangerVignetteImg.color;
            c.a = Mathf.Lerp(c.a, targetA, udt * 8f);
            dangerVignetteImg.color = c;
        }

        if (panelRect != null)
        {
            if (shakeTrauma > 0f)
            {
                shakeTrauma = Mathf.Max(0f, shakeTrauma - udt * 3.4f);
                float mag = shakeTrauma * shakeTrauma * 12f;
                panelRect.anchoredPosition = new Vector2(
                    UnityEngine.Random.Range(-mag, mag),
                    UnityEngine.Random.Range(-mag, mag));
            }
            else if (panelRect.anchoredPosition.sqrMagnitude > 0.01f)
            {
                panelRect.anchoredPosition = Vector2.zero;
            }
        }
    }

    private static RunnerEnvironmentMode ResolveEnvironmentMode(MinigameContext context)
    {
        if (context?.CreatureCard?.animalSpeciesData != null &&
            context.CreatureCard.animalSpeciesData.locomotionType == AnimalLocomotionType.Flying)
        {
            return RunnerEnvironmentMode.Sky;
        }
        return RunnerEnvironmentMode.Ground;
    }

    private IEnumerator IntroAndCountdownRoutine(RunnerEnvironmentMode mode)
    {
        yield return AnimateIntroRoutine();
        string readyText = mode == RunnerEnvironmentMode.Sky ? "HOLD TO FLY!" : "DODGE THE OBSTACLES!";
        yield return MinigameCountdownOverlay.Run(
            panelRect,
            fontAsset,
            audioSource,
            readyText,
            () => !isSessionActive,
            () =>
            {
                isCountingDown = false;
                pointerHeld = false;
            });
    }

    #region Engine Event Handlers

    private void HandlePlayerJumped()
    {
        bool isSky = engine != null && engine.Mode == RunnerEnvironmentMode.Sky;
        currentSquashScale = isSky
            ? new Vector3(0.88f, 1.15f, 1f)
            : new Vector3(0.82f, 1.24f, 1f);
        RhythmProceduralAudio.PlayDirectionSound(audioSource, RhythmDirection.Up);

        if (!isSky && particleLayer != null)
        {
            SpawnDustBurst(
                new Vector2(RunnerMinigameEngine.PlayerX + RunnerMinigameEngine.PlayerSize * 0.45f, GetBaseOffset() + 4f),
                count: 5,
                new Color(0.92f, 0.94f, 0.80f, 0.85f),
                upBias: 70f);
        }
    }

    private void HandlePlayerLanded()
    {
        bool isSky = engine != null && engine.Mode == RunnerEnvironmentMode.Sky;
        currentSquashScale = isSky
            ? new Vector3(1.16f, 0.84f, 1f)
            : new Vector3(1.22f, 0.78f, 1f);

        if (particleLayer != null)
        {
            Color col = isSky
                ? new Color(0.95f, 0.98f, 1f, 0.88f)
                : new Color(0.88f, 0.86f, 0.68f, 0.88f);
            SpawnDustBurst(
                new Vector2(RunnerMinigameEngine.PlayerX + RunnerMinigameEngine.PlayerSize * 0.5f, GetBaseOffset() + 4f),
                count: 6,
                col,
                upBias: 42f);
        }
    }

    private float GetBaseOffset() => groundFloorHeight - 6f;

    private void HandleObstacleSpawned(RunnerObstacleState obs)
    {
        if (viewportRect == null) return;

        GameObject obsObj = new GameObject($"Obstacle_{obs.Id}_{obs.Kind}");
        obsObj.transform.SetParent(viewportRect, false);
        if (playerTokenRect != null)
        {
            obsObj.transform.SetSiblingIndex(Mathf.Max(0, playerTokenRect.GetSiblingIndex()));
        }

        RectTransform rt = obsObj.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = obs.UsesCenterPivot ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(obs.Width, obs.Height);

        RectTransform auraRt = null;
        Image auraImg = null;
        if (obs.Kind == RunnerObstacleKind.ZapperBeam)
        {
            GameObject auraObj = new GameObject("VineAura", typeof(RectTransform), typeof(Image));
            auraObj.transform.SetParent(obsObj.transform, false);
            auraRt = auraObj.GetComponent<RectTransform>();
            EconomyHUD.Stretch(auraRt);
            auraRt.offsetMin = new Vector2(-8f, -12f);
            auraRt.offsetMax = new Vector2(8f, 12f);
            auraImg = auraObj.GetComponent<Image>();
            auraImg.sprite = RunnerProceduralSprites.ZapperAura;
            auraImg.color = new Color(0.62f, 0.88f, 0.42f, 0.42f);
            auraImg.raycastTarget = false;
        }
        else if (obs.Kind == RunnerObstacleKind.StormCloud)
        {
            GameObject glowObj = new GameObject("StormGlow", typeof(RectTransform), typeof(Image));
            glowObj.transform.SetParent(obsObj.transform, false);
            auraRt = glowObj.GetComponent<RectTransform>();
            auraRt.anchorMin = new Vector2(0.25f, -0.10f);
            auraRt.anchorMax = new Vector2(0.75f, 0.45f);
            auraRt.sizeDelta = Vector2.zero;
            auraImg = glowObj.GetComponent<Image>();
            auraImg.sprite = RunnerProceduralSprites.SoftGlow;
            auraImg.color = new Color(1f, 0.85f, 0.25f, 0.35f);
            auraImg.raycastTarget = false;
        }

        Image img = obsObj.AddComponent<Image>();
        img.sprite = RunnerProceduralSprites.GetObstacleSprite(obs.Kind);
        img.color = Color.white;
        img.raycastTarget = false;

        // RollingBoulder xoay quanh tâm trực quan bằng pivot tâm trong khi giữ vị trí đáy chuẩn
        if (obs.Kind == RunnerObstacleKind.RollingBoulder)
        {
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(obs.X + obs.Width * 0.5f, GetBaseOffset() + obs.Y + obs.Height * 0.5f);
        }
        else
        {
            rt.anchoredPosition = new Vector2(obs.X, GetBaseOffset() + obs.Y);
        }
        rt.localRotation = Quaternion.Euler(0f, 0f, obs.AngleDeg);

        obstacleViews[obs.Id] = new ObstacleViewEntry
        {
            Rect = rt,
            MainImg = img,
            AuraRect = auraRt,
            AuraImg = auraImg,
            Kind = obs.Kind
        };

        if (obs.Kind == RunnerObstacleKind.SkyMissile)
        {
            RhythmProceduralAudio.PlayDirectionSound(audioSource, RhythmDirection.Right);
        }
    }

    private void HandleObstacleDespawned(int obstacleId)
    {
        if (obstacleViews.TryGetValue(obstacleId, out ObstacleViewEntry entry))
        {
            if (entry != null && entry.Rect != null) Destroy(entry.Rect.gameObject);
            obstacleViews.Remove(obstacleId);
        }
    }

    private void HandleMissileWarningSpawned(RunnerMissileWarningState warning)
    {
        if (viewportRect == null) return;

        GameObject root = new GameObject($"MissileWarning_{warning.Id}", typeof(RectTransform));
        root.transform.SetParent(viewportRect, false);
        RectTransform rootRt = root.GetComponent<RectTransform>();
        EconomyHUD.Stretch(rootRt);

        float yPos = GetBaseOffset() + warning.Y;

        GameObject lineObj = new GameObject("WarningSightline", typeof(RectTransform), typeof(Image));
        lineObj.transform.SetParent(root.transform, false);
        RectTransform lineRt = lineObj.GetComponent<RectTransform>();
        lineRt.anchorMin = Vector2.zero;
        lineRt.anchorMax = Vector2.zero;
        lineRt.pivot = new Vector2(0f, 0.5f);
        lineRt.anchoredPosition = new Vector2(0f, yPos);
        lineRt.sizeDelta = new Vector2(RunnerMinigameEngine.TrackWidth - 52f, 4f);
        Image lineImg = lineObj.GetComponent<Image>();
        lineImg.color = new Color(0.98f, 0.62f, 0.16f, 0.24f);
        lineImg.raycastTarget = false;

        var badgeSurface = LumiWorldUITheme.CreateVectorSurface(
            root.transform,
            "WarningBadge",
            new Color(1f, 0.94f, 0.80f, 0.98f),
            new Color(0.94f, 0.52f, 0.12f, 1f),
            radius: 21f,
            borderThickness: 2.8f,
            shadowDepth: 3f,
            shadowAlpha: 0.25f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform badgeRt = badgeSurface.rectTransform;
        badgeRt.anchorMin = Vector2.zero;
        badgeRt.anchorMax = Vector2.zero;
        badgeRt.pivot = new Vector2(0.5f, 0.5f);
        badgeRt.sizeDelta = new Vector2(44f, 44f);
        badgeRt.anchoredPosition = new Vector2(RunnerMinigameEngine.TrackWidth - 34f, yPos);

        TextMeshProUGUI bangText = LumiWorldUITheme.CreateLabel(
            badgeRt,
            "BangLabel",
            "!",
            25f,
            new Color(0.86f, 0.34f, 0.08f, 1f),
            headingFont: true,
            align: TextAlignmentOptions.Center);
        if (fontAsset != null) bangText.font = fontAsset;
        EconomyHUD.Stretch(bangText.rectTransform);
        bangText.raycastTarget = false;

        warningViews[warning.Id] = new MissileWarningView
        {
            Root = root,
            BadgeRect = badgeRt,
            BadgeSurface = badgeSurface,
            BangText = bangText,
            LineRect = lineRt,
            LineImg = lineImg
        };
    }

    private void HandleMissileWarningLocked(RunnerMissileWarningState warning)
    {
        RhythmProceduralAudio.PlayDirectionSound(audioSource, RhythmDirection.Down);
    }

    private void HandleMissileWarningRemoved(int warningId)
    {
        if (warningViews.TryGetValue(warningId, out MissileWarningView view))
        {
            if (view != null && view.Root != null) Destroy(view.Root);
            warningViews.Remove(warningId);
        }
    }

    private void HandleLivesChanged(int remainingLives)
    {
        for (int i = 0; i < heartIcons.Count; i++)
        {
            if (heartIcons[i] != null)
            {
                bool alive = i < remainingLives;
                heartIcons[i].color = alive ? new Color(0.95f, 0.30f, 0.36f, 1f) : new Color(0.45f, 0.40f, 0.38f, 0.30f);
                heartIcons[i].rectTransform.localScale = alive ? Vector3.one : new Vector3(0.82f, 0.82f, 1f);
            }
        }

        if (engine != null && remainingLives < engine.MaxLives)
        {
            hitFlashAlpha = 0.38f;
            shakeTrauma = 0.72f;
            SpawnHitBurst();
            if (remainingLives > 0)
            {
                RhythmProceduralAudio.PlayBeatSound(audioSource, RhythmHitGrade.Miss);
            }
        }
    }

    private void HandleProgressChanged(float progress, float speedMult)
    {
        if (progressFillImg != null)
        {
            progressFillImg.fillAmount = progress;
        }

        if (progressMarkerRect != null && progressFillImg != null)
        {
            float barWidth = ((RectTransform)progressFillImg.transform.parent).rect.width;
            progressMarkerRect.anchoredPosition = new Vector2(barWidth * progress, 0f);
            progressMarkerRect.localEulerAngles = new Vector3(0f, 0f, Time.unscaledTime * 120f);
        }

        if (progressText != null)
        {
            progressText.text = $"TAMING: <b>{Mathf.RoundToInt(progress * 100f)}%</b>";
        }

        if (timeLeftText != null && engine != null)
        {
            int rem = Mathf.CeilToInt(Mathf.Max(0f, engine.Duration - engine.Elapsed));
            timeLeftText.text = $"<b>{rem}s</b>";
        }
    }

    private void HandleSessionFinished(bool isSuccess, string message)
    {
        if (!isSessionActive || isFinishing) return;
        isFinishing = true;

        foreach (var kvp in warningViews)
        {
            if (kvp.Value != null && kvp.Value.Root != null) Destroy(kvp.Value.Root);
        }
        warningViews.Clear();

        StartCoroutine(FinishDelayRoutine(isSuccess, message));
    }

    private IEnumerator FinishDelayRoutine(bool isSuccess, string message)
    {
        if (isSuccess)
        {
            if (actionHintText != null)
            {
                actionHintText.text = "TAMED! WELL DONE!";
                actionHintText.color = new Color(0.15f, 0.56f, 0.24f, 1f);
            }

            yield return StartCoroutine(MinigameVictoryOverlay.Run(
                transform,
                panelRect,
                fontAsset,
                audioSource,
                currentContext != null ? currentContext.SpeciesName : string.Empty,
                progressFillImg,
                progressText));
        }
        else
        {
            RhythmProceduralAudio.PlayBeatSound(audioSource, RhythmHitGrade.Miss);
            if (actionHintText != null)
            {
                actionHintText.text = "ESCAPED! TRY AGAIN NEXT TIME";
                actionHintText.color = new Color(0.82f, 0.22f, 0.20f, 1f);
            }
            yield return new WaitForSecondsRealtime(0.95f);
        }

        isSessionActive = false;
        completionCallback?.Invoke(new MinigameResult
        {
            IsSuccess = isSuccess,
            Type = MinigameType.ObstacleRunner,
            Score = engine.ObstaclesCleared,
            Accuracy = engine.Progress,
            Message = message
        });
    }

    #endregion

    #region Visual, Parallax & Pooled VFX Updates

    private void UpdateAmbientSparkles()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < ambientSparkles.Count; i++)
        {
            RectTransform sp = ambientSparkles[i];
            if (sp == null) continue;
            float s = 0.78f + 0.28f * Mathf.Sin(t * 2.8f + i * 1.4f);
            sp.localScale = new Vector3(s, s, 1f);
            sp.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 1.4f + i) * 18f);
        }

        if (sunHaloRect != null)
        {
            float hs = 1f + 0.08f * Mathf.Sin(t * 1.8f);
            sunHaloRect.localScale = new Vector3(hs, hs, 1f);
        }
    }

    private void UpdateIdleCountdownVisuals(float dt)
    {
        if (playerTokenRect == null || engine == null) return;
        animClock += dt;
        float bob = Mathf.Sin(animClock * 4.5f) * 2.2f;
        playerTokenRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerX, GetBaseOffset() + engine.PlayerY + bob);
        playerTokenRect.localRotation = Quaternion.identity;
        playerTokenRect.localScale = Vector3.one;
    }

    private void UpdatePlayerVisuals(float dt)
    {
        if (playerTokenRect == null || engine == null) return;

        animClock += dt * engine.SpeedMultiplier;
        float baseOffset = GetBaseOffset();

        float runBob = 0f;
        float tiltDeg = 0f;
        if (engine.Mode == RunnerEnvironmentMode.Ground)
        {
            if (engine.IsGrounded)
            {
                runBob = Mathf.Abs(Mathf.Sin(animClock * 13.5f)) * 5.2f;
                tiltDeg = Mathf.Sin(animClock * 13.5f) * 5.0f - 3.5f;
            }
            else
            {
                tiltDeg = Mathf.Clamp(engine.VelocityY * 0.026f, -18f, 18f);
            }
        }
        else
        {
            if (engine.IsGrounded && !engine.IsHoldingThrust)
            {
                runBob = Mathf.Abs(Mathf.Sin(animClock * 11f)) * 3.5f;
                tiltDeg = Mathf.Sin(animClock * 11f) * 3.5f - 2f;
            }
            else
            {
                runBob = engine.IsHoldingThrust ? Mathf.Sin(animClock * 26f) * 1.5f : 0f;
                tiltDeg = Mathf.Clamp(engine.VelocityY * 0.055f, -22f, 22f);
            }

            if (jetpackGearRect != null)
            {
                float targetAngle;
                if (engine.IsHoldingThrust)
                {
                    targetAngle = -10f + Mathf.Sin(Time.unscaledTime * 28f) * 34f;
                }
                else if (engine.IsGrounded)
                {
                    targetAngle = -14f + Mathf.Sin(animClock * 9f) * 4f;
                }
                else
                {
                    // Glide / dive posture responding smoothly to vertical velocity
                    float velNorm = Mathf.Clamp(engine.VelocityY / 415f, -1f, 1f);
                    targetAngle = Mathf.Lerp(32f, 14f, (velNorm + 1f) * 0.5f);
                }

                float curZ = jetpackGearRect.localEulerAngles.z;
                float nextZ = Mathf.LerpAngle(curZ, targetAngle, dt * 16f);
                jetpackGearRect.localEulerAngles = new Vector3(0f, 0f, nextZ);

                if (rightWingRect != null)
                {
                    float mirrorAngle = engine.IsHoldingThrust
                        ? -(-10f + Mathf.Sin(Time.unscaledTime * 28f - 0.35f) * 34f)
                        : -targetAngle;
                    float curRZ = rightWingRect.localEulerAngles.z;
                    rightWingRect.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(curRZ, mirrorAngle, dt * 16f));
                }
            }
            if (jetpackFlameGlowImg != null)
            {
                float targetGlowA = engine.IsHoldingThrust ? (0.45f + 0.18f * Mathf.Sin(Time.unscaledTime * 28f)) : 0f;
                Color gc = jetpackFlameGlowImg.color;
                gc.a = Mathf.Lerp(gc.a, targetGlowA, dt * 14f);
                jetpackFlameGlowImg.color = gc;
            }
        }

        playerTokenRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerX, baseOffset + engine.PlayerY + runBob);
        playerTokenRect.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);

        currentSquashScale = Vector3.Lerp(currentSquashScale, Vector3.one, dt * 14f);
        playerTokenRect.localScale = currentSquashScale;

        if (playerShadowRect != null && playerShadowImg != null)
        {
            float heightRatio = Mathf.Clamp01(engine.PlayerY / 190f);
            float shadowScale = Mathf.Lerp(1.05f, 0.34f, heightRatio);
            playerShadowRect.localScale = new Vector3(shadowScale, 1f, 1f);
            Color baseShadow = engine.Mode == RunnerEnvironmentMode.Sky
                ? new Color(0.22f, 0.42f, 0.64f, 1f)
                : new Color(0.14f, 0.24f, 0.14f, 1f);
            playerShadowImg.color = new Color(baseShadow.r, baseShadow.g, baseShadow.b, Mathf.Lerp(0.32f, 0.06f, heightRatio));
        }

        if (playerCanvasGroup != null)
        {
            playerCanvasGroup.alpha = engine.IsInvulnerable
                ? (Mathf.Sin(Time.unscaledTime * 28f) > 0f ? 0.35f : 1f)
                : 1f;
        }
    }

    private void UpdatePlayerTrail(float dt)
    {
        if (playerTrailDots.Count == 0 || playerTokenRect == null || engine == null) return;

        bool showTrail = engine.Mode == RunnerEnvironmentMode.Sky || !engine.IsGrounded || engine.SpeedMultiplier > 1.35f;
        trailSampleCooldown -= dt;
        if (trailSampleCooldown <= 0f)
        {
            trailSampleCooldown = 0.028f;
            Vector2 center = playerTokenRect.anchoredPosition + new Vector2(RunnerMinigameEngine.PlayerSize * 0.44f, RunnerMinigameEngine.PlayerSize * 0.50f);
            trailHistory.Enqueue(center);
            while (trailHistory.Count > playerTrailDots.Count + 1)
            {
                trailHistory.Dequeue();
            }
        }

        float scrollBack = engine.CurrentScrollSpeed * dt;
        int count = trailHistory.Count;
        Vector2[] snapshot = trailHistory.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            snapshot[i].x -= scrollBack * (snapshot.Length - i) * 0.45f;
        }

        for (int i = 0; i < playerTrailDots.Count; i++)
        {
            RectTransform dot = playerTrailDots[i];
            Image dotImg = playerTrailImgs[i];
            if (dot == null || dotImg == null) continue;

            int histIdx = count - 2 - i;
            if (!showTrail || histIdx < 0 || histIdx >= snapshot.Length)
            {
                Color c = dotImg.color;
                c.a = Mathf.Lerp(c.a, 0f, dt * 14f);
                dotImg.color = c;
            }
            else
            {
                dot.anchoredPosition = snapshot[histIdx];
                float fade = 1f - (float)i / playerTrailDots.Count;
                Color c = dotImg.color;
                c.a = fade * 0.34f;
                dotImg.color = c;
            }
        }
    }

    private void UpdateGameplayParticles(float dt)
    {
        if (engine != null && particleLayer != null)
        {
            if (engine.Mode == RunnerEnvironmentMode.Sky && engine.IsHoldingThrust)
            {
                jetpackPuffCooldown -= dt;
                if (jetpackPuffCooldown <= 0f)
                {
                    jetpackPuffCooldown = 0.032f;
                    SpawnJetpackFlameParticle();
                }
            }
            else if (engine.Mode == RunnerEnvironmentMode.Ground && engine.IsGrounded)
            {
                runDustCooldown -= dt;
                if (runDustCooldown <= 0f)
                {
                    runDustCooldown = Mathf.Lerp(0.11f, 0.055f, engine.Progress);
                    SpawnParticle(
                        RunnerProceduralSprites.DustPuff,
                        new Vector2(RunnerMinigameEngine.PlayerX + 16f, GetBaseOffset() + 4f),
                        new Vector2(-engine.CurrentScrollSpeed * 0.48f, UnityEngine.Random.Range(18f, 45f)),
                        startSize: UnityEngine.Random.Range(12f, 18f),
                        endSize: 22f,
                        lifetime: 0.28f,
                        new Color(0.88f, 0.90f, 0.72f, 0.55f),
                        gravity: -40f,
                        spinDeg: UnityEngine.Random.Range(-120f, 120f));
                }
            }

            // Đuôi khói tên lửa bão
            missileTrailCooldown -= dt;
            if (missileTrailCooldown <= 0f)
            {
                missileTrailCooldown = 0.040f;
                var list = engine.Obstacles;
                float baseOffset = GetBaseOffset();
                for (int i = 0; i < list.Count; i++)
                {
                    RunnerObstacleState obs = list[i];
                    if (obs.Kind == RunnerObstacleKind.SkyMissile)
                    {
                        bool sparkle = UnityEngine.Random.value < 0.38f;
                        SpawnParticle(
                            sparkle ? RhythmProceduralSprites.SparkleStar : RunnerProceduralSprites.DustPuff,
                            new Vector2(obs.X + obs.Width - 6f, baseOffset + obs.Y + obs.Height * 0.5f + UnityEngine.Random.Range(-4f, 4f)),
                            new Vector2(UnityEngine.Random.Range(45f, 115f), UnityEngine.Random.Range(-22f, 22f)),
                            startSize: sparkle ? 12f : 16f,
                            endSize: 4f,
                            lifetime: 0.26f,
                            sparkle ? new Color(0.54f, 0.90f, 0.78f, 0.88f) : new Color(0.92f, 0.97f, 0.96f, 0.65f),
                            gravity: 0f,
                            spinDeg: 180f);
                    }
                }
            }
        }

        for (int i = activeParticles.Count - 1; i >= 0; i--)
        {
            PooledParticle p = activeParticles[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime || p.Obj == null)
            {
                ReleaseParticle(i);
                continue;
            }

            float t = p.Age / p.Lifetime;
            p.Velocity.y += p.Gravity * dt;
            p.Rect.anchoredPosition += p.Velocity * dt;
            float size = Mathf.Lerp(p.StartSize, p.EndSize, t);
            p.Rect.sizeDelta = new Vector2(size, size);
            if (Mathf.Abs(p.SpinDegPerSec) > 0.1f)
            {
                p.Rect.localEulerAngles += new Vector3(0f, 0f, p.SpinDegPerSec * dt);
            }
            Color c = p.Img.color;
            c.a = Mathf.Lerp(p.StartAlpha, 0f, t * t);
            p.Img.color = c;
        }
    }

    private void SpawnJetpackFlameParticle()
    {
        bool isSpark = UnityEngine.Random.value < 0.45f;
        Vector2 wingPos = new Vector2(
            RunnerMinigameEngine.PlayerX + UnityEngine.Random.Range(-2f, 16f),
            GetBaseOffset() + engine.PlayerY + UnityEngine.Random.Range(14f, 34f));

        SpawnParticle(
            isSpark ? RhythmProceduralSprites.SparkleStar : RunnerProceduralSprites.DustPuff,
            wingPos,
            new Vector2(UnityEngine.Random.Range(-240f, -140f), UnityEngine.Random.Range(-180f, -80f)),
            startSize: isSpark ? UnityEngine.Random.Range(12f, 18f) : UnityEngine.Random.Range(14f, 22f),
            endSize: 4f,
            lifetime: UnityEngine.Random.Range(0.22f, 0.34f),
            isSpark ? new Color(0.98f, 0.92f, 0.52f, 0.90f) : new Color(0.94f, 0.98f, 1f, 0.76f),
            gravity: -90f,
            spinDeg: isSpark ? 220f : 70f);
    }

    private void SpawnDustBurst(Vector2 origin, int count, Color color, float upBias)
    {
        for (int i = 0; i < count; i++)
        {
            float vx = UnityEngine.Random.Range(-150f, 60f);
            float vy = UnityEngine.Random.Range(upBias * 0.4f, upBias * 1.3f);
            SpawnParticle(
                RunnerProceduralSprites.DustPuff,
                origin + new Vector2(UnityEngine.Random.Range(-12f, 12f), UnityEngine.Random.Range(-3f, 6f)),
                new Vector2(vx, vy),
                startSize: UnityEngine.Random.Range(14f, 22f),
                endSize: 28f,
                lifetime: UnityEngine.Random.Range(0.24f, 0.38f),
                color,
                gravity: -90f,
                spinDeg: UnityEngine.Random.Range(-140f, 140f));
        }
    }

    private void SpawnHitBurst()
    {
        if (particleLayer == null || engine == null) return;
        Vector2 center = new Vector2(
            RunnerMinigameEngine.PlayerX + RunnerMinigameEngine.PlayerSize * 0.5f,
            GetBaseOffset() + engine.PlayerY + RunnerMinigameEngine.PlayerSize * 0.5f);

        // Vòng shockwave nổ
        SpawnParticle(
            RhythmProceduralSprites.Ring,
            center,
            Vector2.zero,
            startSize: 28f,
            endSize: 128f,
            lifetime: 0.28f,
            new Color(1f, 0.42f, 0.28f, 0.90f),
            gravity: 0f,
            spinDeg: 0f);

        for (int i = 0; i < 10; i++)
        {
            float ang = (i / 10f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
            float spd = UnityEngine.Random.Range(150f, 260f);
            SpawnParticle(
                RhythmProceduralSprites.SparkleStar,
                center,
                new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd),
                startSize: 18f,
                endSize: 4f,
                lifetime: 0.34f,
                (i % 2 == 0) ? new Color(1f, 0.84f, 0.28f, 0.95f) : new Color(1f, 0.40f, 0.34f, 0.95f),
                gravity: -260f,
                spinDeg: 320f);
        }
    }

    private void SpawnParticle(
        Sprite sprite,
        Vector2 pos,
        Vector2 velocity,
        float startSize,
        float endSize,
        float lifetime,
        Color color,
        float gravity,
        float spinDeg)
    {
        if (particleLayer == null) return;

        PooledParticle p;
        if (particlePool.Count > 0)
        {
            p = particlePool.Pop();
            p.Obj.SetActive(true);
        }
        else
        {
            GameObject obj = new GameObject("RunnerParticle", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(particleLayer, false);
            p = new PooledParticle
            {
                Obj = obj,
                Rect = obj.GetComponent<RectTransform>(),
                Img = obj.GetComponent<Image>()
            };
            p.Rect.anchorMin = Vector2.zero;
            p.Rect.anchorMax = Vector2.zero;
            p.Rect.pivot = new Vector2(0.5f, 0.5f);
            p.Img.raycastTarget = false;
        }

        p.Img.sprite = sprite;
        p.Img.color = color;
        p.Rect.anchoredPosition = pos;
        p.Rect.sizeDelta = new Vector2(startSize, startSize);
        p.Rect.localEulerAngles = new Vector3(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        p.Velocity = velocity;
        p.Age = 0f;
        p.Lifetime = lifetime;
        p.StartSize = startSize;
        p.EndSize = endSize;
        p.StartAlpha = color.a;
        p.Gravity = gravity;
        p.SpinDegPerSec = spinDeg;

        activeParticles.Add(p);
    }

    private void ReleaseParticle(int activeIndex)
    {
        PooledParticle p = activeParticles[activeIndex];
        activeParticles.RemoveAt(activeIndex);
        if (p != null && p.Obj != null)
        {
            p.Obj.SetActive(false);
            particlePool.Push(p);
        }
    }

    private void UpdateObstaclesVisuals(float dt)
    {
        float baseOffset = GetBaseOffset();
        float t = Time.unscaledTime;
        var list = engine.Obstacles;

        for (int i = 0; i < list.Count; i++)
        {
            RunnerObstacleState obs = list[i];
            if (!obstacleViews.TryGetValue(obs.Id, out ObstacleViewEntry entry) || entry?.Rect == null) continue;

            RectTransform rt = entry.Rect;
            if (obs.Kind == RunnerObstacleKind.RollingBoulder)
            {
                rt.anchoredPosition = new Vector2(obs.X + obs.Width * 0.5f, baseOffset + obs.Y + obs.Height * 0.5f);
                rt.localRotation = Quaternion.Euler(0f, 0f, obs.AngleDeg);
            }
            else
            {
                rt.anchoredPosition = new Vector2(obs.X, baseOffset + obs.Y);
                rt.localRotation = Quaternion.Euler(0f, 0f, obs.AngleDeg);
            }

            switch (obs.Kind)
            {
                case RunnerObstacleKind.ZapperBeam:
                {
                    float sway = 1f + 0.03f * Mathf.Sin(t * 9f + obs.Id);
                    rt.localScale = new Vector3(1f, sway, 1f);
                    if (entry.AuraImg != null)
                    {
                        Color ac = entry.AuraImg.color;
                        ac.a = 0.24f + 0.18f * Mathf.Abs(Mathf.Sin(t * 7f + obs.Id));
                        entry.AuraImg.color = ac;
                    }
                    break;
                }

                case RunnerObstacleKind.SkySwooper:
                {
                    float flap = Mathf.Sin(t * 15f + obs.Id);
                    rt.localScale = new Vector3(1f, 0.88f + 0.16f * flap, 1f);
                    rt.localRotation = Quaternion.Euler(0f, 0f, flap * 6f);
                    break;
                }

                case RunnerObstacleKind.HoppingShroom:
                {
                    float stretch = obs.OscillateAmp > 0.1f ? Mathf.Clamp01(obs.Y / obs.OscillateAmp) : 0f;
                    rt.localScale = new Vector3(Mathf.Lerp(1.12f, 0.90f, stretch), Mathf.Lerp(0.86f, 1.14f, stretch), 1f);
                    break;
                }

                case RunnerObstacleKind.StormCloud:
                {
                    if (entry.AuraImg != null)
                    {
                        float flash = Mathf.Sin(t * 14f + obs.Id * 2.1f) > 0.72f ? 0.78f : 0.18f;
                        Color ac = entry.AuraImg.color;
                        ac.a = Mathf.Lerp(ac.a, flash, dt * 18f);
                        entry.AuraImg.color = ac;
                    }
                    break;
                }

                case RunnerObstacleKind.SkyMissile:
                {
                    float vib = Mathf.Sin(t * 42f + obs.Id) * 0.04f;
                    rt.localScale = new Vector3(1f, 1f + vib, 1f);
                    break;
                }
            }
        }
    }

    private void UpdateMissileWarningsVisuals()
    {
        if (engine == null || engine.Mode != RunnerEnvironmentMode.Sky) return;
        float baseOffset = GetBaseOffset();
        float t = Time.unscaledTime;
        var list = engine.MissileWarnings;
        for (int i = 0; i < list.Count; i++)
        {
            RunnerMissileWarningState w = list[i];
            if (!warningViews.TryGetValue(w.Id, out MissileWarningView view) || view == null) continue;

            float yPos = baseOffset + w.Y;
            if (view.BadgeRect != null)
            {
                view.BadgeRect.anchoredPosition = new Vector2(RunnerMinigameEngine.TrackWidth - 34f, yPos);
                float pulseSpeed = w.IsLocked ? 30f : 13f;
                float amp = w.IsLocked ? 0.18f : 0.08f;
                float s = 1f + amp * Mathf.Sin(t * pulseSpeed);
                view.BadgeRect.localScale = new Vector3(s, s, 1f);
            }

            if (view.LineRect != null)
            {
                view.LineRect.anchoredPosition = new Vector2(0f, yPos);
            }

            if (w.IsLocked)
            {
                bool blink = Mathf.Sin(t * 34f) > 0f;
                view.BadgeSurface?.SetStyleColors(
                    blink ? new Color(1f, 0.88f, 0.86f, 1f) : new Color(0.94f, 0.24f, 0.22f, 1f),
                    new Color(0.84f, 0.14f, 0.14f, 1f),
                    3.0f);
                if (view.BangText != null)
                    view.BangText.color = blink ? new Color(0.84f, 0.14f, 0.14f, 1f) : Color.white;
                if (view.LineImg != null)
                    view.LineImg.color = new Color(0.96f, 0.24f, 0.20f, blink ? 0.46f : 0.18f);
            }
            else
            {
                if (view.LineImg != null)
                    view.LineImg.color = new Color(0.98f, 0.62f, 0.16f, 0.24f);
            }
        }
    }

    private void UpdateParallaxDecor(float dt)
    {
        float scroll = engine.CurrentScrollSpeed * dt;

        // Parallax RawImage UV scrolling (tỉ lệ theo chiều rộng hiển thị ~1.875 repeats của texture 512px trên 960px)
        if (farParallaxRaw != null)
        {
            farUvX = (farUvX + (scroll * 0.10f) / 512f) % 1f;
            Rect r = farParallaxRaw.uvRect;
            r.x = farUvX;
            farParallaxRaw.uvRect = r;
        }

        if (midParallaxRaw != null)
        {
            midUvX = (midUvX + (scroll * 0.28f) / 512f) % 1f;
            Rect r = midParallaxRaw.uvRect;
            r.x = midUvX;
            midParallaxRaw.uvRect = r;
        }

        if (floorParallaxRaw != null)
        {
            floorUvX = (floorUvX + scroll / 256f) % 1f;
            Rect r = floorParallaxRaw.uvRect;
            r.x = floorUvX;
            floorParallaxRaw.uvRect = r;
        }

        for (int i = 0; i < decorClouds.Count; i++)
        {
            RectTransform c = decorClouds[i];
            if (c == null) continue;
            Vector2 pos = c.anchoredPosition;
            pos.x -= scroll * (0.16f + (i % 2) * 0.06f);
            if (pos.x < -180f) pos.x = RunnerMinigameEngine.TrackWidth + 140f;
            c.anchoredPosition = pos;
        }

        for (int i = 0; i < groundTufts.Count; i++)
        {
            RectTransform g = groundTufts[i];
            if (g == null) continue;
            Vector2 pos = g.anchoredPosition;
            pos.x -= scroll;
            if (pos.x < -120f) pos.x += 120f * groundTufts.Count;
            g.anchoredPosition = pos;
        }

        for (int i = 0; i < windStreaks.Count; i++)
        {
            WindStreakItem ws = windStreaks[i];
            if (ws?.Rect == null) continue;
            Vector2 pos = ws.Rect.anchoredPosition;
            pos.x -= scroll * ws.SpeedMult;
            if (pos.x < -160f)
            {
                pos.x = RunnerMinigameEngine.TrackWidth + UnityEngine.Random.Range(40f, 180f);
                pos.y = groundFloorHeight + UnityEngine.Random.Range(32f, RunnerMinigameEngine.TrackHeight - 24f);
            }
            ws.Rect.anchoredPosition = pos;
        }
    }

    #endregion

    #region UI Construction (Upgraded Storybook Visuals)

    private void BuildUI(RunnerEnvironmentMode mode)
    {
        const float panelW = 1040f;
        const float panelH = 602f;

        GameObject panelObj = new GameObject("RunnerWoodBoard", typeof(RectTransform), typeof(Image), typeof(ResourceUIInputBlocker));
        panelObj.transform.SetParent(transform, false);
        panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(panelW, panelH);
        panelRect.anchoredPosition = Vector2.zero;

        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.sprite = RhythmProceduralSprites.WoodBoard;
        panelImg.type = Image.Type.Sliced;
        panelImg.color = Color.white;

        RhythmMinigameUIBuilder.CreateTopIvyGarland(panelRect, new Vector2(0f, 290f));
        RhythmMinigameUIBuilder.CreateSideIvyGarland(panelRect, false, offsetX: 508f);
        RhythmMinigameUIBuilder.CreateSideIvyGarland(panelRect, true, offsetX: 508f);
        RhythmMinigameUIBuilder.CreateCornerDecoration(panelRect, new Vector2(-478f, 260f), 0f);
        RhythmMinigameUIBuilder.CreateCornerDecoration(panelRect, new Vector2(478f, 260f), 180f);
        RhythmMinigameUIBuilder.CreateFloraBouquet(panelRect, new Vector2(-482f, -264f), false);
        RhythmMinigameUIBuilder.CreateFloraBouquet(panelRect, new Vector2(482f, -264f), true);

        BuildHeader(panelRect, mode);
        BuildTamingBar(panelRect);
        BuildPlayfield(panelRect, mode);
        BuildFooterControls(panelRect, mode);
    }

    private void BuildHeader(Transform parent, RunnerEnvironmentMode mode)
    {
        string species = !string.IsNullOrEmpty(currentContext.SpeciesName) ? currentContext.SpeciesName : "Wild Creature";
        string envLabel = mode == RunnerEnvironmentMode.Sky ? "SKY GLIDE" : "WILD CHASE";

        var timePill = LumiWorldUITheme.CreateVectorSurface(
            parent, "TimePill", new Color(0.98f, 0.95f, 0.88f, 1f), new Color(0.76f, 0.62f, 0.36f, 1f),
            radius: 18f, borderThickness: 1.5f, shadowDepth: 2f, shadowAlpha: 0.14f, fullCapsule: true, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(timePill.rectTransform, 44f, 26f, 92f, 36f);

        timeLeftText = LumiWorldUITheme.CreateLabel(
            timePill.transform, "TimeLeft", "<b>24s</b>", 16f, new Color(0.38f, 0.24f, 0.10f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        if (fontAsset != null) timeLeftText.font = fontAsset;
        EconomyHUD.Stretch(timeLeftText.rectTransform);
        timeLeftText.raycastTarget = false;

        TextMeshProUGUI titleLbl = LumiWorldUITheme.CreateLabel(
            parent, "TitleText", $"{envLabel} · {species}", 26f, new Color(0.98f, 0.66f, 0.14f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        if (fontAsset != null) titleLbl.font = fontAsset;
        RectTransform titleRt = titleLbl.rectTransform;
        titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -24f);
        titleRt.sizeDelta = new Vector2(540f, 38f);
        titleLbl.raycastTarget = false;
        var tOut = titleLbl.gameObject.AddComponent<Outline>();
        tOut.effectColor = new Color(0.38f, 0.14f, 0.04f, 0.95f);
        tOut.effectDistance = new Vector2(1.7f, -1.7f);

        var hpWell = LumiWorldUITheme.CreateVectorSurface(
            parent, "HpWell", new Color(0.96f, 0.92f, 0.85f, 0.96f), new Color(0.76f, 0.64f, 0.44f, 1f),
            radius: 19f, borderThickness: 1.5f, shadowDepth: 2f, shadowAlpha: 0.14f, fullCapsule: true, raycastTarget: false);
        LumiWorldUITheme.PlaceTopRight(hpWell.rectTransform, 94f, 26f, 126f, 38f);

        heartIcons.Clear();
        for (int i = 0; i < 3; i++)
        {
            GameObject hObj = new GameObject($"Heart_{i}", typeof(RectTransform), typeof(Image));
            hObj.transform.SetParent(hpWell.transform, false);
            LumiWorldUITheme.PlaceTopLeft(hObj.GetComponent<RectTransform>(), 15f + i * 34f, 6f, 26f, 26f);
            Image hImg = hObj.GetComponent<Image>();
            hImg.sprite = RhythmProceduralSprites.Heart;
            hImg.color = new Color(0.95f, 0.30f, 0.36f, 1f);
            hImg.raycastTarget = false;
            heartIcons.Add(hImg);
        }

        GameObject closeObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeObj.transform.SetParent(parent, false);
        LumiWorldUITheme.PlaceTopRight(closeObj.GetComponent<RectTransform>(), 42f, 26f, 38f, 38f);
        Image cImg = closeObj.GetComponent<Image>();
        cImg.sprite = RhythmProceduralSprites.RedCloseBtn;
        cImg.raycastTarget = true;
        Button cBtn = closeObj.GetComponent<Button>();
        cBtn.targetGraphic = cImg;
        cBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        cBtn.onClick.AddListener(CancelSession);
    }

    private void BuildTamingBar(Transform parent)
    {
        GameObject barBg = new GameObject("TamingBarBg", typeof(RectTransform), typeof(Image));
        barBg.transform.SetParent(parent, false);
        RectTransform bgRt = barBg.GetComponent<RectTransform>();
        bgRt.anchorMin = bgRt.anchorMax = new Vector2(0.5f, 1f);
        bgRt.pivot = new Vector2(0.5f, 1f);
        bgRt.anchoredPosition = new Vector2(0f, -78f);
        bgRt.sizeDelta = new Vector2(760f, 34f);

        Image bgImg = barBg.GetComponent<Image>();
        bgImg.sprite = RhythmProceduralSprites.CapsuleBar;
        bgImg.type = Image.Type.Sliced;
        bgImg.color = new Color(0.82f, 0.76f, 0.66f, 1f);
        bgImg.raycastTarget = false;

        var bgOutline = barBg.AddComponent<Outline>();
        bgOutline.effectColor = new Color(0.78f, 0.62f, 0.35f, 0.85f);
        bgOutline.effectDistance = new Vector2(1.2f, -1.2f);

        RhythmMinigameUIBuilder.CreateBarWing(bgRt, new Vector2(-386f, 0f), 0f);
        RhythmMinigameUIBuilder.CreateBarWing(bgRt, new Vector2(386f, 0f), 180f);

        GameObject maskObj = new GameObject("FillMask", typeof(RectTransform), typeof(Image), typeof(Mask));
        maskObj.transform.SetParent(bgRt, false);
        RectTransform maskRt = maskObj.GetComponent<RectTransform>();
        EconomyHUD.Stretch(maskRt);
        maskRt.offsetMin = new Vector2(4f, 4f);
        maskRt.offsetMax = new Vector2(-4f, -4f);
        Image maskImg = maskObj.GetComponent<Image>();
        maskImg.sprite = RhythmProceduralSprites.CapsuleBar;
        maskImg.type = Image.Type.Sliced;
        maskObj.GetComponent<Mask>().showMaskGraphic = false;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(maskRt, false);
        EconomyHUD.Stretch(fillObj.GetComponent<RectTransform>());
        progressFillImg = fillObj.GetComponent<Image>();
        progressFillImg.sprite = RhythmProceduralSprites.GlossyFill;
        progressFillImg.type = Image.Type.Filled;
        progressFillImg.fillMethod = Image.FillMethod.Horizontal;
        progressFillImg.fillAmount = 0f;
        progressFillImg.color = new Color(1f, 0.78f, 0.14f, 1f);
        progressFillImg.raycastTarget = false;

        GameObject markerObj = new GameObject("ProgressMarker", typeof(RectTransform), typeof(Image));
        markerObj.transform.SetParent(fillObj.transform, false);
        progressMarkerRect = markerObj.GetComponent<RectTransform>();
        progressMarkerRect.anchorMin = new Vector2(0f, 0.5f);
        progressMarkerRect.anchorMax = new Vector2(0f, 0.5f);
        progressMarkerRect.sizeDelta = new Vector2(24f, 24f);
        Image markerImg = markerObj.GetComponent<Image>();
        markerImg.sprite = RhythmProceduralSprites.SparkleStar;
        markerImg.color = new Color(1f, 0.96f, 0.58f, 1f);
        markerImg.raycastTarget = false;

        progressText = LumiWorldUITheme.CreateLabel(
            bgRt, "TamingLabel", "TAMING: <b>0%</b>", 15f, new Color(0.46f, 0.22f, 0.05f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        if (fontAsset != null) progressText.font = fontAsset;
        EconomyHUD.Stretch(progressText.rectTransform);
        progressText.raycastTarget = false;
        var pOut = progressText.gameObject.AddComponent<Outline>();
        pOut.effectColor = new Color(1f, 0.95f, 0.75f, 0.7f);
        pOut.effectDistance = new Vector2(0.8f, -0.8f);
    }

    private void BuildPlayfield(Transform parent, RunnerEnvironmentMode mode)
    {
        float vpW = RunnerMinigameEngine.TrackWidth;
        float vpH = RunnerMinigameEngine.TrackHeight + groundFloorHeight;

        var frameSurface = LumiWorldUITheme.CreateVectorSurface(
            parent, "ViewportFrame", new Color(0.42f, 0.28f, 0.14f, 1f), new Color(0.80f, 0.66f, 0.42f, 1f),
            radius: 22f, borderThickness: 2.5f, shadowDepth: 6f, shadowAlpha: 0.22f, fullCapsule: false, raycastTarget: false);
        RectTransform frameRt = frameSurface.rectTransform;
        frameRt.anchorMin = frameRt.anchorMax = frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.anchoredPosition = new Vector2(0f, -14f);
        frameRt.sizeDelta = new Vector2(vpW + 12f, vpH + 12f);

        GameObject vpObj = new GameObject("RunnerViewport", typeof(RectTransform), typeof(RectMask2D), typeof(RawImage));
        vpObj.transform.SetParent(frameRt, false);
        viewportRect = vpObj.GetComponent<RectTransform>();
        viewportRect.anchorMin = viewportRect.anchorMax = viewportRect.pivot = new Vector2(0.5f, 0.5f);
        viewportRect.anchoredPosition = Vector2.zero;
        viewportRect.sizeDelta = new Vector2(vpW, vpH);

        // 1. Nền bầu trời gradient mịn màng
        RawImage vpSky = vpObj.GetComponent<RawImage>();
        vpSky.texture = mode == RunnerEnvironmentMode.Sky ? RunnerProceduralSprites.SkyModeSkyTex : RunnerProceduralSprites.GroundSkyTex;
        vpSky.color = Color.white;
        AddPointerHoldEvents(vpObj);

        // 2. Mặt trời & vầng hào quang ấm áp
        GameObject haloObj = new GameObject("SunHalo", typeof(RectTransform), typeof(Image));
        haloObj.transform.SetParent(viewportRect, false);
        sunHaloRect = haloObj.GetComponent<RectTransform>();
        sunHaloRect.anchorMin = sunHaloRect.anchorMax = sunHaloRect.pivot = new Vector2(1f, 1f);
        sunHaloRect.anchoredPosition = new Vector2(-56f, -44f);
        sunHaloRect.sizeDelta = new Vector2(156f, 156f);
        Image haloImg = haloObj.GetComponent<Image>();
        haloImg.sprite = RunnerProceduralSprites.SoftGlow;
        haloImg.color = new Color(1f, 0.94f, 0.68f, 0.55f);
        haloImg.raycastTarget = false;

        GameObject sunObj = new GameObject("CozySun", typeof(RectTransform), typeof(Image));
        sunObj.transform.SetParent(viewportRect, false);
        RectTransform sunRt = sunObj.GetComponent<RectTransform>();
        sunRt.anchorMin = sunRt.anchorMax = sunRt.pivot = new Vector2(1f, 1f);
        sunRt.anchoredPosition = new Vector2(-56f, -44f);
        sunRt.sizeDelta = new Vector2(64f, 64f);
        Image sunImg = sunObj.GetComponent<Image>();
        sunImg.sprite = RhythmProceduralSprites.PearlOrb;
        sunImg.color = new Color(1f, 0.94f, 0.58f, 0.96f);
        sunImg.raycastTarget = false;

        // 3. Mây trắng bồng bềnh tầng xa
        decorClouds.Clear();
        for (int i = 0; i < 4; i++)
        {
            GameObject cloudObj = new GameObject($"Cloud_{i}", typeof(RectTransform), typeof(Image));
            cloudObj.transform.SetParent(viewportRect, false);
            RectTransform cRt = cloudObj.GetComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.zero;
            cRt.sizeDelta = new Vector2(164f + (i % 2) * 34f, 72f);
            cRt.anchoredPosition = new Vector2(110f + i * 255f, 224f + (i % 2) * 44f);
            Image cImg = cloudObj.GetComponent<Image>();
            cImg.sprite = RunnerProceduralSprites.FluffyCloud;
            cImg.color = new Color(1f, 1f, 1f, mode == RunnerEnvironmentMode.Sky ? 0.78f : 0.92f);
            cImg.raycastTarget = false;
            decorClouds.Add(cRt);
        }

        // 4. Ngôi sao lấp lánh nhẹ trên nền trời
        ambientSparkles.Clear();
        Vector2[] spPositions = { new Vector2(170f, 290f), new Vector2(465f, 308f), new Vector2(735f, 276f) };
        for (int i = 0; i < spPositions.Length; i++)
        {
            GameObject spObj = new GameObject($"SkySparkle_{i}", typeof(RectTransform), typeof(Image));
            spObj.transform.SetParent(viewportRect, false);
            RectTransform spRt = spObj.GetComponent<RectTransform>();
            spRt.anchorMin = spRt.anchorMax = Vector2.zero;
            spRt.anchoredPosition = spPositions[i];
            spRt.sizeDelta = new Vector2(18f, 18f);
            Image spImg = spObj.GetComponent<Image>();
            spImg.sprite = RhythmProceduralSprites.SparkleStar;
            spImg.color = new Color(1f, 0.95f, 0.62f, 0.70f);
            spImg.raycastTarget = false;
            ambientSparkles.Add(spRt);
        }

        // 5. Dải parallax xa & trung cảnh lặp vô tận
        farParallaxRaw = CreateParallaxStrip(
            "FarParallax",
            mode == RunnerEnvironmentMode.Sky ? RunnerProceduralSprites.SkyFarRidgeTex : RunnerProceduralSprites.GroundFarRidgeTex,
            yOffset: groundFloorHeight - 8f,
            height: 146f,
            uvWidth: vpW / 512f);

        midParallaxRaw = CreateParallaxStrip(
            "MidParallax",
            mode == RunnerEnvironmentMode.Sky ? RunnerProceduralSprites.SkyMidCloudsTex : RunnerProceduralSprites.GroundMidHillsTex,
            yOffset: groundFloorHeight - 10f,
            height: 112f,
            uvWidth: vpW / 512f);

        // 6. Vệt gió tốc độ (Sky Mode)
        windStreaks.Clear();
        if (mode == RunnerEnvironmentMode.Sky)
        {
            for (int i = 0; i < 6; i++)
            {
                GameObject wsObj = new GameObject($"WindStreak_{i}", typeof(RectTransform), typeof(Image));
                wsObj.transform.SetParent(viewportRect, false);
                RectTransform wsRt = wsObj.GetComponent<RectTransform>();
                wsRt.anchorMin = Vector2.zero;
                wsRt.anchorMax = Vector2.zero;
                wsRt.sizeDelta = new Vector2(UnityEngine.Random.Range(90f, 155f), 10f);
                wsRt.anchoredPosition = new Vector2(i * 190f, groundFloorHeight + 35f + (i % 3) * 82f);
                Image wsImg = wsObj.GetComponent<Image>();
                wsImg.sprite = RunnerProceduralSprites.SpeedStreak;
                wsImg.color = new Color(1f, 1f, 1f, 0.28f);
                wsImg.raycastTarget = false;
                windStreaks.Add(new WindStreakItem
                {
                    Rect = wsRt,
                    Img = wsImg,
                    SpeedMult = 1.25f + (i % 3) * 0.25f
                });
            }
        }

        // 7. Sàn chạy cuộn vô tận (thảm cỏ & đất / sàn mây bồng bềnh)
        floorParallaxRaw = CreateParallaxStrip(
            "FloorParallax",
            mode == RunnerEnvironmentMode.Sky ? RunnerProceduralSprites.SkyFloorTex : RunnerProceduralSprites.GroundFloorTex,
            yOffset: 0f,
            height: groundFloorHeight + 6f,
            uvWidth: vpW / 256f);

        // 8. Khóm hoa cỏ (Ground) hoặc cụm mây trang trí sàn (Sky)
        groundTufts.Clear();
        for (int i = 0; i < 10; i++)
        {
            GameObject tuftObj = new GameObject(mode == RunnerEnvironmentMode.Sky ? $"FloorCloud_{i}" : $"FlowerTuft_{i}", typeof(RectTransform), typeof(Image));
            tuftObj.transform.SetParent(viewportRect, false);
            RectTransform tRt = tuftObj.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.zero;
            tRt.pivot = new Vector2(0f, 0f);
            tRt.sizeDelta = mode == RunnerEnvironmentMode.Sky ? new Vector2(88f, 38f) : new Vector2(46f, 30f);
            tRt.anchoredPosition = new Vector2(i * 120f, mode == RunnerEnvironmentMode.Sky ? 10f + (i % 2) * 8f : 12f + (i % 2) * 10f);
            Image tImg = tuftObj.GetComponent<Image>();
            tImg.sprite = mode == RunnerEnvironmentMode.Sky ? RunnerProceduralSprites.FluffyCloud : RunnerProceduralSprites.FlowerTuft;
            tImg.color = mode == RunnerEnvironmentMode.Sky ? new Color(1f, 1f, 1f, 0.85f) : Color.white;
            tImg.raycastTarget = false;
            groundTufts.Add(tRt);
        }

        // 9. Lớp hạt VFX dùng chung (Pool)
        GameObject pLayerObj = new GameObject("ParticleLayer", typeof(RectTransform));
        pLayerObj.transform.SetParent(viewportRect, false);
        particleLayer = pLayerObj.transform;
        EconomyHUD.Stretch(pLayerObj.GetComponent<RectTransform>());
        activeParticles.Clear();
        particlePool.Clear();

        // 10. Bóng đổ trên mặt sàn
        GameObject shadowObj = new GameObject("PlayerShadow", typeof(RectTransform), typeof(Image));
        shadowObj.transform.SetParent(viewportRect, false);
        playerShadowRect = shadowObj.GetComponent<RectTransform>();
        playerShadowRect.anchorMin = Vector2.zero;
        playerShadowRect.anchorMax = Vector2.zero;
        playerShadowRect.pivot = new Vector2(0.5f, 0.5f);
        playerShadowRect.sizeDelta = new Vector2(56f, 13f);
        playerShadowRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerX + RunnerMinigameEngine.PlayerSize * 0.5f, groundFloorHeight - 5f);
        playerShadowImg = shadowObj.GetComponent<Image>();
        playerShadowImg.sprite = RhythmProceduralSprites.PearlOrb;
        playerShadowImg.color = mode == RunnerEnvironmentMode.Sky
            ? new Color(0.22f, 0.42f, 0.64f, 0.30f)
            : new Color(0.14f, 0.24f, 0.14f, 0.32f);
        playerShadowImg.raycastTarget = false;

        // 11. Vệt mờ chuyển động phía sau thú
        playerTrailDots.Clear();
        playerTrailImgs.Clear();
        for (int i = 0; i < 4; i++)
        {
            GameObject dotObj = new GameObject($"PlayerTrail_{i}", typeof(RectTransform), typeof(Image));
            dotObj.transform.SetParent(viewportRect, false);
            RectTransform dRt = dotObj.GetComponent<RectTransform>();
            dRt.anchorMin = Vector2.zero;
            dRt.anchorMax = Vector2.zero;
            dRt.pivot = new Vector2(0.5f, 0.5f);
            float sz = Mathf.Lerp(42f, 20f, i / 3f);
            dRt.sizeDelta = new Vector2(sz, sz);
            Image dImg = dotObj.GetComponent<Image>();
            dImg.sprite = RunnerProceduralSprites.SoftGlow;
            dImg.color = mode == RunnerEnvironmentMode.Sky
                ? new Color(0.45f, 0.85f, 1f, 0f)
                : new Color(1f, 0.90f, 0.52f, 0f);
            dImg.raycastTarget = false;
            playerTrailDots.Add(dRt);
            playerTrailImgs.Add(dImg);
        }

        BuildPlayerToken(viewportRect, mode);

        // 12. Viền cảnh báo đỏ khi còn 1 tim + chớp đỏ khi va chạm
        GameObject vigObj = new GameObject("DangerVignette", typeof(RectTransform), typeof(Image));
        vigObj.transform.SetParent(viewportRect, false);
        EconomyHUD.Stretch(vigObj.GetComponent<RectTransform>());
        dangerVignetteImg = vigObj.GetComponent<Image>();
        dangerVignetteImg.sprite = RunnerProceduralSprites.EdgeVignette;
        dangerVignetteImg.color = new Color(0.95f, 0.20f, 0.18f, 0f);
        dangerVignetteImg.raycastTarget = false;

        GameObject flashObj = new GameObject("HitFlash", typeof(RectTransform), typeof(Image));
        flashObj.transform.SetParent(viewportRect, false);
        EconomyHUD.Stretch(flashObj.GetComponent<RectTransform>());
        hitFlashImg = flashObj.GetComponent<Image>();
        hitFlashImg.color = new Color(0.95f, 0.22f, 0.22f, 0f);
        hitFlashImg.raycastTarget = false;
    }

    private RawImage CreateParallaxStrip(string name, Texture2D tex, float yOffset, float height, float uvWidth)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        obj.transform.SetParent(viewportRect, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, yOffset);
        rt.sizeDelta = new Vector2(0f, height);

        RawImage raw = obj.GetComponent<RawImage>();
        raw.texture = tex;
        raw.uvRect = new Rect(0f, 0f, uvWidth, 1f);
        raw.raycastTarget = false;
        return raw;
    }

    private void BuildPlayerToken(Transform parent, RunnerEnvironmentMode mode)
    {
        GameObject tokenObj = new GameObject("PlayerCreatureToken", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        tokenObj.transform.SetParent(parent, false);
        playerTokenRect = tokenObj.GetComponent<RectTransform>();
        playerTokenRect.anchorMin = Vector2.zero;
        playerTokenRect.anchorMax = Vector2.zero;
        playerTokenRect.pivot = new Vector2(0f, 0f);
        playerTokenRect.sizeDelta = new Vector2(RunnerMinigameEngine.PlayerSize, RunnerMinigameEngine.PlayerSize);
        playerTokenRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerX, GetBaseOffset());
        playerCanvasGroup = tokenObj.GetComponent<CanvasGroup>();

        jetpackGearRect = null;
        rightWingRect = null;
        jetpackFlameGlowImg = null;
        if (mode == RunnerEnvironmentMode.Sky)
        {
            // Đôi cánh thiên nhiên gắn 2 bên biểu tượng thú bay (tương tác theo nhịp vỗ cánh & lượn)
            GameObject rwObj = new GameObject("RightWing", typeof(RectTransform), typeof(Image));
            rwObj.transform.SetParent(tokenObj.transform, false);
            rightWingRect = rwObj.GetComponent<RectTransform>();
            rightWingRect.anchorMin = Vector2.zero;
            rightWingRect.anchorMax = Vector2.zero;
            rightWingRect.pivot = new Vector2(0.86f, 0.46f);
            rightWingRect.sizeDelta = new Vector2(54f, 44f);
            rightWingRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerSize - 6f, 36f);
            rightWingRect.localScale = new Vector3(-0.88f, 0.90f, 1f);
            Image rwImg = rwObj.GetComponent<Image>();
            rwImg.sprite = RunnerProceduralSprites.JetpackGear;
            rwImg.color = new Color(0.95f, 0.92f, 0.85f, 0.92f);
            rwImg.raycastTarget = false;

            GameObject lwObj = new GameObject("LeftWing", typeof(RectTransform), typeof(Image));
            lwObj.transform.SetParent(tokenObj.transform, false);
            jetpackGearRect = lwObj.GetComponent<RectTransform>();
            jetpackGearRect.anchorMin = Vector2.zero;
            jetpackGearRect.anchorMax = Vector2.zero;
            jetpackGearRect.pivot = new Vector2(0.86f, 0.46f);
            jetpackGearRect.sizeDelta = new Vector2(58f, 48f);
            jetpackGearRect.anchoredPosition = new Vector2(6f, 36f);
            Image lwImg = lwObj.GetComponent<Image>();
            lwImg.sprite = RunnerProceduralSprites.JetpackGear;
            lwImg.raycastTarget = false;

            GameObject fgObj = new GameObject("WingWindGlow", typeof(RectTransform), typeof(Image));
            fgObj.transform.SetParent(jetpackGearRect, false);
            RectTransform fgRt = fgObj.GetComponent<RectTransform>();
            fgRt.anchorMin = fgRt.anchorMax = new Vector2(0.45f, 0.45f);
            fgRt.pivot = new Vector2(0.5f, 0.5f);
            fgRt.sizeDelta = new Vector2(46f, 46f);
            jetpackFlameGlowImg = fgObj.GetComponent<Image>();
            jetpackFlameGlowImg.sprite = RunnerProceduralSprites.SoftGlow;
            jetpackFlameGlowImg.color = new Color(0.92f, 0.98f, 0.84f, 0f);
            jetpackFlameGlowImg.raycastTarget = false;
        }

        Image bgImg = tokenObj.GetComponent<Image>();
        bgImg.sprite = RhythmProceduralSprites.PearlOrb;
        bgImg.color = new Color(1f, 0.97f, 0.90f, 1f);
        bgImg.raycastTarget = false;

        GameObject clipObj = new GameObject("AvatarClip", typeof(RectTransform), typeof(Image), typeof(Mask));
        clipObj.transform.SetParent(tokenObj.transform, false);
        RectTransform clipRt = clipObj.GetComponent<RectTransform>();
        clipRt.anchorMin = new Vector2(0.06f, 0.06f);
        clipRt.anchorMax = new Vector2(0.94f, 0.94f);
        clipRt.sizeDelta = Vector2.zero;
        Image clipImg = clipObj.GetComponent<Image>();
        clipImg.sprite = RhythmProceduralSprites.PearlOrb;
        clipImg.color = Color.white;
        clipImg.raycastTarget = false;
        Mask clipMask = clipObj.GetComponent<Mask>();
        clipMask.showMaskGraphic = false;

        GameObject avtObj = new GameObject("CreatureAvatar", typeof(RectTransform), typeof(Image));
        avtObj.transform.SetParent(clipObj.transform, false);
        RectTransform avtRt = avtObj.GetComponent<RectTransform>();
        avtRt.anchorMin = Vector2.zero;
        avtRt.anchorMax = Vector2.one;
        avtRt.sizeDelta = Vector2.zero;
        Image avtImg = avtObj.GetComponent<Image>();
        avtImg.preserveAspect = true;
        avtImg.sprite = ResolveCreatureSprite();
        avtImg.raycastTarget = false;

        GameObject ringObj = new GameObject("WarmAuraRing", typeof(RectTransform), typeof(Image));
        ringObj.transform.SetParent(tokenObj.transform, false);
        RectTransform ringRt = ringObj.GetComponent<RectTransform>();
        ringRt.anchorMin = Vector2.zero;
        ringRt.anchorMax = Vector2.one;
        ringRt.sizeDelta = new Vector2(8f, 8f);
        Image ringImg = ringObj.GetComponent<Image>();
        ringImg.sprite = RhythmProceduralSprites.Ring;
        ringImg.color = mode == RunnerEnvironmentMode.Sky
            ? new Color(0.24f, 0.72f, 0.96f, 0.96f)
            : new Color(0.96f, 0.56f, 0.22f, 0.96f);
        ringImg.raycastTarget = false;
    }

    private Sprite ResolveCreatureSprite()
    {
        string speciesKey = currentContext?.CreatureCard?.animalSpeciesData != null
            ? currentContext.CreatureCard.animalSpeciesData.speciesID
            : currentContext?.SpeciesName;

        if (!string.IsNullOrEmpty(speciesKey))
        {
            Sprite avt = HabitatCreaturePanelStyle.GetCreatureAvatar(speciesKey, CreatureQualityRank.RankI);
            if (avt != null) return avt;
        }

        if (currentContext?.CreatureCard != null && currentContext.CreatureCard.cardImage != null)
        {
            return currentContext.CreatureCard.cardImage;
        }

        return RhythmProceduralSprites.PearlOrb;
    }

    private void BuildFooterControls(Transform parent, RunnerEnvironmentMode mode)
    {
        static void PlaceBottom(RectTransform rt, bool rightSide, float xFromEdge, float yFromBottom, float w, float h)
        {
            float ax = rightSide ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, 0f);
            rt.anchoredPosition = new Vector2(rightSide ? -xFromEdge : xFromEdge, yFromBottom);
            rt.sizeDelta = new Vector2(w, h);
        }

        var keyCapSurface = LumiWorldUITheme.CreateVectorSurface(
            parent, "SpaceClickKeycap", new Color(1f, 0.98f, 0.93f, 1f), new Color(0.68f, 0.54f, 0.34f, 1f),
            radius: 22f, borderThickness: 1.8f, shadowDepth: 2.5f, shadowAlpha: 0.16f, fullCapsule: true, raycastTarget: false);
        PlaceBottom(keyCapSurface.rectTransform, false, 44f, 22f, 186f, 44f);

        TextMeshProUGUI keyTxt = LumiWorldUITheme.CreateLabel(
            keyCapSurface.transform, "KeyLabel", "SPACE  /  CLICK", 15.5f, new Color(0.32f, 0.20f, 0.10f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        if (fontAsset != null) keyTxt.font = fontAsset;
        EconomyHUD.Stretch(keyTxt.rectTransform);
        keyTxt.raycastTarget = false;

        string hint = mode == RunnerEnvironmentMode.Sky
            ? "Hold to fly — dodge thorny vines & storm hawks!"
            : "Space/Click to jump — S/Down to drop fast!";
        actionHintText = LumiWorldUITheme.CreateLabel(
            parent, "HintText", hint, 15f, new Color(0.34f, 0.22f, 0.12f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        if (fontAsset != null) actionHintText.font = fontAsset;
        PlaceBottom(actionHintText.rectTransform, false, 240f, 26f, 505f, 36f);

        Button jumpBtn = LumiWorldUITheme.CreateVectorPillButton(
            parent,
            "JumpActionButton",
            mode == RunnerEnvironmentMode.Sky ? "FLY!" : "JUMP!",
            null,
            primary: true,
            fontSize: 18.5f,
            onClick: null,
            out RoundedCapsuleGraphic jBg,
            out _,
            out TextMeshProUGUI btnLbl,
            radius: 25f,
            fullCapsule: true);
        if (fontAsset != null && btnLbl != null) btnLbl.font = fontAsset;
        jBg.SetStyleColors(new Color(0.18f, 0.65f, 0.34f, 1f), new Color(0.11f, 0.44f, 0.21f, 1f), 1.6f);
        jumpBtn.gameObject.AddComponent<DialogButtonJuice>();
        PlaceBottom(jumpBtn.GetComponent<RectTransform>(), true, 44f, 18f, 232f, 50f);

        AddPointerHoldEvents(jumpBtn.gameObject);
    }

    private void AddPointerHoldEvents(GameObject target)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>() ?? target.AddComponent<EventTrigger>();

        var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        downEntry.callback.AddListener(_ =>
        {
            if (!isCountingDown) pointerHeld = true;
        });
        trigger.triggers.Add(downEntry);

        var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        upEntry.callback.AddListener(_ => pointerHeld = false);
        trigger.triggers.Add(upEntry);

        var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener(_ => pointerHeld = false);
        trigger.triggers.Add(exitEntry);
    }

    private IEnumerator AnimateIntroRoutine()
    {
        if (panelRect == null) yield break;
        float t = 0f;
        while (t < 0.16f)
        {
            t += Time.unscaledDeltaTime;
            float s = Mathf.SmoothStep(0.90f, 1f, t / 0.16f);
            panelRect.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        panelRect.localScale = Vector3.one;
    }

    #endregion
}
