using UnityEngine;
using UnityEngine.UI;
using Enums;
using Gameplay.Field;
using System;
using UnityEngine.EventSystems;
using DG.Tweening;

namespace Gameplay.Orders
{
    public class OrderPoint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Transform _highlightParticle;
        [SerializeField] private Animation _checkMarkCompleted;
        [SerializeField] private Animation _checkMarkAvailable;
        [SerializeField] private Color _availableCellColor;

        private Image _background;

        private ItemType _itemType;
        private int _itemLevel;

        public static event Action<ItemType, int> CursorHoveredItemInOrder;
        public static event Action<ItemType, int> CursorExitItemInOrder;

        public Color DefaultCellColor { get; private set; }

        public Color CurrentCellColor { get; set; }

        public Image Icon { get => _icon; }

        public Animation CheckMark { get => _checkMarkCompleted; }

        public void SetItem(ItemStorage stats)
        {
            Icon.sprite = stats.Icon;
            _itemType = stats.Type;
            _itemLevel = stats.Level;
        }

        public void SetActiveAvailableMark(bool value)
        {
            if (value && _checkMarkAvailable.gameObject.activeSelf)
                return;

            _checkMarkAvailable.gameObject.SetActive(value);
            if (value)
                _checkMarkAvailable.Play();
            _background.color = value ? _availableCellColor : CurrentCellColor;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            CursorHoveredItemInOrder?.Invoke(_itemType, _itemLevel);
            var capturedItem = ItemsManager.Instance.CapturedItem;
            if (capturedItem != null && capturedItem.Stats.Type == _itemType && capturedItem.Stats.Level == _itemLevel)
                SetActiveHighlightParticle(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            CursorExitItemInOrder?.Invoke(_itemType, _itemLevel);
            if (ItemsManager.Instance.CapturedItem != null)
                SetActiveHighlightParticle(false);
        }

        public void SetActiveHighlightParticle(bool value)
        {
            _highlightParticle.DOScale(value ? 15.0f : 0.0f, 0.2f);
        }

        private void Awake()
        {
            _background = GetComponent<Image>();
            _checkMarkAvailable.gameObject.SetActive(false);
            DefaultCellColor = _background.color;
        }
    }

}