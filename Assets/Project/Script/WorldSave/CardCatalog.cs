using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mọi CardData của game, tra theo cardID lúc nạp save. Tạo bằng Tools > LumiWorld > Xây danh mục save.
/// </summary>
public class CardCatalog : ScriptableObject
{
    [SerializeField] private List<CardData> cards = new List<CardData>();

    private Dictionary<string, CardData> byId;

    public void SetCards(List<CardData> list)
    {
        cards = list;
        byId = null;
    }

    public IReadOnlyList<CardData> All => cards;

    public CardData Find(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return null;

        if (string.Equals(cardId, "creature_lotusswan", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(cardId, "lotusswan", System.StringComparison.OrdinalIgnoreCase))
        {
            cardId = "creature_lotelle";
        }

        // Thẻ Guardian tạo lúc chạy, không nằm trong danh mục: trả đúng thẻ thật thay vì thẻ Creature tạm
        if (cardId.StartsWith("guardian.", System.StringComparison.OrdinalIgnoreCase))
            return LumiWorld.Guardians.IslandGuardianManager.ResolveGuardianCard(cardId);

        CardData card = FindIndexed(cardId);
        if (card != null)
        {
            BreedingManager.SanitizeNonHybridCardIfCorrupted(card);
            if (BreedingManager.IsKnownHybridCard(card) || card.cardType == CardType.Creature)
            {
                BreedingManager.EnsureCardFullyConfigured(card);
            }
            return card;
        }

        if (cardId.IndexOf("petaluff", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            CardData petaluff = Resources.Load<CardData>("Cards/Caterpillar");
            if (petaluff != null)
            {
                petaluff.cardName = "Petaluff";
                BreedingManager.EnsureCardFullyConfigured(petaluff);
                byId[cardId] = petaluff;
                return petaluff;
            }
        }

        // Danh mục chung trong Resources luôn có trong bản build. Thẻ thêm sau lần xây danh mục save gần nhất
        // (vd. Breeding_Tower) vẫn tìm được ở đây thay vì rơi xuống thẻ tạm không có prefab.
        CardCatalog shared = Resources.Load<CardCatalog>("CardCatalog");
        if (shared != null && shared != this)
        {
            CardData fromShared = shared.FindIndexed(cardId);
            if (fromShared != null)
            {
                if (fromShared.prefabToPlace == null && BreedingManager.IsKnownHybridCard(fromShared))
                {
                    BreedingManager.EnsureCardFullyConfigured(fromShared);
                }
                byId[cardId] = fromShared;
                return fromShared;
            }
        }
        // Fallback for hybrid creatures or any cards loaded in Resources/Cards
        CardData hybrid = Resources.Load<CardData>($"Cards/{cardId}")
                       ?? BreedingManager.ResolveCardSafe(cardId, cardId);
        if (hybrid != null)
        {
            BreedingManager.EnsureCardFullyConfigured(hybrid);
            byId[cardId] = hybrid;
            return hybrid;
        }

        return null;
    }

    /// <summary>Looks up only cards already in this catalog, without runtime fallbacks.</summary>
    public CardData FindIndexed(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return null;
        if (string.Equals(cardId, "creature_lotusswan", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(cardId, "lotusswan", System.StringComparison.OrdinalIgnoreCase))
        {
            cardId = "creature_lotelle";
        }
        if (byId == null) Build();
        return byId.TryGetValue(cardId, out CardData card) ? card : null;
    }

    private void Build()
    {
        byId = new Dictionary<string, CardData>();
        foreach (CardData card in cards)
        {
            if (card == null || string.IsNullOrEmpty(card.cardID)) continue;

            if (byId.ContainsKey(card.cardID))
            {
                Debug.LogWarning($"[LumiWorld World] cardID '{card.cardID}' bị trùng trong CardCatalog.", this);
                continue;
            }
            byId.Add(card.cardID, card);
        }
    }

    /// <summary>All cards in the catalog (read-only). Used for listing/filtering in UI.</summary>
    public System.Collections.Generic.IReadOnlyList<CardData> AllCards => cards;

    private static CardCatalog sharedCatalog;

    /// <summary>
    /// Danh mục thẻ đang dùng: của WorldSaveSystem trong màn chơi, ngoài ra là bản chung trong Resources/CardCatalog.
    /// Có thể null nếu thiếu cả hai (người gọi phải kiểm tra).
    /// </summary>
    public static CardCatalog Instance
    {
        get
        {
            if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.Cards != null)
                return WorldSaveSystem.Instance.Cards;
            if (sharedCatalog == null) sharedCatalog = Resources.Load<CardCatalog>("CardCatalog");
            return sharedCatalog;
        }
    }
}
