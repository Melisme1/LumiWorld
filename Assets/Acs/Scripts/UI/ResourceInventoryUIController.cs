using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using LumiWorld.Economy.Crafting;

namespace LumiWorld.Acs
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ResourceInventoryUIController : MonoBehaviour
    {
        [SerializeField] private ResourceInventoryUISkin skin;
        [SerializeField] private ResourceProductionRuntime production;
        [SerializeField] private Camera mapCamera;
        [Min(.1f)] [SerializeField] private float refreshSeconds = .2f;

        private ResourceInventoryUIView view;
        private Canvas canvas;
        private HabitatRuntimeManager manager;
        private ResourceInventory inventory;
        private bool subscribed, dirty = true, summaryOffline;
        private string selectedHabitatId, selectedAnchor, selectorHabitatId, pendingResourceId;
        private ResourceTier selectorTier;
        private int selectorIndex;
        private float nextRefresh, receiptUntil;
        private Vector2 pressPosition;
        private bool mapPress;
        private string lastClickedHabitatId;
        private float lastHabitatClickTime = -10f;
        private Vector2 lastHabitatClickPos;
        private const float DoubleClickMaxInterval = 0.50f;
        private const float DoubleClickMaxDistance = 28f;
        private List<ResourceUIItem> warehouseItems;

        public string SelectedHabitatId => selectedHabitatId;
        public event Action<string> HabitatSelected;

        public static ResourceInventoryUIController Instance { get; private set; }

        private void Awake()
        {
            if (Instance == null) Instance = this;
        }

        public void Initialize(ResourceProductionRuntime runtime, ResourceInventoryUISkin theme)
        {
            production = runtime;
            skin = theme;
        }

        private void Start()
        {
            if (production == null) production = FindAnyObjectByType<ResourceProductionRuntime>();
            if (skin != null) LumiWorldUITheme.ApplyToSkin(skin);
            if (production == null || skin == null || skin.font == null)
            {
                Debug.LogError("[LumiWorld UI] Thiếu ResourceProductionRuntime hoặc UI Skin/font. Chạy Setup Inventory UI Skin trong Tools.", this);
                enabled = false;
                return;
            }
            manager = production.HabitatManager;
            inventory = production.Inventory;
            canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            if (manager == null || !manager.IsConfigured || canvas == null || inventory == null)
            {
                enabled = false;
                Debug.LogError("[LumiWorld UI] Cần Canvas, Inventory và Habitat Manager đã cấu hình catalog.", this);
                return;
            }

            view = new ResourceInventoryUIView((RectTransform)transform, skin, Actions());
            EconomyHUD.RegisterWindow(view.WarehouseWindow.gameObject, CloseWarehouse);
            EconomyHUD.RegisterWindow(view.SelectorWindow.gameObject, () =>
            {
                if (!view.TryCloseSelectorRecipePopover()) CloseSelector();
            });
            EconomyHUD.RegisterWindow(view.SummaryWindow.gameObject, CloseSummary);
            warehouseItems = ResourceInventoryUIPresentation.Warehouse(manager.Catalog, inventory.GetAmount, onlyCollected: true);
            view.BuildWarehouseItems(warehouseItems);
            Fit();
            Subscribe();
        }

        private ResourceInventoryUIActions Actions() => new ResourceInventoryUIActions
        {
            openWarehouse = OpenWarehouse,
            openCrafting = SwitchToCrafting,
            toggleHabitat = ToggleHabitat,
            closeHabitat = CloseHabitatPanel,
            previousHabitat = () => Cycle(-1),
            nextHabitat = () => Cycle(1),
            closeWarehouse = CloseWarehouse,
            closeSelector = CloseSelector,
            openSelector = OpenSelector,
            chooseResource = id => { pendingResourceId = id; RefreshSelector(); },
            applySelection = () => ApplySelection(pendingResourceId),
            collectHabitat = () => production.CollectHabitat(selectedHabitatId),
            collectResource = id => production.CollectResource(selectedHabitatId, id),
            openRecovery = OpenRecovery,
            closeSummary = CloseSummary,
            collectSummary = () => { if (summaryOffline) production.CollectAll(); else production.CollectRecovery(); },
            collectPending = (habitatId, resourceId) => production.CollectResource(habitatId, resourceId),
            closeReceipt = () => view.Receipt.gameObject.SetActive(false),
            getStock = id => inventory != null ? inventory.GetAmount(id) : 0
        };

        private void SwitchToCrafting()
        {
            var crafting = FindAnyObjectByType<CraftingUI>(FindObjectsInactive.Include);
            if (crafting == null) return;
            CloseWarehouse();
            crafting.Open();
        }

        private void Update()
        {
            if (view == null) return;
            if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame && !EconomyHUD.IsWindowOpen)
                OpenWarehouse();
            HandleMapSelection();
        }

        private void LateUpdate()
        {
            if (view == null) return;
            Fit();
            if (view.Receipt.gameObject.activeSelf && Time.unscaledTime > receiptUntil)
                view.Receipt.gameObject.SetActive(false);
            if (!dirty && Time.unscaledTime < nextRefresh) return;
            dirty = false;
            nextRefresh = Time.unscaledTime + Mathf.Max(.1f, refreshSeconds);
            Refresh();
        }

        private void Fit()
        {
            if (canvas == null || view == null) return;
            var rect = (RectTransform)transform;
            Vector2 pixels = ((RectTransform)canvas.transform).rect.size * canvas.scaleFactor;
            float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
            if (fit <= 0 || canvas.scaleFactor <= 0) return;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = pixels / fit;
            rect.localScale = Vector3.one * (fit / canvas.scaleFactor);
            view.Layout(rect.sizeDelta.x, rect.sizeDelta.y);
        }

        private HabitatState FindHabitat(string id)
        {
            foreach (var habitat in manager.Habitats)
                if (habitat.habitatId == id) return habitat;
            return null;
        }

        private void Refresh()
        {
            var habitat = FindHabitat(selectedHabitatId);
            if (habitat == null && !string.IsNullOrEmpty(selectedAnchor))
                foreach (var candidate in manager.Habitats)
                    if (candidate.members.Exists(m => m.placementId == selectedAnchor))
                    {
                        selectedHabitatId = candidate.habitatId;
                        habitat = candidate;
                        break;
                    }

            if (warehouseItems != null)
                foreach (var item in warehouseItems) item.stock = inventory.GetAmount(item.id);

            var recovered = ResourceInventoryUIPresentation.Buffers(production.States, manager.Catalog, production.Settings, true);
            long recoveryCount = 0;
            foreach (var buffer in recovered) recoveryCount += buffer.amount;

            if (view.WarehouseWindow.gameObject.activeSelf)
            {
                var currentStockItems = ResourceInventoryUIPresentation.Warehouse(manager.Catalog, inventory.GetAmount, onlyCollected: true);
                bool itemsMatch = warehouseItems != null && warehouseItems.Count == currentStockItems.Count;
                if (itemsMatch)
                    for (int i = 0; i < currentStockItems.Count; i++)
                        if (warehouseItems[i].id != currentStockItems[i].id) { itemsMatch = false; break; }
                if (!itemsMatch)
                {
                    warehouseItems = currentStockItems;
                    view.BuildWarehouseItems(warehouseItems);
                }
                else
                {
                    warehouseItems = currentStockItems;
                }
                view.UpdateWarehouse(warehouseItems, recoveryCount);
            }

            if (view.SelectorWindow.gameObject.activeSelf) RefreshSelector();

            if (view.SummaryWindow.gameObject.activeSelf)
                view.BindSummary(summaryOffline ? ResourceInventoryUIPresentation.Buffers(production.States, manager.Catalog, production.Settings) : recovered, summaryOffline);
        }

        private void Select(HabitatState habitat)
        {
            if (habitat == null || !habitat.IsFormedBiome) return;
            selectedHabitatId = habitat.habitatId;
            selectedAnchor = habitat.members.Count > 0 ? habitat.members[0].placementId : null;
            dirty = true;
            HabitatDiamondBadgeManager.Instance?.SelectHabitat(habitat.habitatId);
            HabitatCreaturePanelUI.Instance?.OpenForHabitat(habitat);
            HabitatSelected?.Invoke(selectedHabitatId);
        }

        public bool SelectFirstHabitatOfBiome(BiomeAffinity affinity)
        {
            if (manager == null) return false;
            foreach (var habitat in manager.Habitats)
            {
                if (habitat != null && habitat.IsFormedBiome && habitat.affinity == affinity)
                {
                    Select(habitat);
                    return true;
                }
            }
            return false;
        }

        private void Cycle(int direction)
        {
            var list = new List<HabitatState>();
            foreach (var h in manager.Habitats)
                if (h != null && h.IsFormedBiome) list.Add(h);
            if (list.Count == 0) return;
            list.Sort((a, b) => string.CompareOrdinal(a.habitatId, b.habitatId));
            int index = list.FindIndex(h => h.habitatId == selectedHabitatId);
            Select(list[(Mathf.Max(0, index) + direction + list.Count) % list.Count]);
        }

        public void CloseHabitatPanel() { }

        private void ToggleHabitat()
        {
            if (HabitatCreaturePanelUI.Instance != null && HabitatCreaturePanelUI.Instance.IsOpen)
            {
                HabitatCreaturePanelUI.Instance.ClosePanels();
                HabitatDiamondBadgeManager.Instance?.DeselectHabitat();
                return;
            }
            var hab = FindHabitat(selectedHabitatId);
            if (hab != null && hab.IsFormedBiome) Select(hab);
            else
            {
                foreach (var h in manager.Habitats)
                {
                    if (h != null && h.IsFormedBiome) { Select(h); break; }
                }
            }
            dirty = true;
        }

        private void HandleMapSelection()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                pressPosition = position;
                mapPress = !EconomyHUD.IsPointerOverInteractiveUI(position);
            }
            if (!mouse.leftButton.wasReleasedThisFrame || !mapPress) return;
            mapPress = false;
            if (Vector2.Distance(position, pressPosition) > 12f || EconomyHUD.IsPointerOverInteractiveUI(position)) return;
            if (FeatureUnlockRuntime.HasInstance && FeatureUnlockRuntime.Instance.IsUnlockSequenceActive) return;
            if (WildAlphaInteractable.IsModalOpen) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed)) return;
            foreach (var drag in FindObjectsByType<CardDrag>()) if (drag.IsDragging) return;
            if (TryResolveClickedHabitatAtScreenPos(position, out var habitat))
            {
                float now = Time.unscaledTime;
                bool isDoubleClick =
                    string.Equals(lastClickedHabitatId, habitat.habitatId, StringComparison.Ordinal) &&
                    (now - lastHabitatClickTime) <= DoubleClickMaxInterval &&
                    Vector2.Distance(position, lastHabitatClickPos) <= DoubleClickMaxDistance;

                if (isDoubleClick)
                {
                    lastClickedHabitatId = null;
                    lastHabitatClickTime = -10f;
                    Select(habitat);
                }
                else
                {
                    lastClickedHabitatId = habitat.habitatId;
                    lastHabitatClickTime = now;
                    lastHabitatClickPos = position;
                }
                return;
            }

            lastClickedHabitatId = null;
            lastHabitatClickTime = -10f;
        }

        public bool RegisterExternalFirstClick(Vector2 screenPos)
        {
            if (FeatureUnlockRuntime.HasInstance && FeatureUnlockRuntime.Instance.IsUnlockSequenceActive) return false;
            if (WildAlphaInteractable.IsModalOpen) return false;
            foreach (var drag in FindObjectsByType<CardDrag>()) if (drag.IsDragging) return false;
            if (TryResolveClickedHabitatAtScreenPos(screenPos, out var habitat))
            {
                lastClickedHabitatId = habitat.habitatId;
                lastHabitatClickTime = Time.unscaledTime;
                lastHabitatClickPos = screenPos;
                return true;
            }
            lastClickedHabitatId = null;
            lastHabitatClickTime = -10f;
            return false;
        }

        private bool TryResolveClickedHabitatAtScreenPos(Vector2 screenPos, out HabitatState matched)
        {
            matched = null;
            if (mapCamera == null) mapCamera = Camera.main;
            if (manager == null) HabitatRuntimeManager.TryGetActive(out manager);
            if (mapCamera == null || manager == null) return false;
            manager.RefreshNow();
            var hits = Physics.RaycastAll(mapCamera.ScreenPointToRay(screenPos), 1000f);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (MapStructureInfoUI.Instance != null && MapStructureInfoUI.Instance.ShouldInterceptMapHit(hit))
                {
                    return false;
                }

                if (BiomeSurface.TryResolveClickedHabitat(hit, manager, out var habitat, out bool hitBlockingSurface))
                {
                    matched = habitat;
                    return true;
                }

                if (hitBlockingSurface) break;
            }
            return false;
        }

        private void ShowModal(RectTransform modal)
        {
            modal.gameObject.SetActive(true);
            modal.SetAsLastSibling();
            EconomyHUD.BringWindowToFront(modal.gameObject);
            dirty = true;
        }

        public void OpenWarehouse()
        {
            if (view != null)
            {
                view.ResetSelection();
                warehouseItems = ResourceInventoryUIPresentation.Warehouse(manager.Catalog, inventory.GetAmount, onlyCollected: true);
                view.BuildWarehouseItems(warehouseItems);
                ShowModal(view.WarehouseWindow);
            }
        }

        public void OpenWarehouseForResource(string resourceId)
        {
            if (view == null) return;
            warehouseItems = ResourceInventoryUIPresentation.Warehouse(manager.Catalog, inventory.GetAmount, onlyCollected: true);
            view.FocusWarehouseResource(warehouseItems, resourceId);
            ShowModal(view.WarehouseWindow);
        }

        public void CloseWarehouse()
        {
            view?.CloseRecipePopover();
            view?.ResetSelection();
            view?.WarehouseWindow.gameObject.SetActive(false);
            EconomyHUD.MarkWindowClosed();
        }

        public void OpenSelectorFor(string habitatId, ResourceTier tier, int index)
        {
            if (view == null) return;
            var habitat = FindHabitat(habitatId);
            if (habitat == null) return;
            selectedHabitatId = habitatId;
            OpenSelector(tier, index);
        }

        private void OpenSelector(ResourceTier tier, int index)
        {
            if (view == null) return;
            var habitat = FindHabitat(selectedHabitatId);
            if (!HabitatEligibilityService.IsSlotUnlocked(habitat, tier, index)) return;
            selectorHabitatId = selectedHabitatId;
            selectorTier = tier;
            selectorIndex = index;
            pendingResourceId = habitat.GetSlot(tier, index)?.selectedResourceId;
            var options = ResourceInventoryUIPresentation.Options(habitat, manager.Catalog, tier, index);
            if (string.IsNullOrEmpty(pendingResourceId) || !options.Exists(o => o.id == pendingResourceId))
                pendingResourceId = (options.Find(o => o.eligible) ?? options.Find(o => o != null))?.id;
            view.BuildOptions(options);
            view.UpdateOptions(options, pendingResourceId);
            ShowModal(view.SelectorWindow);
        }

        private void RefreshSelector()
        {
            var habitat = FindHabitat(selectorHabitatId);
            if (!HabitatEligibilityService.IsSlotUnlocked(habitat, selectorTier, selectorIndex))
            {
                CloseSelector();
                Notice("This production slot is no longer available.");
                return;
            }

            var options = ResourceInventoryUIPresentation.Options(habitat, manager.Catalog, selectorTier, selectorIndex);
            view.UpdateOptions(options, pendingResourceId);
        }

        public void CloseSelector()
        {
            view?.TryCloseSelectorRecipePopover();
            view?.SelectorWindow.gameObject.SetActive(false);
            pendingResourceId = null;
            EconomyHUD.MarkWindowClosed();
        }

        private void ApplySelection(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId) || !view.SelectorWindow.gameObject.activeSelf) return;
            if (manager.TrySelectResource(selectorHabitatId, selectorTier, selectorIndex, resourceId, out string reason))
            {
                CloseSelector();
                HabitatCreaturePanelUI.Instance?.RefreshCurrentHabitat();
            }
            else Notice(reason);
            dirty = true;
        }

        private void OpenRecovery() { summaryOffline = false; ShowModal(view.SummaryWindow); }
        public void ShowOfflineSummary() { if (view == null) return; summaryOffline = true; ShowModal(view.SummaryWindow); }
        public void CloseSummary() { view?.SummaryWindow.gameObject.SetActive(false); EconomyHUD.MarkWindowClosed(); }

        private void Notice(string message)
        {
            view.ShowReceipt(message, new List<ResourceUIBuffer>());
            receiptUntil = Time.unscaledTime + 6;
        }

        private void Received(ResourceCollectionReceipt receipt)
        {
            var received = new List<ResourceUIBuffer>();
            foreach (var item in receipt.Items)
                if (item.Transferred > 0)
                {
                    var definition = HabitatEligibilityService.FindDefinition(manager.Catalog, item.ResourceId);
                    string resName = ResourceInventoryUIPresentation.LocalizeResourceName(item.ResourceId, item.ResourceName);
                    var row = received.Find(r => r.resourceId == item.ResourceId);
                    if (row != null) row.amount += item.Transferred;
                    else received.Add(new ResourceUIBuffer { resourceId = item.ResourceId, name = resName, icon = definition?.resource?.icon, amount = item.Transferred });
                }

            string summary;
            if (receipt.TotalTransferred > 0)
            {
                summary = receipt.TotalRemaining > 0
                    ? $"Collected +{receipt.TotalTransferred} ({receipt.TotalRemaining} remaining)"
                    : "Collected to Inventory";
            }
            else
            {
                summary = receipt.Message;
            }

            view.ShowReceipt(summary, received);
            receiptUntil = Time.unscaledTime + 4.5f;
            dirty = true;
        }

        private void Changed() => dirty = true;
        private void StockChanged(string id, int stock, int delta) => dirty = true;

        private void Subscribe()
        {
            if (subscribed || production == null) return;
            production.ProductionChanged += Changed;
            production.ResourcesCollected += Received;
            manager.HabitatsChanged += Changed;
            inventory.OnInventoryChanged += StockChanged;
            subscribed = true;
        }

        private void OnEnable()
        {
            if (view != null)
            {
                Subscribe();
                dirty = true;
            }
        }

        private void OnDisable()
        {
            if (subscribed)
            {
                if (production != null) { production.ProductionChanged -= Changed; production.ResourcesCollected -= Received; }
                if (manager != null) manager.HabitatsChanged -= Changed;
                if (inventory != null) inventory.OnInventoryChanged -= StockChanged;
                subscribed = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (view == null) return;
            EconomyHUD.UnregisterWindow(view.WarehouseWindow.gameObject);
            EconomyHUD.UnregisterWindow(view.SelectorWindow.gameObject);
            EconomyHUD.UnregisterWindow(view.SummaryWindow.gameObject);
        }
    }
}
