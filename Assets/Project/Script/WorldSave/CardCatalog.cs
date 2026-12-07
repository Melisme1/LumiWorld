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

        CardData card = FindIndexed(cardId);
        if (card != null)
        {
            BreedingManager.SanitizeNonHybridCardIfCorrupted(card);
            if (cardId.IndexOf("braluff", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                BreedingManager.EnsureBraluffCardConfigured(card);
            }
            else if (card.prefabToPlace == null && BreedingManager.IsKnownHybridCard(card))
            {
                // Thẻ thú lai trong danh mục mất model (vd. tham chiếu .glb hỏng): nạp lại trước khi
                // WorldSaveSystem kiểm tra, nếu không cả bản lưu bị chặn ghi vì thiếu prefab.
                BreedingManager.EnsureCardFullyConfigured(card);
            }
            return card;
        }

        if (cardId.IndexOf("braluff", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            CardData braluff = BreedingManager.GetOrCreateBraluffCard();
            if (braluff != null)
            {
                byId[cardId] = braluff;
                return braluff;
            }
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
}
