using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using Service;
using System;
using Enums;
using Gameplay.Orders;
using Gameplay.ItemGenerators;
using Gameplay.Tutorial;
using DG.Tweening;

namespace Gameplay.Field
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(QuickClickTracking))]
    public class Item : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, IDragHandler
    {
        private const string _zoomAnimatorBool = "Mouse Enter";
        private const string _burnAnimatorTrigger = "Burn";
        private const string _disappearAnimatorTrigger = "Disappear";
        private const string _highlightAnimatorTrigger = "Highlight";
        private const string _shakeAnimatorTrigger = "Shake";

        [SerializeField] private float _returningSpeed;
        [SerializeField] private float _followSpeed;
        [SerializeField] private Image _image;
        [SerializeField] private Animation _mark;
        [SerializeField] private ParticleSystem _highlightParticlePrefab;
        [SerializeField] private GameObject[] _mergeParticlePrefabs;

        private Animator _animator;
        private Cell _currentCell;
        private Camera _mainCamera;
        private GameStorage _storage;
        private QuickClickTracking _quickClickTracking;
        private Tween _highlightTween;
        private readonly Vector2 _shakeDelay = new(15f, 30f);

        private bool _isReturning = false;
        private bool _dragged = false;

        public static event Action MergingItemsOfMaxLevelTried;
        public static event Action<ItemType, int> CursorHoveredMovableItem;
        public static event Action<ItemType, int> CursorHoveredNotMovableItem;
        public static event Action CursorLeftItem;
        public static event Action CannotBeThrownAway;
        public static event Action WrongLevelForCombinating;
        public static event Action<int, int> CellChanged;
        public static event Action<int> ItemRemovedWithSiblingIndex;
        public static event Action ItemCreated;
        public static event Action ItemRemoved;
        public static event Action ItemCaptured;
        public static event Action ItemsMerged;
        public static event Action ItemsCombinated;

        public ItemStorage Stats { get; private set; }

        public Cell CurrentCell { get => _currentCell; }

        public bool AvailableForOrder => gameObject != null && _mark.gameObject.activeSelf;

        public void Initialize(ItemStorage stats)
        {
            _image.sprite = stats.Icon;
            Stats = stats;
            ItemsManager.Instance.Add(this);
            ItemCreated?.Invoke();
            _animator.SetTrigger(_burnAnimatorTrigger);
            if (stats.ShakeAnimation)
                StartCoroutine(Shake());
        }

        public void SetCell(Cell cell) => _currentCell = cell;

        public void ReturnToCell() => _isReturning = true;

        public bool EqualTo(Item other) => Stats.EqualTo(other.Stats);

        public GameObject[] GetScreenRaycastResults()
        {
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = Input.mousePosition
            };
            var raycastResults = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, raycastResults);
            return raycastResults.Select(element => element.gameObject).ToArray();
        }

        public void OpenPresent()
        {
            var openPresentStats = new ItemStorage(_storage.GetItem(ItemType.OpenPresent, Stats.Level));
            Remove();
            _currentCell.CreateItem(openPresentStats);
        }

        public void Remove()
        {
            ItemRemovedWithSiblingIndex?.Invoke(CurrentCell.transform.GetSiblingIndex());
            ItemsManager.Instance.Remove(this);
            ItemRemoved?.Invoke();
            _currentCell.Clear();
            _highlightTween?.Kill();
            _image.raycastTarget = false;
            DOVirtual.DelayedCall(Time.deltaTime, () =>
            {
                Destroy(gameObject);
            });
        }

        public void SetActiveParticles(bool value)
        {
            _highlightTween?.Kill();
            _highlightTween = _highlightParticlePrefab.transform.DOScale(value ? 15.0f : 0.0f, 0.2f);
        }

        public void SetActiveMark(bool value)
        {
            if (gameObject == null ||(value && _mark.gameObject.activeSelf))
                return;
            _mark.gameObject.SetActive(value);
            if (value)
                _mark.Play();
        }

        public void PlayHighlight() => _animator.SetTrigger(_highlightAnimatorTrigger);

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!TutorialSystem.TutorialDone && GetComponent<TutorialTarget>() == null)
                return;

            ItemCaptured?.Invoke();
            _image.raycastTarget = false;
            _isReturning = false;
            transform.SetAsLastSibling();
            ItemsManager.Instance.CapturedItem = this;
            SoundManager.Instanse.Play(_storage.GetItem(Stats.Type, Stats.Level).TakeSound, null);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _image.raycastTarget = true;
            _dragged = false;
            ItemsManager.Instance.CapturedItem = null;
            ReturnToCell();

            if (!Stats.Movable || (!TutorialSystem.TutorialDone && !TryGetComponent<TutorialTarget>(out _)))
                return;

            CheckCursorOver();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Stats.Movable)
            {
                if (ItemsManager.Instance.CapturedItem == null)
                    _animator.SetBool(_zoomAnimatorBool, true);
                if (!_dragged)
                    CursorHoveredMovableItem?.Invoke(Stats.Type, Stats.Level);
                Stats.Unlock();
            }
            else if (!_dragged)
            {
                CursorHoveredNotMovableItem?.Invoke(Stats.Type, Stats.Level);
            }
            if (!GameStorage.Instance.IsItemMaxLevel(Stats.Type, Stats.Level))
            {
                var capturedItem = ItemsManager.Instance.CapturedItem;
                if (capturedItem != null && capturedItem != this && (
                    (capturedItem.Stats.Level == Stats.Level && !_storage.IsItemMaxLevel(Stats.Type, Stats.Level) && (capturedItem.Stats.Type == Stats.Type || _storage.IsCombinatingWith(Stats.Type, capturedItem.Stats.Type))) ||
                    (capturedItem.Stats.Type == ItemType.Duplicator && !Stats.Special && !_storage.IsItemMaxLevel(Stats.Type, Stats.Level)) ||
                    (capturedItem.Stats.Type == ItemType.Scissors && !Stats.Special && Stats.Level > 1)))
                {
                    SetActiveParticles(true);
                }
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            CursorLeftItem?.Invoke();
            if (ItemsManager.Instance.CapturedItem != null)
                SetActiveParticles(false);

            if (!Stats.Movable)
                return;

            _animator.SetBool(_zoomAnimatorBool, false);
        }

        public void OnDrag(PointerEventData eventData)
        {
            _dragged = true;

            if (_quickClickTracking.IsChecking || !Stats.Movable ||
                (!TutorialSystem.TutorialDone && GetComponent<TutorialTarget>() == null))
                return;

            var mousePosition = _mainCamera.ScreenToWorldPoint(Input.mousePosition);
            var followPosition = new Vector3(mousePosition.x, mousePosition.y, 0f);
            transform.position = Vector3.Lerp(transform.position, followPosition, _followSpeed * Time.fixedDeltaTime);
        }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _quickClickTracking = GetComponent<QuickClickTracking>();
            _mainCamera = Camera.main;
            _storage = GameStorage.Instance;
            SetActiveParticles(false);
        }

        private void Update()
        {
            if (_isReturning)
            {
                transform.position = Vector3.Lerp(transform.position, _currentCell.transform.position, _returningSpeed * Time.deltaTime);
                if (Vector3.Distance(transform.position, _currentCell.transform.position) <= 0.01f)
                    _isReturning = false;
            }
        }

        private IEnumerator Disappear()
        {
            _isReturning = false;
            _animator.SetTrigger(_disappearAnimatorTrigger);
            yield return new WaitForSeconds(0.5f);
            Remove();
        }

        private void CheckCursorOver()
        {
            var hits = GetScreenRaycastResults();
            foreach (var obj in hits)
            {
                if (obj.TryGetComponent<Cell>(out var cell))
                {
                    InteractWithCell(cell);
                }
                else
                {
                    if (obj.TryGetComponent<Order>(out var order))
                    {
                        InteractWithOrder(order);
                    }
                    else
                    {
                        var upgraded = false;
                        if (obj.TryGetComponent<Upgradable>(out var upgradable))
                            InteractWithUpgradableObject(upgradable, out upgraded);

                        if (!upgraded)
                        {
                            if (obj.TryGetComponent<TrashCan>(out var trashCan))
                                InteractWithTrashCan(trashCan);
                        }
                    }
                }

            }
        }

        private void InteractWithUpgradableObject(Upgradable obj, out bool upgraded)
        {
            if (obj.CheckIncomingItem(Stats))
            {
                upgraded = true;
                Remove();
            }
            else
                upgraded = false;
        }

        private void InteractWithTrashCan(TrashCan trashCan)
        {
            if (trashCan == null || (!TutorialSystem.TutorialDone && GetComponent<TutorialExtraTarget>() == null))
                return;

            if (trashCan.GetComponent<Upgradable>().CheckIncomingItem(Stats))
                return;

            if (Stats.Throwable)
            {
                trashCan.Throw(Stats.Level);
                StartCoroutine(Disappear());
            }
            else
                CannotBeThrownAway?.Invoke();
        }

        private void InteractWithOrder(Order order)
        {
            if (order == null)
                return;

            order.CheckIncomingItem(Stats, out bool matches);
            if (!matches)
                return;

            Remove();
        }

        private void InteractWithCell(Cell cell)
        {
            if (cell == null || _currentCell == cell)
            {
                return;
            }
            else if (cell.Empty)
            {
                Move(cell);
            }
            else if (EqualTo(cell.Item) && cell.Item.Stats.Type != ItemType.OpenPresent)
            {
                if (_storage.IsItemMaxLevel(Stats.Type, Stats.Level))
                    MergingItemsOfMaxLevelTried?.Invoke();
                else
                    Join(cell);
            }
            else if (_storage.IsCombinatingWith(Stats.Type, cell.Item.Stats.Type))
            {
                if (Stats.Level == cell.Item.Stats.Level)
                    Combinate(cell);
                else
                    WrongLevelForCombinating?.Invoke();
            }
            else if (Stats.Type == ItemType.Duplicator && !cell.Item.Stats.Special &&
                !_storage.IsItemMaxLevel(cell.Item.Stats.Type, cell.Item.Stats.Level))
            {
                Duplicate(cell);
            }
            else if (Stats.Type == ItemType.Scissors && !cell.Item.Stats.Special &&
                cell.Item.Stats.Level > 1)
            {
                Cut(cell);
            }
            else if (Stats.Movable && cell.Item.Stats.Movable)
            {
                Swap(cell);
            }
        }

        private void Move(Cell toCell)
        {
            if (!TutorialSystem.TutorialDone)
                return;

            CellChanged?.Invoke(_currentCell.transform.GetSiblingIndex(), toCell.transform.GetSiblingIndex());
            _currentCell.Clear();
            toCell.SetItem(this);
            _currentCell = toCell;
            SoundManager.Instanse.Play(_storage.GetItem(Stats.Type, Stats.Level).PutSound, null);
        }

        private void Swap(Cell withCell)
        {
            if (!TutorialSystem.TutorialDone)
                return;

            CellChanged?.Invoke(_currentCell.transform.GetSiblingIndex(), withCell.transform.GetSiblingIndex());
            _currentCell.Clear();
            _currentCell.SetItem(withCell.Item);
            withCell.Item.ReturnToCell();
            withCell.Clear();
            withCell.SetItem(this);
            _currentCell = withCell;
            SoundManager.Instanse.Play(_storage.GetItem(Stats.Type, Stats.Level).PutSound, null);
        }

        private void Join(Cell withCell)
        {
            SoundManager.Instanse.Play(Sound.Merge, null, Stats.Level - 1);
            withCell.Item.Remove();
            Remove();
            withCell.Clear();
            withCell.CreateItem(_storage.GetNextItemByAnotherItem(Stats));

            if (Stats.Level >= _storage.GenerationStarFromLevel)
            {
                var randomCell = _storage.GetRandomEmptyCell();
                randomCell.CreateItem(_storage.GetItem(ItemType.Star, 1), transform.position);
            }
            Instantiate(_mergeParticlePrefabs[UnityEngine.Random.Range(0, _mergeParticlePrefabs.Length)],
                withCell.transform.position, Quaternion.identity);
            ItemsMerged?.Invoke();
        }

        private void Combinate(Cell withCell)
        {
            _isReturning = false;
            SoundManager.Instanse.Play(_storage.GetCombinateSound(Stats.Type, withCell.Item.Stats.Type), null);
            StartCoroutine(Disappear());
            StartCoroutine(withCell.Item.Disappear());
            ItemsCombinated?.Invoke();
        }

        private void Duplicate(Cell withCell)
        {
            Remove();
            SoundManager.Instanse.Play(Sound.Merge, null, withCell.Item.Stats.Level - 2);
            withCell.Item.SetActiveParticles(false);
            _currentCell.CreateItem(GameStorage.Instance.GetItem(withCell.Item.Stats.Type, withCell.Item.Stats.Level), withCell.transform.position);
        }

        private void Cut(Cell withCell)
        {
            var emptyCell = _storage.GetRandomEmptyCell(true);
            if (emptyCell == null)
            {
                withCell.Item.SetActiveParticles(false);
                return;
            }

            SoundManager.Instanse.Play(Sound.Scissors, null);
            var targetItem = _storage.GetItem(withCell.Item.Stats.Type, withCell.Item.Stats.Level - 1);
            var targetPosition = withCell.transform.position;

            Remove();
            withCell.Item.Remove();

            withCell.CreateItem(targetItem, targetPosition);
            emptyCell.CreateItem(targetItem, targetPosition);
            _currentCell.CreateItem(targetItem, targetPosition);
        }

        private IEnumerator Shake()
        {
            while (true)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(_shakeDelay.x, _shakeDelay.y));
                _animator.SetTrigger(_shakeAnimatorTrigger);
            }
        }
    }
}
