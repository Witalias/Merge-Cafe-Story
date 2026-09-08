using Gameplay.Tutorial;
using System;
using UnityEngine;
using YG;

namespace Service
{
    public class AdManager : MonoBehaviour
    {
        public static AdManager Instance { get; private set; }

        private Action OnRewardAction;

        private void Awake()
        {
            Instance = this;
            YandexGame.RewardVideoEvent += OnReward;
        }

        public void ShowRewarded(Action onComplete = null)
        {
            if (!GameStorage.Instance.EnableSDK || !TutorialSystem.TutorialDone)
                return;
            OnRewardAction = onComplete;
            YandexGame.RewVideoShow(0);
        }

        public void ShowInterstitial()
        {
            if (!GameStorage.Instance.EnableSDK || !TutorialSystem.TutorialDone)
                return;
            YandexGame.FullscreenShow();
        }

        private void OnReward(int _)
        {
            OnRewardAction?.Invoke();
        }
    }
}