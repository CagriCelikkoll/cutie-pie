using System;
using System.Collections.Generic;
using CutiePie.Core.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>Süsleme aleti (G28).</summary>
    public enum DecorateTool
    {
        /// <summary>"Üstünü kapla": seçili krema pastanın üstünü kaplar.</summary>
        Cover = 0,

        /// <summary>"Torbayla sık": seçili kremayla üst kenara gül sıkılır.</summary>
        Pipe = 1
    }

    /// <summary>
    /// Süsleme ekranının ortak kontrolleri (G28): iki alet düğmesi, "Kremalar" listesi, "Süsler" ızgarası, Geri al ve Temizle.
    /// Süsle/Dilimle ekranı (CakeFinishPanel) ve özel sipariş yapım ekranı aynı bileşeni kullanır; yerleşimi builder kurar.
    /// Kendisi pastaya bir şey yapmaz: dokunmaları olay olarak yayınlar, seçimi ve düğme durumlarını dışarıdan alır.
    /// Krema satırları KitchenSettings.GetParts(Cream)'den (Core verisi, salt okunur), süs kartları
    /// DecorateArtSettings.CollectDecorations'tan bir kez kurulur; şablonlar kapalı durur ve kopyalanır.
    /// </summary>
    public class CakeDecorator : MonoBehaviour
    {
        [SerializeField] private DecorateArtSettings art;

        [Header("Aletler")]
        [SerializeField] private Button coverButton;
        [SerializeField] private Button pipeButton;

        [Tooltip("Alet düğmelerinin rengi değişen dolguları (sırası: Kapla, Torba).")]
        [SerializeField] private Image coverFill;

        [SerializeField] private Image pipeFill;

        [Tooltip("Alet düğmelerinin yazıları (seçilince rengi değişir).")]
        [SerializeField] private Graphic coverLabel;

        [SerializeField] private Graphic pipeLabel;

        [SerializeField] private Color toolColor = Color.white;
        [SerializeField] private Color toolSelectedColor = Color.magenta;
        [SerializeField] private Color toolTextColor = Color.black;
        [SerializeField] private Color toolSelectedTextColor = Color.white;

        [Header("Kremalar")]
        [SerializeField] private RectTransform creamList;

        [Tooltip("Kapalı satır şablonu (listenin içinde).")]
        [SerializeField] private CreamListItem creamTemplate;

        [Header("Süsler")]
        [SerializeField] private RectTransform decorationGrid;

        [Tooltip("Kapalı kart şablonu (ızgaranın içinde).")]
        [SerializeField] private DecorationTile decorationTemplate;

        [Header("Alt düğmeler")]
        [SerializeField] private Button undoButton;
        [SerializeField] private Button clearButton;

        private readonly List<CreamListItem> creamItems = new List<CreamListItem>();
        private readonly List<DecorationTile> decorationTiles = new List<DecorationTile>();
        private readonly List<DecorateArtSettings.DecorationArt> decorationBuffer = new List<DecorateArtSettings.DecorationArt>();
        private bool built;

        /// <summary>Krema satırına dokunuldu.</summary>
        public event Action<CakePartData> CreamClicked;

        /// <summary>Süs kartına dokunuldu.</summary>
        public event Action<DecorateArtSettings.DecorationArt> DecorationClicked;

        /// <summary>Süs kartından sürükleme başladı (G28-C).</summary>
        public event Action<DecorateArtSettings.DecorationArt, PointerEventData> DecorationDragStarted;

        public event Action<PointerEventData> DecorationDragged;

        public event Action<PointerEventData> DecorationDragEnded;

        /// <summary>Alet değişti (düğmeye dokunuldu).</summary>
        public event Action<DecorateTool> ToolChanged;

        public event Action UndoClicked;

        public event Action ClearClicked;

        public DecorateArtSettings Art => art;

        public DecorateTool Tool { get; private set; } = DecorateTool.Cover;

        /// <summary>Kurulu süs kartları (test aracı ve sürükleme için).</summary>
        public IReadOnlyList<DecorationTile> DecorationTiles => decorationTiles;

        private void Awake()
        {
            if (art == null || coverButton == null || pipeButton == null || creamList == null || creamTemplate == null ||
                decorationGrid == null || decorationTemplate == null || undoButton == null || clearButton == null)
            {
                Debug.LogError("[CakeDecorator] Referanslar eksik; 'Cutie Pie/UI/Süsle-Dilimle Oluştur' menüsünü çalıştırın.", this);
            }

            AddListener(coverButton, HandleCoverClicked);
            AddListener(pipeButton, HandlePipeClicked);
            AddListener(undoButton, HandleUndoClicked);
            AddListener(clearButton, HandleClearClicked);

            KitchenUIUtil.SetActive(creamTemplate, false);
            KitchenUIUtil.SetActive(decorationTemplate, false);
            ApplyToolLook();
        }

        private void OnDestroy()
        {
            RemoveListener(coverButton, HandleCoverClicked);
            RemoveListener(pipeButton, HandlePipeClicked);
            RemoveListener(undoButton, HandleUndoClicked);
            RemoveListener(clearButton, HandleClearClicked);

            foreach (CreamListItem item in creamItems)
            {
                if (item != null)
                {
                    item.Clicked -= HandleCreamClicked;
                }
            }

            foreach (DecorationTile tile in decorationTiles)
            {
                if (tile != null)
                {
                    tile.Clicked -= HandleDecorationClicked;
                    tile.DragStarted -= HandleTileDragStarted;
                    tile.Dragged -= HandleTileDragged;
                    tile.DragEnded -= HandleTileDragEnded;
                }
            }
        }

        // ------------------------------------------------------------------ Kurulum

        /// <summary>Krema satırlarını ve süs kartlarını bir kez kurar (kitchen null ise sonraki çağrıya kalır).</summary>
        public void Build(KitchenSettings kitchen)
        {
            if (built || kitchen == null)
            {
                return;
            }

            built = true;
            if (creamTemplate != null && creamList != null)
            {
                foreach (CakePartData part in kitchen.GetParts(CakePartType.Cream))
                {
                    if (part == null || string.IsNullOrEmpty(part.id))
                    {
                        continue;
                    }

                    CreamListItem item = Instantiate(creamTemplate, creamList, false);
                    item.name = $"Cream_{part.id}";
                    item.Bind(part, art);
                    item.Clicked += HandleCreamClicked;
                    KitchenUIUtil.SetActive(item, true);
                    creamItems.Add(item);
                }
            }

            if (decorationTemplate != null && decorationGrid != null && art != null)
            {
                art.CollectDecorations(kitchen, decorationBuffer);
                foreach (DecorateArtSettings.DecorationArt decoration in decorationBuffer)
                {
                    DecorationTile tile = Instantiate(decorationTemplate, decorationGrid, false);
                    tile.name = $"Decoration_{decoration.DecorationId}";
                    tile.Bind(decoration);
                    tile.Clicked += HandleDecorationClicked;
                    tile.DragStarted += HandleTileDragStarted;
                    tile.Dragged += HandleTileDragged;
                    tile.DragEnded += HandleTileDragEnded;
                    KitchenUIUtil.SetActive(tile, true);
                    decorationTiles.Add(tile);
                }
            }
        }

        // ------------------------------------------------------------------ Görünüm

        /// <summary>Aleti seçer (olay yayınlamaz).</summary>
        public void SetTool(DecorateTool tool)
        {
            Tool = tool;
            ApplyToolLook();
        }

        /// <summary>Seçili krema satırını ve süs kartını işaretler (id null: hiçbiri).</summary>
        public void ShowSelection(string creamId, string decorationId)
        {
            foreach (CreamListItem item in creamItems)
            {
                if (item != null)
                {
                    item.SetSelected(item.Part != null && item.Part.id == creamId);
                }
            }

            foreach (DecorationTile tile in decorationTiles)
            {
                if (tile != null)
                {
                    tile.SetSelected(!string.IsNullOrEmpty(decorationId) && tile.DecorationId == decorationId);
                }
            }
        }

        /// <summary>Geri al ve Temizle düğmelerini açar/kapatır.</summary>
        public void SetHistoryAvailable(bool canUndo, bool canClear)
        {
            KitchenUIUtil.SetInteractable(undoButton, canUndo);
            KitchenUIUtil.SetInteractable(clearButton, canClear);
        }

        private void ApplyToolLook()
        {
            ApplyToolLook(coverFill, coverLabel, Tool == DecorateTool.Cover);
            ApplyToolLook(pipeFill, pipeLabel, Tool == DecorateTool.Pipe);
        }

        private void ApplyToolLook(Image fill, Graphic label, bool selected)
        {
            if (fill != null)
            {
                fill.color = selected ? toolSelectedColor : toolColor;
            }

            if (label != null)
            {
                label.color = selected ? toolSelectedTextColor : toolTextColor;
            }
        }

        // ------------------------------------------------------------------ Olaylar

        private void HandleCoverClicked() => SelectTool(DecorateTool.Cover);

        private void HandlePipeClicked() => SelectTool(DecorateTool.Pipe);

        private void SelectTool(DecorateTool tool)
        {
            SetTool(tool);
            ToolChanged?.Invoke(tool);
        }

        private void HandleCreamClicked(CreamListItem item)
        {
            if (item != null && item.Part != null)
            {
                CreamClicked?.Invoke(item.Part);
            }
        }

        private void HandleDecorationClicked(DecorationTile tile)
        {
            if (tile != null && tile.Decoration != null)
            {
                DecorationClicked?.Invoke(tile.Decoration);
            }
        }

        private void HandleTileDragStarted(DecorationTile tile, PointerEventData eventData)
        {
            if (tile != null && tile.Decoration != null)
            {
                DecorationDragStarted?.Invoke(tile.Decoration, eventData);
            }
        }

        private void HandleTileDragged(DecorationTile tile, PointerEventData eventData) => DecorationDragged?.Invoke(eventData);

        private void HandleTileDragEnded(DecorationTile tile, PointerEventData eventData) => DecorationDragEnded?.Invoke(eventData);

        private void HandleUndoClicked() => UndoClicked?.Invoke();

        private void HandleClearClicked() => ClearClicked?.Invoke();

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }
    }
}
