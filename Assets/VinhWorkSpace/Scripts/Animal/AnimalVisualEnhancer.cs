using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;

/// <summary>Creature-only lighting and optional presentation effects.</summary>
[DisallowMultipleComponent]
public class AnimalVisualEnhancer : MonoBehaviour
{
    [Header("Chấm ngọc bồng bềnh trên đầu (Overhead Crest)")]
    [Tooltip("Bật chấm ngọc phát quang lơ lửng trên đỉnh đầu con thú để dễ dàng định vị từ trên cao")]
    [SerializeField] private bool enableOverheadCrest = false;

    [Tooltip("Bật icon avatar nổi lơ lửng trên đầu các Hybrid bậc Epic/Legend (mặc định tắt để tránh che rối màn hình)")]
    [SerializeField] private bool enableHybridPortraitBadge = false;

    [Tooltip("Độ cao nâng thêm phía trên đỉnh đầu/sừng con thú (mét). Tự động cộng dồn với chiều cao thực tế của model.")]
    [SerializeField] private float crestHeightOffset = 0.35f;

    [Tooltip("Kích thước chấm ngọc")]
    [Range(0.04f, 0.25f)]
    [SerializeField] private float crestScale = 0.10f;

    [Tooltip("Màu phát sáng của chấm ngọc (HDR Solar Gold rực rỡ)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color crestColor = new Color(2.5f, 2.1f, 1.0f, 1.0f);

    [Tooltip("Tốc độ bồng bềnh nhấp nhô")]
    [SerializeField] private float crestBobSpeed = 2.8f;

    [Tooltip("Biên độ bồng bềnh (mét)")]
    [SerializeField] private float crestBobAmplitude = 0.04f;

    [Header("Viền sáng tôn dáng (Glow Rim Silhouette)")]
    [Tooltip("Bật viền sáng quanh lưng, sừng và bờ vai giúp thú nổi bật rõ rệt qua tán lá")]
    [SerializeField] private bool enableRimGlow = false;

    [Tooltip("Màu viền sáng (Nên chọn màu vàng nắng ấm hoặc trắng ngà)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color rimColor = new Color(1.8f, 1.4f, 0.7f, 1.0f); // HDR Golden

    [Tooltip("Độ sắc nét của viền")]
    [Range(1.0f, 5.0f)]
    [SerializeField] private float rimPower = 2.2f;

    [Tooltip("Cường độ sáng của viền")]
    [Range(0.5f, 4.0f)]
    [SerializeField] private float rimIntensity = 2.5f;

    private const uint CreatureFillLayer = 1u << 1;

    // Đối tượng sinh ra tại Runtime
    private Transform hybridBadge;
    private GameObject crestObj;
    private Material crestMaterialInstance;
    private float detectedModelHeight = 0.65f;

    private Material rimMaterialInstance;
    private readonly List<Renderer> affectedRenderers = new List<Renderer>();
    private void Awake()
    {
        // Bỏ qua nếu là đối tượng bóng mờ xem trước (Ghost Preview)
        if (gameObject.name.Contains("Ghost") || gameObject.name.Contains("Preview"))
        {
            return;
        }

        // Keep the scene light and add the creature-exclusive fill layer.
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                renderer.renderingLayerMask |= CreatureFillLayer;

        // Kích hoạt Viền sáng Rim Glow (Additive Material trên Slot 2)
        if (enableRimGlow)
        {
            ApplyRimGlowOverlay();
        }
    }

    private void Start()
    {
        // Tự động tính chiều cao thực tế của đỉnh đầu/sừng con thú
        detectedModelHeight = ComputeModelTopHeight();

        // Tạo chấm ngọc bồng bềnh trên đầu (tắt avatar nổi trên đầu Epic/Legend theo mặc định)
        if (!(enableHybridPortraitBadge && TryCreateHybridBadge()) && enableOverheadCrest)
        {
            SetupOverheadCrest();
        }
    }

    // Trạng thái tương tác với Placement Guide (Khi người chơi cầm thẻ Thú)
    private bool isGreetingHighlighted = false;
    private float excitementTimer = 0f;
    private Vector3 originalLocalScale = Vector3.one;
    private bool capturedOriginalScale = false;

    private void LateUpdate()
    {
        if (hybridBadge != null && Camera.main is Camera camera)
            hybridBadge.rotation = camera.transform.rotation;

        if (enableOverheadCrest && crestObj != null)
        {
            AnimateOverheadCrest();
        }

        // Hiệu ứng nhảy nhót vui vẻ khi người chơi hover trúng ô nhà của con thú
        if (excitementTimer > 0f)
        {
            excitementTimer -= Time.deltaTime;
            float bounceProgress = 1f - Mathf.Clamp01(excitementTimer / 0.45f);
            float squash = Mathf.Sin(bounceProgress * Mathf.PI) * 0.18f;
            transform.localScale = new Vector3(
                originalLocalScale.x * (1f - squash * 0.4f),
                originalLocalScale.y * (1f + squash),
                originalLocalScale.z * (1f - squash * 0.4f)
            );
            if (excitementTimer <= 0f)
            {
                transform.localScale = originalLocalScale;
            }
        }
    }

    #region 1. Overhead Crest (Chấm ngọc bồng bềnh trên đầu)

    private float ComputeModelTopHeight()
    {
        Renderer[] rends = GetComponentsInChildren<Renderer>(false);
        float maxY = 0.55f;
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            if (crestObj != null && r.transform.IsChildOf(crestObj.transform)) continue;

            float localTop = transform.InverseTransformPoint(r.bounds.max).y;
            if (localTop > maxY)
            {
                maxY = localTop;
            }
        }
        return maxY;
    }

    private bool TryCreateHybridBadge()
    {
        var placed = GetComponentInParent<PlacedCard>();
        var card = placed != null ? placed.cardData : null;
        var species = GetComponent<AnimalIndividual>()?.SpeciesData ?? card?.animalSpeciesData;
        if (card == null || species == null ||
            !HybridPassiveCatalog.LoadOrDefault().TryFind(species.speciesID, out var definition) ||
            (definition.rarity != CardRarity.Epic && definition.rarity != CardRarity.Legend))
            return false;

        Sprite icon = LumiWorldUITheme.CreaturePortrait(definition.displayName) ?? card.cardImage;
        if (icon == null) return false;

        var badge = new GameObject("HybridPortraitBadge", typeof(SpriteRenderer));
        badge.layer = gameObject.layer;
        hybridBadge = badge.transform;
        hybridBadge.SetParent(transform, false);
        hybridBadge.localPosition = Vector3.up * (detectedModelHeight + crestHeightOffset);
        hybridBadge.localScale = Vector3.one * (0.38f / Mathf.Max(icon.bounds.size.x, icon.bounds.size.y));
        badge.GetComponent<SpriteRenderer>().sprite = icon;
        return true;
    }

    private void SetupOverheadCrest()
    {
        // Tạo hình cầu ngọc nhỏ (tinh thể phát quang)
        crestObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        crestObj.name = "Runtime_OverheadCrest";
        crestObj.transform.SetParent(transform, false);

        // Hủy bỏ Collider để không ảnh hưởng raycast/physics
        Collider col = crestObj.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        // Tạo hình thoi/giọt ngọc thuôn nhẹ theo chiều dọc
        crestObj.transform.localScale = new Vector3(crestScale * 0.85f, crestScale * 1.25f, crestScale * 0.85f);
        crestObj.transform.localPosition = new Vector3(0f, detectedModelHeight + crestHeightOffset, 0f);

        // Tạo Material phát sáng Unlit HDR (sáng rực rỡ với Bloom của game)
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");
        if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
        if (unlitShader == null) unlitShader = Shader.Find("Universal Render Pipeline/Lit");

        if (unlitShader == null)
        {
            Destroy(crestObj);
            crestObj = null;
            return;
        }

        crestMaterialInstance = new Material(unlitShader);
        crestMaterialInstance.name = "Runtime_Crest_Material";
        if (crestMaterialInstance.HasProperty("_BaseColor"))
        {
            crestMaterialInstance.SetColor("_BaseColor", crestColor);
        }
        if (crestMaterialInstance.HasProperty("_Color"))
        {
            crestMaterialInstance.SetColor("_Color", crestColor);
        }

        Renderer crestRend = crestObj.GetComponent<Renderer>();
        if (crestRend != null)
        {
            crestRend.sharedMaterial = crestMaterialInstance;
            crestRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            crestRend.receiveShadows = false;
            crestRend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            crestRend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }

    private void AnimateOverheadCrest()
    {
        if (crestObj == null) return;

        // Hiệu ứng nhấp nhô bồng bềnh theo nhịp thở (Sine Wave)
        float currentBobSpeed = isGreetingHighlighted ? crestBobSpeed * 1.8f : crestBobSpeed;
        float currentBobAmp = isGreetingHighlighted ? crestBobAmplitude * 1.6f : crestBobAmplitude;
        float bob = Mathf.Sin(Time.time * currentBobSpeed) * currentBobAmp;
        crestObj.transform.localPosition = new Vector3(0f, detectedModelHeight + crestHeightOffset + bob, 0f);

        // Xoay quanh trục Y (Xoay nhanh hơn khi đang được gọi tên chào mừng)
        float rotSpeed = isGreetingHighlighted ? 120f : 50f;
        crestObj.transform.Rotate(Vector3.up, rotSpeed * Time.deltaTime, Space.Self);

        // Nhấp nháy ánh hào quang khi chào mừng người chơi cầm thẻ
        if (isGreetingHighlighted && crestMaterialInstance != null)
        {
            float pulse = 2.4f + 0.8f * Mathf.Sin(Time.time * 6f);
            Color highlightC = crestColor * pulse;
            highlightC.a = 1.0f;
            if (crestMaterialInstance.HasProperty("_BaseColor")) crestMaterialInstance.SetColor("_BaseColor", highlightC);
            if (crestMaterialInstance.HasProperty("_Color")) crestMaterialInstance.SetColor("_Color", highlightC);
        }
    }

    /// <summary>
    /// Bật/Tắt hiệu ứng chào mừng khi người chơi cầm thẻ Thú (Creature Placement Guide):
    /// Chấm ngọc trên đầu và viền sáng phát quang rực rỡ hơn (x2.5), nhấp nháy để người chơi nhận ra ngay.
    /// </summary>
    public void SetGreetingHighlight(bool active)
    {
        isGreetingHighlighted = active;
        if (!active)
        {
            if (crestMaterialInstance != null)
            {
                if (crestMaterialInstance.HasProperty("_BaseColor")) crestMaterialInstance.SetColor("_BaseColor", crestColor);
                if (crestMaterialInstance.HasProperty("_Color")) crestMaterialInstance.SetColor("_Color", crestColor);
            }
            if (rimMaterialInstance != null)
            {
                rimMaterialInstance.SetFloat("_RimIntensity", rimIntensity);
            }
            if (capturedOriginalScale)
            {
                transform.localScale = originalLocalScale;
                excitementTimer = 0f;
            }
        }
        else
        {
            if (rimMaterialInstance != null)
            {
                rimMaterialInstance.SetFloat("_RimIntensity", rimIntensity * 2.2f);
            }
        }
    }

    /// <summary>
    /// Thú nhún nhảy phấn khích khi người chơi rê chuột trúng vào ô lãnh địa của nó
    /// </summary>
    public void TriggerExtraExcitement()
    {
        if (!capturedOriginalScale)
        {
            originalLocalScale = transform.localScale;
            capturedOriginalScale = true;
        }
        excitementTimer = 0.45f;
    }

    /// <summary>
    /// Đồng bộ hiệu ứng màu sắc của Chấm ngọc trên đầu và Viền sáng theo Cấp sao (1★ - 5★)
    /// </summary>
    public void ApplyRankVisuals(int starLevel, Color rankColor)
    {
        this.crestColor = rankColor;

        // Cấp sao càng cao, kích thước chấm ngọc càng lớn và uy nghi
        float baseScale = starLevel switch
        {
            1 => 0.08f,
            2 => 0.09f,
            3 => 0.10f,
            4 => 0.12f,
            5 => 0.14f,
            _ => 0.10f
        };
        this.crestScale = baseScale;

        if (crestObj != null)
        {
            crestObj.transform.localScale = new Vector3(crestScale * 0.85f, crestScale * 1.25f, crestScale * 0.85f);
        }

        if (crestMaterialInstance != null)
        {
            if (crestMaterialInstance.HasProperty("_BaseColor"))
            {
                crestMaterialInstance.SetColor("_BaseColor", rankColor);
            }
            if (crestMaterialInstance.HasProperty("_Color"))
            {
                crestMaterialInstance.SetColor("_Color", rankColor);
            }
        }

        // Tinh chỉnh viền sáng Rim Glow để tôn thêm vẻ đẹp theo cấp sao
        if (rimMaterialInstance != null)
        {
            Color tintedRim = Color.Lerp(rimColor, rankColor, 0.40f);
            rimMaterialInstance.SetColor("_RimColor", tintedRim);
            if (starLevel >= 4)
            {
                rimMaterialInstance.SetFloat("_RimIntensity", rimIntensity * 1.35f);
            }
        }
    }

    #endregion

    #region 3. Rim Glow Overlay Implementation

    private void ApplyRimGlowOverlay()
    {
        Shader rimShader = Shader.Find("Custom/AnimalRimGlow");
        if (rimShader == null)
        {
            Debug.LogWarning("[AnimalVisualEnhancer] Không tìm thấy Shader Custom/AnimalRimGlow!");
            return;
        }

        rimMaterialInstance = new Material(rimShader);
        rimMaterialInstance.name = "Runtime_AnimalRimGlow_Instance";
        rimMaterialInstance.SetColor("_RimColor", rimColor);
        rimMaterialInstance.SetFloat("_RimPower", rimPower);
        rimMaterialInstance.SetFloat("_RimIntensity", rimIntensity);

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (crestObj != null && r.transform.IsChildOf(crestObj.transform)) continue;

            // Thêm material Rim vào slot bổ sung lúc runtime (Không lưu vào asset gốc)
            Material[] origMats = r.materials;
            Material[] newMats = new Material[origMats.Length + 1];
            for (int i = 0; i < origMats.Length; i++)
            {
                newMats[i] = origMats[i];
            }
            newMats[origMats.Length] = rimMaterialInstance;
            r.materials = newMats;

            affectedRenderers.Add(r);
        }
    }

    #endregion

    private void OnDestroy()
    {
        if (hybridBadge != null)
        {
            Destroy(hybridBadge.gameObject);
        }
        if (crestObj != null)
        {
            Destroy(crestObj);
        }
        if (crestMaterialInstance != null)
        {
            Destroy(crestMaterialInstance);
        }

        if (rimMaterialInstance != null)
        {
            Destroy(rimMaterialInstance);
        }
    }

}
