using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Harbor
{
    public sealed class VoyageChart : MonoBehaviour
    {
        [Serializable]
        private struct Route
        {
            public Button button;
            public Text title, objective, status;
        }

        [SerializeField] private HarborMenu harbor;
        [SerializeField] private new VoyageAudio audio;
        [SerializeField] private Button[] ports;
        [SerializeField] private RawImage seaArt;
        [SerializeField] private Text seaTitle, seaDescription, campaignProgress;
        [SerializeField] private Route[] routes;
        private int currentSea;
        private bool initialized;

        private void OnEnable()
        {
            if (!initialized)
            {
                for (int i = 0; i < ports.Length; i++)
                {
                    int index = i;
                    ports[i].onClick.AddListener(() => Inspect(index));
                }
                for (int i = 0; i < routes.Length; i++)
                {
                    int stage = i;
                    routes[i].button.onClick.AddListener(() => harbor.BeginVoyage(
                        VoyageCampaign.Get(currentSea * VoyageCampaign.MissionsPerSea + stage)));
                }
                initialized = true;
            }
            currentSea = VoyageProgress.Unlocked / VoyageCampaign.MissionsPerSea;
            Render();
        }

        private void Inspect(int index)
        {
            audio.Click();
            currentSea = index;
            Render();
        }

        private void Render()
        {
            var sea = VoyageCampaign.Seas[currentSea];
            seaArt.uvRect = VoyageCampaign.PaintRect(currentSea);
            seaTitle.text = sea.Name;
            seaTitle.color = sea.Tint;
            seaDescription.text = sea.Description;
            campaignProgress.text = $"{VoyageProgress.Cleared} / {VoyageCampaign.Count} missions cleared";
            for (int i = 0; i < ports.Length; i++)
            {
                var button = ports[i];
                bool opened = VoyageProgress.IsOpen(i * VoyageCampaign.MissionsPerSea);
                button.image.color = i == currentSea ? VoyageCampaign.Seas[i].Tint :
                    opened ? Color.white : new Color(.73f, .76f, .83f);
            }
            for (int i = 0; i < routes.Length; i++)
            {
                var phase = VoyageCampaign.Get(currentSea * VoyageCampaign.MissionsPerSea + i);
                var route = routes[i];
                bool open = VoyageProgress.IsOpen(phase.Index);
                bool cleared = VoyageProgress.IsCleared(phase.Index);
                route.button.interactable = open;
                route.title.text = phase.Name;
                route.objective.text = $"Hold {phase.Seconds}s  ·  Defeat {phase.Defeats}" +
                    (phase.MinimumHull > 1 ? $"\nKeep {phase.MinimumHull} hull" : "");
                int bestHull = VoyageProgress.BestHull(phase.Index);
                route.status.text = bestHull >= VoyageProgress.GoldMedalHull ? "Gold medal" :
                    bestHull > 0 ? $"Best: {bestHull} hull" : cleared ? "Cleared" : open ? $"+{phase.Reward} Renown" : "Locked";
                route.status.color = cleared ? sea.Tint : open ? new Color32(255, 215, 135, 255) :
                    new Color32(167, 174, 181, 255);
            }
        }
    }
}
