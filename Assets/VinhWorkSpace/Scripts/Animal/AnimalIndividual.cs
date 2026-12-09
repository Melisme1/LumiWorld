using System;
using LumiWorld.Acs;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Quản lý phần thể xác & biểu hiện 3D của từng cá thể thú đặt trên thế giới:
/// - Cấp sao (1★–5★) đọc một nguồn duy nhất từ HabitatPlacementIdentity.QualityRank (Rank I–V).
/// - Độ hiếm (Common / Epic / Legend) đọc từ CardData.rarity trên thẻ bài.
/// - Tính cách (Trait), tốc độ di chuyển (AnimalMovementAI) và hào quang 3D (AnimalVisualEnhancer).
/// </summary>
[DisallowMultipleComponent]
public class AnimalIndividual : MonoBehaviour
{
    [Header("1. Dữ liệu loài (Species Blueprint)")]
    [SerializeField] private AnimalSpeciesData speciesData;

    [Header("2. Dữ liệu cá thể (Individual Stats)")]
    [SerializeField] private string uniqueID;
    [SerializeField] private string individualName;
    [SerializeField] private AnimalTrait trait = AnimalTrait.Friendly;
    [SerializeField] private float actualWalkSpeed;

    private HabitatPlacementIdentity placementIdentity;
    private bool isInitialized;

    public AnimalSpeciesData SpeciesData => speciesData;
    public string UniqueID => uniqueID;
    public string IndividualName => individualName;
    public AnimalTrait Trait => trait;

    public int StarLevel
    {
        get
        {
            var identity = ResolvePlacementIdentity();
            return identity != null ? Mathf.Clamp((int)identity.QualityRank, 1, 5) : 1;
        }
    }

    private void Awake()
    {
        if (!isInitialized && speciesData != null)
        {
            Initialize(speciesData);
        }
    }

    private void Start()
    {
        if (ResolvePlacementIdentity() != null)
        {
            SyncQualityRank();
        }
    }

    /// <summary>
    /// Khởi tạo thông số cá thể (Trait, tên hiển thị, tốc độ và hào quang 3D) khi đặt xuống map.
    /// Tham số tileObj / forcedStar giữ nguyên chữ ký tương thích với caller cũ; cấp sao luôn lấy từ QualityRank.
    /// </summary>
    public void Initialize(AnimalSpeciesData data, GameObject tileObj = null, int forcedStar = 0, AnimalTrait? forcedTrait = null)
    {
        if (data == null) return;
        speciesData = data;
        isInitialized = true;

        if (string.IsNullOrEmpty(uniqueID))
        {
            uniqueID = Guid.NewGuid().ToString().Substring(0, 6).ToUpper();
        }

        if (forcedTrait.HasValue)
        {
            trait = forcedTrait.Value;
        }
        else if (speciesData.traitPool != null && speciesData.traitPool.Count > 0)
        {
            trait = speciesData.traitPool[Random.Range(0, speciesData.traitPool.Count)];
        }

        float speedFactor = trait switch
        {
            AnimalTrait.Energetic => 1.25f,
            AnimalTrait.Lazy => 0.80f,
            _ => 1.0f
        };
        actualWalkSpeed = speciesData.baseWalkSpeed * speedFactor;

        UpdateDisplayIdentity();
        ApplyToMovementAI();
        ApplyToVisualEnhancer();
    }

    public void RestoreSavedState(AnimalSpeciesData data, GameObject tileObj, string savedId,
        string savedName, int savedStar, AnimalTrait? savedTrait)
    {
        if (!string.IsNullOrEmpty(savedId)) uniqueID = savedId;
        Initialize(data, tileObj, savedStar, savedTrait);
        if (!string.IsNullOrEmpty(savedName)) individualName = savedName;
    }

    /// <summary>
    /// Cập nhật tên hiển thị và hào quang 3D khi QualityRank trên HabitatPlacementIdentity thay đổi.
    /// </summary>
    public void SyncQualityRank()
    {
        if (speciesData != null)
        {
            UpdateDisplayIdentity();
        }

        if (Application.isPlaying)
        {
            ApplyToVisualEnhancer();
        }
    }

    private HabitatPlacementIdentity ResolvePlacementIdentity()
    {
        if (placementIdentity == null)
        {
            placementIdentity = GetComponentInParent<HabitatPlacementIdentity>();
        }
        return placementIdentity;
    }

    private void UpdateDisplayIdentity()
    {
        int stars = StarLevel;
        string starIcons = new string('★', stars);
        string rarityLabel = GetCardRarityLabel();
        string traitTitle = GetTraitName(trait);
        string speciesTitle = speciesData != null
            ? CardShop.TranslateToEnglish(speciesData.speciesName, speciesData.speciesID)
            : "Creature";

        individualName = $"[{starIcons} {rarityLabel}] {speciesTitle} ({traitTitle}) #{uniqueID}";
        gameObject.name = $"{speciesTitle}_{stars}Star_{uniqueID}";
    }

    private string GetCardRarityLabel()
    {
        var placedCard = GetComponentInParent<PlacedCard>();
        if (placedCard != null && placedCard.cardData != null)
        {
            return placedCard.cardData.rarity.ToString();
        }
        return $"Rank {StarLevel}";
    }

    private void ApplyToMovementAI()
    {
        AnimalMovementAI moveAI = GetComponent<AnimalMovementAI>();
        if (moveAI == null)
        {
            var rends = GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int ri = 1; ri < rends.Length; ri++) b.Encapsulate(rends[ri].bounds);
                float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxD > 0.85f) transform.localScale *= (0.65f / maxD);
            }
            moveAI = gameObject.AddComponent<AnimalMovementAI>();
            if (GetComponent<FarmAnimalAI>() == null) gameObject.AddComponent<FarmAnimalAI>();
        }

        moveAI.SetSpeeds(actualWalkSpeed, actualWalkSpeed * 1.8f);
        if (speciesData != null)
        {
            moveAI.SetLocomotion(speciesData.locomotionType, speciesData.flightAltitude);
            moveAI.SetYOffset(speciesData.yOffset);
        }
    }

    private void ApplyToVisualEnhancer()
    {
        AnimalVisualEnhancer visual = GetComponent<AnimalVisualEnhancer>();
        if (visual == null)
        {
            visual = gameObject.AddComponent<AnimalVisualEnhancer>();
        }
        int stars = StarLevel;
        visual.ApplyRankVisuals(stars, GetStarColor(stars));
    }

    public static string GetTraitName(AnimalTrait t) => t switch
    {
        AnimalTrait.Energetic => "Energetic",
        AnimalTrait.Lazy => "Lazy",
        AnimalTrait.ResourceHoarder => "Resource Hoarder",
        AnimalTrait.NatureLover => "Nature Lover",
        AnimalTrait.Friendly => "Friendly",
        AnimalTrait.LuckyStar => "Lucky Star",
        _ => "Normal"
    };

    public static Color GetStarColor(int stars) => stars switch
    {
        1 => new Color(1.8f, 1.8f, 1.8f, 1.0f), // 1★: Silver Pearl
        2 => new Color(0.8f, 2.3f, 1.1f, 1.0f), // 2★: Emerald
        3 => new Color(0.7f, 1.7f, 2.8f, 1.0f), // 3★: Sapphire Azure
        4 => new Color(2.4f, 0.9f, 2.7f, 1.0f), // 4★: Amethyst
        5 => new Color(3.0f, 2.2f, 0.5f, 1.0f), // 5★: Solar Gold
        _ => Color.white
    };

    private void OnMouseDown()
    {
        if (EconomyHUD.IsWindowOpen) return;
        if (CreatureCareUI.Instance != null)
        {
            CreatureCareUI.Instance.OpenForCreature(this, ResolvePlacementIdentity());
        }
    }
}
