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
/// Giao diện UI 2D phong cách Storybook Thiên Nhiên đồng bộ với Rhythm Minigame:
/// - Ground Mode: Chạy nhảy vượt chướng ngại vật kiểu khủng long (đá rêu, bụi hoa, khúc gỗ, mây thấp).
/// - Sky Mode: Kiểu Jetpack Joyride — chạy trên tầng mây, giữ nút để bay jetpack có luồng tia sáng,
///   né các thanh tia sét xoay góc (ngang/dọc/chéo) và mũi tên bão có biểu tượng cảnh báo khóa mục tiêu (!).
/// - Khi thắng hiển thị chung hiệu ứng chiến thắng "TAMED!" (MinigameVictoryOverlay) đồng bộ với Rhythm Minigame.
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

    private sealed class JetpackPuff
    {
        public GameObject Obj;
        public RectTransform Rect;
        public Image Img;
        public Vector2 Velocity;
        public float Age;
        public float Lifetime;
        public float StartSize;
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
    private readonly List<Image> heartIcons = new List<Image>();

    private RectTransform viewportRect;
    private RectTransform playerTokenRect;
    private RectTransform playerShadowRect;
    private Image playerShadowImg;
    private CanvasGroup playerCanvasGroup;
    private readonly Dictionary<int, RectTransform> obstacleViews = new Dictionary<int, RectTransform>();
    private readonly Dictionary<int, MissileWarningView> warningViews = new Dictionary<int, MissileWarningView>();
    private readonly List<JetpackPuff> jetpackPuffs = new List<JetpackPuff>();
    private readonly List<RectTransform> decorClouds = new List<RectTransform>();
    private readonly List<RectTransform> groundTufts = new List<RectTransform>();
    private readonly List<RectTransform> ambientSparkles = new List<RectTransform>();

    private TextMeshProUGUI actionHintText;
    private AudioSource audioSource;
    private TMP_FontAsset fontAsset;

    // Animation state
    private float animClock = 0f;
    private Vector3 currentSquashScale = Vector3.one;
    private readonly float groundFloorHeight = 52f;
    private bool pointerHeld = false;
    private float hitFlashAlpha = 0f;
    private float jetpackPuffCooldown = 0f;

    // Cached procedural 2D sprites
    private static Sprite cloudSprite;
    private static Sprite rockSprite;
    private static Sprite bushSprite;
    private static Sprite logSprite;
    private static Sprite stormCloudSprite;
    private static Sprite branchSprite;
    private static Sprite flowerTuftSprite;
    private static Sprite zapperBeamSprite;
    private static Sprite skyMissileSprite;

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
        jetpackPuffCooldown = 0f;

        var skin = Resources.Load<ResourceInventoryUISkin>("UI/ResourceInventoryUISkin");
        fontAsset = skin != null && skin.font != null ? skin.font : LumiWorldUITheme.Heading;

        RhythmProceduralSprites.EnsureLoaded();
        EnsureRunnerSprites();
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

        engine.Initialize(mode, duration: 22f, maxLives: 3);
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

        if (hitFlashAlpha > 0f && hitFlashImg != null)
        {
            hitFlashAlpha = Mathf.Max(0f, hitFlashAlpha - Time.unscaledDeltaTime * 2.4f);
            hitFlashImg.color = new Color(0.92f, 0.24f, 0.24f, hitFlashAlpha);
        }

        UpdateAmbientSparkles();

        if (isCountingDown)
        {
            UpdateIdleCountdownVisuals(Time.unscaledDeltaTime);
            return;
        }

        bool keyHeld = false;
        if (Keyboard.current != null)
        {
            keyHeld = Keyboard.current.spaceKey.isPressed
                   || Keyboard.current.upArrowKey.isPressed
                   || Keyboard.current.wKey.isPressed;
        }

        engine.SetThrust(keyHeld || pointerHeld);
        engine.Tick(Time.deltaTime);

        UpdatePlayerVisuals(Time.deltaTime);
        UpdateJetpackPuffs(Time.deltaTime);
        UpdateObstaclesVisuals();
        UpdateMissileWarningsVisuals();
        UpdateParallaxDecor(Time.deltaTime);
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
        string readyText = mode == RunnerEnvironmentMode.Sky ? "HOLD TO JETPACK!" : "JUMP OBSTACLES!";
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
        currentSquashScale = engine != null && engine.Mode == RunnerEnvironmentMode.Sky
            ? new Vector3(0.90f, 1.14f, 1f)
            : new Vector3(0.84f, 1.22f, 1f);
        RhythmProceduralAudio.PlayDirectionSound(audioSource, RhythmDirection.Up);
    }

    private void HandlePlayerLanded()
    {
        currentSquashScale = engine != null && engine.Mode == RunnerEnvironmentMode.Sky
            ? new Vector3(1.14f, 0.86f, 1f)
            : new Vector3(1.20f, 0.80f, 1f);
    }

    private float GetBaseOffset() => groundFloorHeight - 6f;

    private void HandleObstacleSpawned(RunnerObstacleState obs)
    {
        if (viewportRect == null) return;

        GameObject obsObj = new GameObject($"Obstacle_{obs.Id}_{obs.Kind}");
        obsObj.transform.SetParent(viewportRect, false);
        RectTransform rt = obsObj.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = obs.UsesCenterPivot ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(obs.Width, obs.Height);

        Image img = obsObj.AddComponent<Image>();
        img.sprite = GetObstacleSprite(obs.Kind);
        img.color = Color.white;
        img.raycastTarget = false;

        rt.anchoredPosition = new Vector2(obs.X, GetBaseOffset() + obs.Y);
        rt.localRotation = Quaternion.Euler(0f, 0f, obs.AngleDeg);
        obstacleViews[obs.Id] = rt;

        if (obs.Kind == RunnerObstacleKind.SkyMissile)
        {
            RhythmProceduralAudio.PlayDirectionSound(audioSource, RhythmDirection.Right);
        }
    }

    private void HandleObstacleDespawned(int obstacleId)
    {
        if (obstacleViews.TryGetValue(obstacleId, out RectTransform rt))
        {
            if (rt != null) Destroy(rt.gameObject);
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

        // Đường cảnh báo mảnh báo trước quỹ đạo mũi tên bão
        GameObject lineObj = new GameObject("WarningSightline", typeof(RectTransform), typeof(Image));
        lineObj.transform.SetParent(root.transform, false);
        RectTransform lineRt = lineObj.GetComponent<RectTransform>();
        lineRt.anchorMin = Vector2.zero;
        lineRt.anchorMax = Vector2.zero;
        lineRt.pivot = new Vector2(0f, 0.5f);
        lineRt.anchoredPosition = new Vector2(0f, yPos);
        lineRt.sizeDelta = new Vector2(RunnerMinigameEngine.TrackWidth - 52f, 3f);
        Image lineImg = lineObj.GetComponent<Image>();
        lineImg.color = new Color(0.98f, 0.62f, 0.16f, 0.24f);
        lineImg.raycastTarget = false;

        // Biểu tượng cảnh báo (!) ở mép phải kiểu Jetpack Joyride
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
        badgeRt.sizeDelta = new Vector2(42f, 42f);
        badgeRt.anchoredPosition = new Vector2(RunnerMinigameEngine.TrackWidth - 34f, yPos);

        TextMeshProUGUI bangText = LumiWorldUITheme.CreateLabel(
            badgeRt,
            "BangLabel",
            "!",
            24f,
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
            }
        }

        if (engine != null && remainingLives < engine.MaxLives)
        {
            hitFlashAlpha = 0.32f;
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

        // Dọn sạch các cảnh báo tên lửa đang chớp khi kết thúc phiên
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

            // Hiển thị bảng thông báo chiến thắng "TAMED!" đồng bộ với Rhythm Minigame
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

    #region Visual & Procedural Animation Updates

    private void UpdateAmbientSparkles()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < ambientSparkles.Count; i++)
        {
            RectTransform sp = ambientSparkles[i];
            if (sp == null) continue;
            float s = 0.80f + 0.25f * Mathf.Sin(t * 2.8f + i * 1.4f);
            sp.localScale = new Vector3(s, s, 1f);
            sp.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 1.4f + i) * 14f);
        }
    }

    private void UpdateIdleCountdownVisuals(float dt)
    {
        if (playerTokenRect == null || engine == null) return;
        animClock += dt;
        float bob = Mathf.Sin(animClock * 4.5f) * 1.8f;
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
                runBob = Mathf.Abs(Mathf.Sin(animClock * 13f)) * 5f;
                tiltDeg = Mathf.Sin(animClock * 13f) * 4.5f - 3f;
            }
            else
            {
                tiltDeg = Mathf.Clamp(engine.VelocityY * 0.024f, -16f, 16f);
            }
        }
        else
        {
            if (engine.IsGrounded && !engine.IsHoldingThrust)
            {
                // Chạy lướt nhẹ trên tầng mây khi chưa kích hoạt Jetpack
                runBob = Mathf.Abs(Mathf.Sin(animClock * 11f)) * 3.5f;
                tiltDeg = Mathf.Sin(animClock * 11f) * 3.5f - 2f;
            }
            else
            {
                runBob = engine.IsHoldingThrust ? Mathf.Sin(animClock * 24f) * 1.4f : 0f;
                tiltDeg = Mathf.Clamp(engine.VelocityY * 0.052f, -20f, 20f);
            }
        }

        playerTokenRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerX, baseOffset + engine.PlayerY + runBob);
        playerTokenRect.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);

        currentSquashScale = Vector3.Lerp(currentSquashScale, Vector3.one, dt * 14f);
        playerTokenRect.localScale = currentSquashScale;

        if (playerShadowRect != null && playerShadowImg != null)
        {
            float heightRatio = Mathf.Clamp01(engine.PlayerY / 180f);
            float shadowScale = Mathf.Lerp(1.0f, 0.36f, heightRatio);
            playerShadowRect.localScale = new Vector3(shadowScale, 1f, 1f);
            Color baseShadow = engine.Mode == RunnerEnvironmentMode.Sky
                ? new Color(0.24f, 0.42f, 0.62f, 1f)
                : new Color(0.14f, 0.24f, 0.14f, 1f);
            playerShadowImg.color = new Color(baseShadow.r, baseShadow.g, baseShadow.b, Mathf.Lerp(0.30f, 0.06f, heightRatio));
        }

        if (playerCanvasGroup != null)
        {
            playerCanvasGroup.alpha = engine.IsInvulnerable
                ? (Mathf.Sin(Time.unscaledTime * 28f) > 0f ? 0.35f : 1f)
                : 1f;
        }
    }

    private void UpdateJetpackPuffs(float dt)
    {
        if (engine != null && engine.Mode == RunnerEnvironmentMode.Sky && engine.IsHoldingThrust && viewportRect != null)
        {
            jetpackPuffCooldown -= dt;
            if (jetpackPuffCooldown <= 0f)
            {
                jetpackPuffCooldown = 0.036f;
                SpawnJetpackPuff();
            }
        }

        for (int i = jetpackPuffs.Count - 1; i >= 0; i--)
        {
            JetpackPuff puff = jetpackPuffs[i];
            puff.Age += dt;
            if (puff.Age >= puff.Lifetime || puff.Obj == null)
            {
                if (puff.Obj != null) Destroy(puff.Obj);
                jetpackPuffs.RemoveAt(i);
                continue;
            }

            float t = puff.Age / puff.Lifetime;
            puff.Rect.anchoredPosition += puff.Velocity * dt;
            float size = Mathf.Lerp(puff.StartSize, puff.StartSize * 0.25f, t);
            puff.Rect.sizeDelta = new Vector2(size, size);
            Color c = puff.Img.color;
            c.a = Mathf.Lerp(0.90f, 0f, t);
            puff.Img.color = c;
        }
    }

    private void SpawnJetpackPuff()
    {
        GameObject obj = new GameObject("JetpackPuff", typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(viewportRect, false);
        if (playerTokenRect != null)
        {
            obj.transform.SetSiblingIndex(Mathf.Max(0, playerTokenRect.GetSiblingIndex()));
        }

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        float startSize = UnityEngine.Random.Range(14f, 22f);
        rt.sizeDelta = new Vector2(startSize, startSize);
        rt.anchoredPosition = new Vector2(
            RunnerMinigameEngine.PlayerX + UnityEngine.Random.Range(10f, 24f),
            GetBaseOffset() + engine.PlayerY + UnityEngine.Random.Range(2f, 14f));

        Image img = obj.GetComponent<Image>();
        bool isSpark = UnityEngine.Random.value < 0.45f;
        img.sprite = isSpark ? RhythmProceduralSprites.SparkleStar : RhythmProceduralSprites.PearlOrb;
        img.color = isSpark
            ? new Color(1f, 0.86f, 0.30f, 0.92f)
            : new Color(0.88f, 0.96f, 1f, 0.85f);
        img.raycastTarget = false;

        jetpackPuffs.Add(new JetpackPuff
        {
            Obj = obj,
            Rect = rt,
            Img = img,
            Velocity = new Vector2(UnityEngine.Random.Range(-250f, -150f), UnityEngine.Random.Range(-220f, -110f)),
            Age = 0f,
            Lifetime = UnityEngine.Random.Range(0.24f, 0.34f),
            StartSize = startSize
        });
    }

    private void UpdateObstaclesVisuals()
    {
        float baseOffset = GetBaseOffset();
        float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 18f);
        var list = engine.Obstacles;
        for (int i = 0; i < list.Count; i++)
        {
            RunnerObstacleState obs = list[i];
            if (obstacleViews.TryGetValue(obs.Id, out RectTransform rt) && rt != null)
            {
                rt.anchoredPosition = new Vector2(obs.X, baseOffset + obs.Y);
                if (obs.Kind == RunnerObstacleKind.ZapperBeam)
                {
                    rt.localScale = new Vector3(1f, pulse, 1f);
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
                float pulseSpeed = w.IsLocked ? 28f : 12f;
                float amp = w.IsLocked ? 0.16f : 0.08f;
                float s = 1f + amp * Mathf.Sin(t * pulseSpeed);
                view.BadgeRect.localScale = new Vector3(s, s, 1f);
            }

            if (view.LineRect != null)
            {
                view.LineRect.anchoredPosition = new Vector2(0f, yPos);
            }

            if (w.IsLocked)
            {
                bool blink = Mathf.Sin(t * 32f) > 0f;
                view.BadgeSurface?.SetStyleColors(
                    blink ? new Color(1f, 0.88f, 0.86f, 1f) : new Color(0.94f, 0.24f, 0.22f, 1f),
                    new Color(0.84f, 0.14f, 0.14f, 1f),
                    3.0f);
                if (view.BangText != null)
                    view.BangText.color = blink ? new Color(0.84f, 0.14f, 0.14f, 1f) : Color.white;
                if (view.LineImg != null)
                    view.LineImg.color = new Color(0.96f, 0.24f, 0.20f, blink ? 0.42f : 0.16f);
            }
            else
            {
                if (view.LineImg != null)
                    view.LineImg.color = new Color(0.98f, 0.62f, 0.16f, 0.22f);
            }
        }
    }

    private void UpdateParallaxDecor(float dt)
    {
        float scroll = engine.CurrentScrollSpeed * dt;

        for (int i = 0; i < decorClouds.Count; i++)
        {
            RectTransform c = decorClouds[i];
            if (c == null) continue;
            Vector2 pos = c.anchoredPosition;
            pos.x -= scroll * 0.24f;
            if (pos.x < -140f) pos.x = RunnerMinigameEngine.TrackWidth + 100f;
            c.anchoredPosition = pos;
        }

        for (int i = 0; i < groundTufts.Count; i++)
        {
            RectTransform g = groundTufts[i];
            if (g == null) continue;
            Vector2 pos = g.anchoredPosition;
            pos.x -= scroll;
            if (pos.x < -110f) pos.x += 110f * groundTufts.Count;
            g.anchoredPosition = pos;
        }
    }

    #endregion

    #region UI Construction (Cute Storybook Style matching Rhythm Minigame)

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

        // Đồng bộ trang trí dây leo, hoa cỏ đáng yêu như Rhythm Minigame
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
        string envLabel = mode == RunnerEnvironmentMode.Sky ? "JETPACK CHASE" : "WILD CHASE";

        // Đồng hồ đếm ngược gọn xinh ở góc trái (đối xứng với tim HP + nút đóng ở góc phải)
        var timePill = LumiWorldUITheme.CreateVectorSurface(
            parent, "TimePill", new Color(0.98f, 0.95f, 0.88f, 1f), new Color(0.76f, 0.62f, 0.36f, 1f),
            radius: 18f, borderThickness: 1.5f, shadowDepth: 2f, shadowAlpha: 0.14f, fullCapsule: true, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(timePill.rectTransform, 44f, 26f, 92f, 36f);

        timeLeftText = LumiWorldUITheme.CreateLabel(
            timePill.transform, "TimeLeft", "<b>22s</b>", 16f, new Color(0.38f, 0.24f, 0.10f, 1f), headingFont: true, align: TextAlignmentOptions.Center);
        if (fontAsset != null) timeLeftText.font = fontAsset;
        EconomyHUD.Stretch(timeLeftText.rectTransform);
        timeLeftText.raycastTarget = false;

        // Tiêu đề căn giữa cân đối hài hòa phía trên thanh tiến trình (giống Rhythm Tame)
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

        // Cụm 3 tim HP trong viên thuốc kẹo ấm bên phải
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

        // Nút đóng đỏ kiểu Rhythm Minigame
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
        bgImg.color = new Color(0.92f, 0.88f, 0.80f, 1f);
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
        progressFillImg.color = new Color(0.98f, 0.74f, 0.16f, 1f);
        progressFillImg.raycastTarget = false;

        GameObject markerObj = new GameObject("ProgressMarker", typeof(RectTransform), typeof(Image));
        markerObj.transform.SetParent(fillObj.transform, false);
        progressMarkerRect = markerObj.GetComponent<RectTransform>();
        progressMarkerRect.anchorMin = new Vector2(0f, 0.5f);
        progressMarkerRect.anchorMax = new Vector2(0f, 0.5f);
        progressMarkerRect.sizeDelta = new Vector2(22f, 22f);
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
            parent, "ViewportFrame", new Color(0.46f, 0.31f, 0.16f, 1f), new Color(0.78f, 0.64f, 0.42f, 1f),
            radius: 22f, borderThickness: 2.5f, shadowDepth: 6f, shadowAlpha: 0.20f, fullCapsule: false, raycastTarget: false);
        RectTransform frameRt = frameSurface.rectTransform;
        frameRt.anchorMin = frameRt.anchorMax = frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.anchoredPosition = new Vector2(0f, -14f);
        frameRt.sizeDelta = new Vector2(vpW + 12f, vpH + 12f);

        GameObject vpObj = new GameObject("RunnerViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        vpObj.transform.SetParent(frameRt, false);
        viewportRect = vpObj.GetComponent<RectTransform>();
        viewportRect.anchorMin = viewportRect.anchorMax = viewportRect.pivot = new Vector2(0.5f, 0.5f);
        viewportRect.anchoredPosition = Vector2.zero;
        viewportRect.sizeDelta = new Vector2(vpW, vpH);

        Image vpBg = vpObj.GetComponent<Image>();
        vpBg.color = mode == RunnerEnvironmentMode.Sky
            ? new Color(0.54f, 0.80f, 0.96f, 1f)
            : new Color(0.84f, 0.95f, 0.92f, 1f);
        AddPointerHoldEvents(vpObj);

        // Nền trời dịu + vầng sáng ấm góc trên phải
        GameObject upperSky = new GameObject("UpperSkyBand", typeof(RectTransform), typeof(Image));
        upperSky.transform.SetParent(viewportRect, false);
        RectTransform usRt = upperSky.GetComponent<RectTransform>();
        usRt.anchorMin = new Vector2(0f, 1f);
        usRt.anchorMax = new Vector2(1f, 1f);
        usRt.pivot = new Vector2(0.5f, 1f);
        usRt.sizeDelta = new Vector2(0f, 118f);
        Image usImg = upperSky.GetComponent<Image>();
        usImg.color = mode == RunnerEnvironmentMode.Sky
            ? new Color(0.36f, 0.66f, 0.92f, 0.58f)
            : new Color(0.72f, 0.90f, 0.96f, 0.65f);
        usImg.raycastTarget = false;

        GameObject sunObj = new GameObject("CozySun", typeof(RectTransform), typeof(Image));
        sunObj.transform.SetParent(viewportRect, false);
        RectTransform sunRt = sunObj.GetComponent<RectTransform>();
        sunRt.anchorMin = sunRt.anchorMax = sunRt.pivot = new Vector2(1f, 1f);
        sunRt.anchoredPosition = new Vector2(-42f, -34f);
        sunRt.sizeDelta = new Vector2(64f, 64f);
        Image sunImg = sunObj.GetComponent<Image>();
        sunImg.sprite = RhythmProceduralSprites.PearlOrb;
        sunImg.color = new Color(1f, 0.92f, 0.56f, 0.90f);
        sunImg.raycastTarget = false;

        // Mây trắng mềm mại (parallax tầng xa)
        decorClouds.Clear();
        for (int i = 0; i < 4; i++)
        {
            GameObject cloudObj = new GameObject($"Cloud_{i}", typeof(RectTransform), typeof(Image));
            cloudObj.transform.SetParent(viewportRect, false);
            RectTransform cRt = cloudObj.GetComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.zero;
            cRt.sizeDelta = new Vector2(124f + (i % 2) * 24f, 52f);
            cRt.anchoredPosition = new Vector2(120f + i * 245f, 224f + (i % 2) * 40f);
            Image cImg = cloudObj.GetComponent<Image>();
            cImg.sprite = cloudSprite;
            cImg.color = new Color(1f, 1f, 1f, mode == RunnerEnvironmentMode.Sky ? 0.72f : 0.90f);
            cImg.raycastTarget = false;
            decorClouds.Add(cRt);
        }

        // Vài ngôi sao lấp lánh dễ thương trên nền
        ambientSparkles.Clear();
        Vector2[] spPositions = { new Vector2(180f, 280f), new Vector2(490f, 295f), new Vector2(760f, 265f) };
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
            spImg.color = new Color(1f, 0.94f, 0.56f, 0.65f);
            spImg.raycastTarget = false;
            ambientSparkles.Add(spRt);
        }

        groundTufts.Clear();
        if (mode == RunnerEnvironmentMode.Ground)
        {
            GameObject horizonObj = new GameObject("HorizonGlow", typeof(RectTransform), typeof(Image));
            horizonObj.transform.SetParent(viewportRect, false);
            RectTransform hzRt = horizonObj.GetComponent<RectTransform>();
            hzRt.anchorMin = new Vector2(0f, 0f);
            hzRt.anchorMax = new Vector2(1f, 0f);
            hzRt.pivot = new Vector2(0.5f, 0f);
            hzRt.anchoredPosition = new Vector2(0f, groundFloorHeight);
            hzRt.sizeDelta = new Vector2(0f, 76f);
            Image hzImg = horizonObj.GetComponent<Image>();
            hzImg.color = new Color(0.93f, 0.98f, 0.93f, 0.72f);
            hzImg.raycastTarget = false;

            GameObject hillObj = new GameObject("DistantHills", typeof(RectTransform), typeof(Image));
            hillObj.transform.SetParent(viewportRect, false);
            RectTransform hRt = hillObj.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0f);
            hRt.anchorMax = new Vector2(1f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, groundFloorHeight);
            hRt.sizeDelta = new Vector2(0f, 34f);
            Image hImg = hillObj.GetComponent<Image>();
            hImg.color = new Color(0.64f, 0.86f, 0.66f, 0.88f);
            hImg.raycastTarget = false;

            GameObject groundObj = new GameObject("GroundFloor", typeof(RectTransform), typeof(Image));
            groundObj.transform.SetParent(viewportRect, false);
            RectTransform gRt = groundObj.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0f, 0f);
            gRt.anchorMax = new Vector2(1f, 0f);
            gRt.pivot = new Vector2(0.5f, 0f);
            gRt.sizeDelta = new Vector2(0f, groundFloorHeight);
            Image gImg = groundObj.GetComponent<Image>();
            gImg.color = new Color(0.42f, 0.68f, 0.30f, 1f);
            gImg.raycastTarget = false;

            GameObject topGrass = new GameObject("GrassRim", typeof(RectTransform), typeof(Image));
            topGrass.transform.SetParent(groundObj.transform, false);
            RectTransform tgRt = topGrass.GetComponent<RectTransform>();
            tgRt.anchorMin = new Vector2(0f, 1f);
            tgRt.anchorMax = new Vector2(1f, 1f);
            tgRt.pivot = new Vector2(0.5f, 1f);
            tgRt.sizeDelta = new Vector2(0f, 8f);
            Image tgImg = topGrass.GetComponent<Image>();
            tgImg.color = new Color(0.62f, 0.86f, 0.42f, 1f);
            tgImg.raycastTarget = false;

            for (int i = 0; i < 11; i++)
            {
                GameObject tuftObj = new GameObject($"FlowerTuft_{i}", typeof(RectTransform), typeof(Image));
                tuftObj.transform.SetParent(groundObj.transform, false);
                RectTransform tRt = tuftObj.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.5f);
                tRt.anchorMax = new Vector2(0f, 0.5f);
                tRt.pivot = new Vector2(0f, 0.5f);
                tRt.sizeDelta = new Vector2(36f, 24f);
                tRt.anchoredPosition = new Vector2(i * 110f, (i % 2 == 0) ? 2f : -6f);
                Image tImg = tuftObj.GetComponent<Image>();
                tImg.sprite = flowerTuftSprite;
                tImg.color = Color.white;
                tImg.raycastTarget = false;
                groundTufts.Add(tRt);
            }
        }
        else
        {
            // Sky Mode (Jetpack Joyride): Sàn mây sáng mịn ở đáy để thú đáp chạy và kích jetpack bay lên
            GameObject skyHorizon = new GameObject("SkyHorizonGlow", typeof(RectTransform), typeof(Image));
            skyHorizon.transform.SetParent(viewportRect, false);
            RectTransform shRt = skyHorizon.GetComponent<RectTransform>();
            shRt.anchorMin = new Vector2(0f, 0f);
            shRt.anchorMax = new Vector2(1f, 0f);
            shRt.pivot = new Vector2(0.5f, 0f);
            shRt.anchoredPosition = new Vector2(0f, groundFloorHeight);
            shRt.sizeDelta = new Vector2(0f, 64f);
            Image shImg = skyHorizon.GetComponent<Image>();
            shImg.color = new Color(0.84f, 0.94f, 1f, 0.55f);
            shImg.raycastTarget = false;

            GameObject cloudDeck = new GameObject("SkyCloudFloor", typeof(RectTransform), typeof(Image));
            cloudDeck.transform.SetParent(viewportRect, false);
            RectTransform cdRt = cloudDeck.GetComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0f, 0f);
            cdRt.anchorMax = new Vector2(1f, 0f);
            cdRt.pivot = new Vector2(0.5f, 0f);
            cdRt.sizeDelta = new Vector2(0f, groundFloorHeight);
            Image cdImg = cloudDeck.GetComponent<Image>();
            cdImg.color = new Color(0.84f, 0.92f, 0.98f, 1f);
            cdImg.raycastTarget = false;

            GameObject cloudRim = new GameObject("CloudDeckRim", typeof(RectTransform), typeof(Image));
            cloudRim.transform.SetParent(cloudDeck.transform, false);
            RectTransform crRt = cloudRim.GetComponent<RectTransform>();
            crRt.anchorMin = new Vector2(0f, 1f);
            crRt.anchorMax = new Vector2(1f, 1f);
            crRt.pivot = new Vector2(0.5f, 1f);
            crRt.sizeDelta = new Vector2(0f, 8f);
            Image crImg = cloudRim.GetComponent<Image>();
            crImg.color = new Color(0.98f, 0.99f, 1f, 1f);
            crImg.raycastTarget = false;

            // Cụm mây nhỏ lướt nhanh dưới sàn để tạo cảm giác tốc độ Jetpack rõ rệt
            for (int i = 0; i < 11; i++)
            {
                GameObject puffObj = new GameObject($"CloudDeckPuff_{i}", typeof(RectTransform), typeof(Image));
                puffObj.transform.SetParent(cloudDeck.transform, false);
                RectTransform pRt = puffObj.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0f, 0.5f);
                pRt.anchorMax = new Vector2(0f, 0.5f);
                pRt.pivot = new Vector2(0f, 0.5f);
                pRt.sizeDelta = new Vector2(78f, 34f);
                pRt.anchoredPosition = new Vector2(i * 110f, (i % 2 == 0) ? 10f : -2f);
                Image pImg = puffObj.GetComponent<Image>();
                pImg.sprite = cloudSprite;
                pImg.color = new Color(1f, 1f, 1f, 0.85f);
                pImg.raycastTarget = false;
                groundTufts.Add(pRt);
            }
        }

        // Bóng đổ trên mặt sàn (cả Ground Mode và sàn mây Sky Mode)
        GameObject shadowObj = new GameObject("PlayerShadow", typeof(RectTransform), typeof(Image));
        shadowObj.transform.SetParent(viewportRect, false);
        playerShadowRect = shadowObj.GetComponent<RectTransform>();
        playerShadowRect.anchorMin = Vector2.zero;
        playerShadowRect.anchorMax = Vector2.zero;
        playerShadowRect.pivot = new Vector2(0.5f, 0.5f);
        playerShadowRect.sizeDelta = new Vector2(54f, 12f);
        playerShadowRect.anchoredPosition = new Vector2(RunnerMinigameEngine.PlayerX + RunnerMinigameEngine.PlayerSize * 0.5f, groundFloorHeight - 3f);
        playerShadowImg = shadowObj.GetComponent<Image>();
        playerShadowImg.sprite = RhythmProceduralSprites.PearlOrb;
        playerShadowImg.color = mode == RunnerEnvironmentMode.Sky
            ? new Color(0.24f, 0.42f, 0.62f, 0.28f)
            : new Color(0.14f, 0.24f, 0.14f, 0.30f);
        playerShadowImg.raycastTarget = false;

        BuildPlayerToken(viewportRect, mode);

        // Chớp đỏ nhẹ khi va chạm mất tim
        GameObject flashObj = new GameObject("HitFlash", typeof(RectTransform), typeof(Image));
        flashObj.transform.SetParent(viewportRect, false);
        EconomyHUD.Stretch(flashObj.GetComponent<RectTransform>());
        hitFlashImg = flashObj.GetComponent<Image>();
        hitFlashImg.color = new Color(0.92f, 0.24f, 0.24f, 0f);
        hitFlashImg.raycastTarget = false;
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

        Image bgImg = tokenObj.GetComponent<Image>();
        bgImg.sprite = RhythmProceduralSprites.PearlOrb;
        bgImg.color = new Color(1f, 0.97f, 0.90f, 1f);
        bgImg.raycastTarget = false;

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

        GameObject avtObj = new GameObject("CreatureAvatar", typeof(RectTransform), typeof(Image));
        avtObj.transform.SetParent(tokenObj.transform, false);
        RectTransform avtRt = avtObj.GetComponent<RectTransform>();
        avtRt.anchorMin = new Vector2(0.08f, 0.08f);
        avtRt.anchorMax = new Vector2(0.92f, 0.92f);
        avtRt.sizeDelta = Vector2.zero;
        Image avtImg = avtObj.GetComponent<Image>();
        avtImg.preserveAspect = true;
        avtImg.sprite = ResolveCreatureSprite();
        avtImg.raycastTarget = false;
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
            ? "Hold to jetpack up — weave past zappers & dodge ! darts!"
            : "Jump over ground hazards — stay low under overhead clouds!";
        actionHintText = LumiWorldUITheme.CreateLabel(
            parent, "HintText", hint, 16.5f, new Color(0.34f, 0.22f, 0.12f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        if (fontAsset != null) actionHintText.font = fontAsset;
        PlaceBottom(actionHintText.rectTransform, false, 244f, 26f, 470f, 36f);

        Button jumpBtn = LumiWorldUITheme.CreateVectorPillButton(
            parent,
            "JumpActionButton",
            mode == RunnerEnvironmentMode.Sky ? "JETPACK!" : "JUMP!",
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

    #region Cute Procedural 2D Sprites (Runner & Jetpack)

    private static void EnsureRunnerSprites()
    {
        cloudSprite ??= CreateCloudSprite(128, 56);
        rockSprite ??= CreateMossyRockSprite(64, 64);
        bushSprite ??= CreateFlowerBushSprite(64, 64);
        logSprite ??= CreateMossyLogSprite(80, 48);
        stormCloudSprite ??= CreateStormCloudSprite(96, 72);
        branchSprite ??= CreateBranchSprite(72, 88);
        flowerTuftSprite ??= CreateFlowerTuftSprite(48, 32);
        zapperBeamSprite ??= CreateZapperBeamSprite(128, 36);
        skyMissileSprite ??= CreateSkyMissileSprite(96, 40);
    }

    private static Sprite GetObstacleSprite(RunnerObstacleKind kind) => kind switch
    {
        RunnerObstacleKind.Rock => rockSprite,
        RunnerObstacleKind.ThornBush => bushSprite,
        RunnerObstacleKind.FallenLog => logSprite,
        RunnerObstacleKind.StormCloud => stormCloudSprite,
        RunnerObstacleKind.HighBranch => branchSprite,
        RunnerObstacleKind.ZapperBeam => zapperBeamSprite,
        RunnerObstacleKind.SkyMissile => skyMissileSprite,
        _ => rockSprite
    };

    private static Sprite CreateZapperBeamSprite(int w, int h)
    {
        // Thanh tia sét năng lượng kiểu Jetpack Joyride (2 đầu chốt đồng-vàng + lõi điện rực sáng)
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color capOuter = new Color(0.36f, 0.22f, 0.12f, 1f);
        Color capInner = new Color(0.84f, 0.62f, 0.24f, 1f);
        Color capCore = new Color(1f, 0.94f, 0.68f, 1f);
        Color arcGlow = new Color(1f, 0.56f, 0.12f, 1f);
        Color arcCore = new Color(1f, 0.96f, 0.72f, 1f);

        float cy = h * 0.5f;
        float capR = h * 0.44f;
        float leftCapX = capR + 2f;
        float rightCapX = w - capR - 2f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;

                // Phần tia sét nối giữa 2 đầu chốt
                if (x >= leftCapX && x <= rightCapX)
                {
                    float wave = Mathf.Sin((x - leftCapX) * 0.26f) * (h * 0.14f);
                    float dist = Mathf.Abs(y - (cy + wave));
                    if (dist < h * 0.34f)
                    {
                        float t = 1f - dist / (h * 0.34f);
                        c = Color.Lerp(arcGlow, arcCore, Mathf.Pow(t, 1.5f));
                        c.a = Mathf.Clamp01(t * 1.6f);
                    }
                }

                // 2 đầu chốt tròn (trái & phải)
                float dL = Vector2.Distance(new Vector2(x, y), new Vector2(leftCapX, cy));
                float dR = Vector2.Distance(new Vector2(x, y), new Vector2(rightCapX, cy));
                float dCap = Mathf.Min(dL, dR);
                if (dCap <= capR)
                {
                    float aa = Mathf.Clamp01(capR - dCap + 0.8f);
                    Color capC = dCap > capR * 0.76f ? capOuter : (dCap > capR * 0.38f ? capInner : capCore);
                    capC.a = aa;
                    c = capC;
                }

                pixels[y * w + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateSkyMissileSprite(int w, int h)
    {
        // Mũi tên bão đỏ-vàng hướng sang trái với vệt gió phát sáng phía đuôi
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color bodyRed = new Color(0.88f, 0.22f, 0.18f, 1f);
        Color bodyRim = new Color(0.46f, 0.10f, 0.08f, 1f);
        Color noseGold = new Color(1f, 0.88f, 0.34f, 1f);
        Color trailGlow = new Color(1f, 0.68f, 0.22f, 1f);

        float cy = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                float nx = (float)x / w;
                float dy = Mathf.Abs(y - cy) / (h * 0.5f);

                // Đầu mũi nhọn hướng sang trái (nx: 0.05..0.28)
                if (nx >= 0.04f && nx < 0.30f)
                {
                    float maxDy = Mathf.Lerp(0.05f, 0.52f, (nx - 0.04f) / 0.26f);
                    if (dy <= maxDy)
                    {
                        c = dy > maxDy - 0.12f ? bodyRim : (nx < 0.18f ? noseGold : bodyRed);
                    }
                }
                // Thân tên lửa (nx: 0.30..0.68)
                else if (nx >= 0.30f && nx <= 0.68f)
                {
                    float finBoost = nx > 0.52f ? (nx - 0.52f) * 2.2f : 0f;
                    float maxDy = Mathf.Min(0.88f, 0.52f + finBoost);
                    if (dy <= maxDy)
                    {
                        bool stripe = nx > 0.38f && nx < 0.46f;
                        c = dy > maxDy - 0.11f ? bodyRim : (stripe ? noseGold : bodyRed);
                    }
                }
                // Luồng lửa đẩy phía sau đuôi (nx: 0.68..0.98)
                else if (nx > 0.68f && nx <= 0.98f)
                {
                    float t = (nx - 0.68f) / 0.30f;
                    float maxDy = Mathf.Lerp(0.42f, 0.04f, t);
                    if (dy <= maxDy)
                    {
                        c = Color.Lerp(noseGold, trailGlow, t);
                        c.a = Mathf.Clamp01((1f - t) * (1f - dy / Mathf.Max(0.05f, maxDy)) * 1.8f);
                    }
                }

                pixels[y * w + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateCloudSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Vector3[] puffs =
        {
            new Vector3(w * 0.28f, h * 0.42f, h * 0.30f),
            new Vector3(w * 0.48f, h * 0.56f, h * 0.38f),
            new Vector3(w * 0.68f, h * 0.44f, h * 0.30f),
            new Vector3(w * 0.50f, h * 0.34f, h * 0.28f)
        };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float maxA = 0f;
                for (int i = 0; i < puffs.Length; i++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(puffs[i].x, puffs[i].y));
                    maxA = Mathf.Max(maxA, Mathf.Clamp01(puffs[i].z - d + 1f));
                }
                if (y < h * 0.20f) maxA = 0f;
                pixels[y * w + x] = new Color(1f, 1f, 1f, maxA);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateMossyRockSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color body = new Color(0.62f, 0.58f, 0.53f, 1f);
        Color hi = new Color(0.80f, 0.77f, 0.71f, 1f);
        Color moss = new Color(0.36f, 0.70f, 0.34f, 1f);
        Color dark = new Color(0.38f, 0.34f, 0.31f, 1f);
        Color rim = new Color(0.25f, 0.21f, 0.19f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - w * 0.5f) / (w * 0.45f);
                float ny = (float)y / (h * 0.74f);
                float d = nx * nx + ny * ny;
                Color c = Color.clear;
                if (d <= 1f)
                {
                    float a = Mathf.Clamp01((1f - d) * 7f);
                    c = d > 0.85f ? rim : (ny > 0.62f ? moss : (ny > 0.42f ? hi : (ny < 0.18f ? dark : body)));
                    c.a = a;
                }
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateFlowerBushSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color leafDark = new Color(0.18f, 0.46f, 0.22f, 1f);
        Color leafLight = new Color(0.34f, 0.68f, 0.32f, 1f);
        Color flower = new Color(1f, 0.50f, 0.62f, 1f);
        Color flowerCenter = new Color(1f, 0.90f, 0.36f, 1f);

        Vector3[] tufts =
        {
            new Vector3(w * 0.26f, h * 0.26f, w * 0.24f),
            new Vector3(w * 0.50f, h * 0.48f, w * 0.31f),
            new Vector3(w * 0.74f, h * 0.26f, w * 0.24f)
        };
        Vector2[] blooms = { new Vector2(w * 0.33f, h * 0.36f), new Vector2(w * 0.53f, h * 0.56f), new Vector2(w * 0.67f, h * 0.30f) };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float maxA = 0f;
                for (int i = 0; i < tufts.Length; i++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(tufts[i].x, tufts[i].y));
                    maxA = Mathf.Max(maxA, Mathf.Clamp01(tufts[i].z - d + 1f));
                }
                Color c = Color.clear;
                if (maxA > 0f)
                {
                    c = y > h * 0.42f ? leafLight : leafDark;
                    for (int b = 0; b < blooms.Length; b++)
                    {
                        float bd = Vector2.Distance(new Vector2(x, y), blooms[b]);
                        if (bd < 2.1f) c = flowerCenter;
                        else if (bd < 5.0f) c = flower;
                    }
                    c.a = maxA;
                }
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateMossyLogSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color bark = new Color(0.52f, 0.32f, 0.17f, 1f);
        Color barkDark = new Color(0.34f, 0.19f, 0.09f, 1f);
        Color barkHi = new Color(0.68f, 0.46f, 0.25f, 1f);
        Color cut = new Color(0.90f, 0.74f, 0.50f, 1f);
        Color cutRing = new Color(0.70f, 0.50f, 0.28f, 1f);
        Color sprout = new Color(0.36f, 0.74f, 0.34f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                if (x >= 3 && x <= w - 3 && y <= h * 0.78f)
                {
                    c = y > h * 0.56f ? barkHi : (y < h * 0.18f ? barkDark : bark);
                    float cutDist = Vector2.Distance(new Vector2(x, y), new Vector2(w - 14f, h * 0.39f));
                    if (cutDist < h * 0.34f)
                    {
                        c = (cutDist > h * 0.14f && cutDist < h * 0.20f) ? cutRing : cut;
                    }
                }
                if (Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.36f, h * 0.82f)) < 7f)
                {
                    c = sprout;
                }
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateFlowerTuftSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color blade = new Color(0.28f, 0.54f, 0.22f, 1f);
        Color petal = new Color(1f, 0.94f, 0.55f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                if (y >= 4 && y <= h * 0.55f && ((x >= 10 && x <= 14) || (x >= 22 && x <= 26) || (x >= 34 && x <= 38)))
                {
                    c = blade;
                }
                if (Vector2.Distance(new Vector2(x, y), new Vector2(12f, 20f)) < 4f ||
                    Vector2.Distance(new Vector2(x, y), new Vector2(36f, 18f)) < 3.5f)
                {
                    c = petal;
                }
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateStormCloudSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color darkCloud = new Color(0.32f, 0.38f, 0.50f, 1f);
        Color topCloud = new Color(0.52f, 0.58f, 0.72f, 1f);
        Vector3[] puffs =
        {
            new Vector3(w * 0.28f, h * 0.48f, h * 0.28f),
            new Vector3(w * 0.50f, h * 0.60f, h * 0.34f),
            new Vector3(w * 0.72f, h * 0.48f, h * 0.28f)
        };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float maxA = 0f;
                for (int i = 0; i < puffs.Length; i++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(puffs[i].x, puffs[i].y));
                    maxA = Mathf.Max(maxA, Mathf.Clamp01(puffs[i].z - d + 1f));
                }
                Color c = y > h * 0.55f ? topCloud : darkCloud;
                c.a = maxA;
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateBranchSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] pixels = new Color[w * h];
        Color wood = new Color(0.46f, 0.28f, 0.15f, 1f);
        Color leaf = new Color(0.28f, 0.60f, 0.28f, 1f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                if (x >= w * 0.38f && x <= w * 0.62f && y >= h * 0.25f)
                {
                    c = wood;
                }
                if (Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.30f)) < w * 0.34f)
                {
                    c = leaf;
                }
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    #endregion
}
